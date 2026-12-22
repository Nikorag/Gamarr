using System;
using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace NzbDrone.Core.VirusScanning
{
    public enum ClamdVerdict
    {
        Clean,
        Infected,
        Error
    }

    public class ClamdScanResult
    {
        public ClamdVerdict Verdict { get; set; }

        // The signature name when infected, clamd's message when it failed.
        public string Detail { get; set; }
    }

    public class ClamdVersion
    {
        public string Version { get; set; }
        public int? DatabaseVersion { get; set; }
        public DateTime? DatabaseDate { get; set; }
    }

    public class ClamdException : Exception
    {
        public ClamdException(string message, Exception innerException = null)
            : base(message, innerException)
        {
        }
    }

    public interface IClamdClient
    {
        ClamdVersion Version(VirusScanSettings settings);
        ClamdScanResult Scan(VirusScanSettings settings, string path);
    }

    // clamd's socket protocol (see clamd(8)): "z"-prefixed commands and replies are NUL terminated.
    // INSTREAM sends the file in chunks, each prefixed by its length as a 4-byte big-endian integer, and ends with
    // a zero-length chunk. SCAN asks clamd to read the path itself.
    public class ClamdClient : IClamdClient
    {
        private const int ChunkSize = 64 * 1024;
        private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(30);

        // Large disc images take a while; clamd answers once the whole file is scanned.
        private static readonly TimeSpan ScanTimeout = TimeSpan.FromHours(1);

        private static readonly Regex FoundRegex = new Regex(@"^(?<subject>.*): (?<signature>[^:]+) FOUND$", RegexOptions.Compiled);
        private static readonly Regex WhitespaceRegex = new Regex(@"\s+", RegexOptions.Compiled);

        public ClamdVersion Version(VirusScanSettings settings)
        {
            using var client = Connect(settings, ReplyTimeout);
            var stream = client.GetStream();

            Send(stream, "zVERSION");

            return ParseVersion(ReadReply(stream));
        }

        public ClamdScanResult Scan(VirusScanSettings settings, string path)
        {
            using var client = Connect(settings, ScanTimeout);
            var stream = client.GetStream();

            if (settings.Method == VirusScanMethod.Path)
            {
                Send(stream, "zSCAN " + path);

                return ParseScanReply(ReadReply(stream));
            }

            Send(stream, "zINSTREAM");

            try
            {
                using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, ChunkSize);
                var buffer = new byte[ChunkSize + 4];
                int read;

                while ((read = file.Read(buffer, 4, ChunkSize)) > 0)
                {
                    BinaryPrimitives.WriteInt32BigEndian(buffer, read);
                    stream.Write(buffer, 0, read + 4);
                }

                BinaryPrimitives.WriteInt32BigEndian(buffer, 0);
                stream.Write(buffer, 0, 4);
            }
            catch (IOException ex) when (ex.InnerException is SocketException)
            {
                // clamd stops reading and closes the connection once a stream passes StreamMaxLength; its reply
                // says why.
                string reply = null;

                try
                {
                    reply = TryReadReply(stream);
                }
                catch (IOException)
                {
                    // Nothing more to read either.
                }

                return ParseScanReply(reply ?? throw new ClamdException($"clamd closed the connection: {ex.Message}", ex));
            }

            return ParseScanReply(ReadReply(stream));
        }

        internal static ClamdScanResult ParseScanReply(string reply)
        {
            var found = FoundRegex.Match(reply);

            if (found.Success)
            {
                return new ClamdScanResult { Verdict = ClamdVerdict.Infected, Detail = found.Groups["signature"].Value };
            }

            if (reply.EndsWith(": OK", StringComparison.Ordinal))
            {
                return new ClamdScanResult { Verdict = ClamdVerdict.Clean };
            }

            var error = reply.EndsWith(" ERROR", StringComparison.Ordinal) ? reply.Substring(0, reply.Length - " ERROR".Length) : reply;

            return new ClamdScanResult { Verdict = ClamdVerdict.Error, Detail = error.Trim() };
        }

        // "ClamAV 1.4.1/27490/Mon Dec 21 08:35:01 2026": the engine, the signature database version and its date.
        internal static ClamdVersion ParseVersion(string reply)
        {
            var parts = reply.Split('/');
            var result = new ClamdVersion { Version = parts[0].Trim() };

            if (parts.Length >= 3)
            {
                result.DatabaseVersion = int.TryParse(parts[1], out var database) ? database : null;

                var date = WhitespaceRegex.Replace(parts[2].Trim(), " ");

                if (DateTime.TryParseExact(date, "ddd MMM d HH:mm:ss yyyy", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed))
                {
                    result.DatabaseDate = parsed;
                }
            }

            return result;
        }

        private static TcpClient Connect(VirusScanSettings settings, TimeSpan timeout)
        {
            var client = new TcpClient();

            try
            {
                if (!client.ConnectAsync(settings.Host, settings.Port).Wait(ConnectTimeout))
                {
                    throw new ClamdException($"Timed out connecting to clamd at {settings.Host}:{settings.Port}");
                }
            }
            catch (AggregateException ex)
            {
                client.Dispose();
                throw new ClamdException($"Couldn't connect to clamd at {settings.Host}:{settings.Port}: {ex.InnerException?.Message}", ex);
            }
            catch (ClamdException)
            {
                client.Dispose();
                throw;
            }

            client.ReceiveTimeout = (int)timeout.TotalMilliseconds;
            client.SendTimeout = (int)ReplyTimeout.TotalMilliseconds;

            return client;
        }

        private static void Send(NetworkStream stream, string command)
        {
            var bytes = Encoding.UTF8.GetBytes(command + "\0");
            stream.Write(bytes, 0, bytes.Length);
        }

        private static string ReadReply(NetworkStream stream)
        {
            try
            {
                return TryReadReply(stream) ?? throw new ClamdException("clamd closed the connection without replying");
            }
            catch (IOException ex)
            {
                throw new ClamdException($"No reply from clamd: {ex.Message}", ex);
            }
        }

        private static string TryReadReply(NetworkStream stream)
        {
            var reply = new MemoryStream();
            var buffer = new byte[256];

            try
            {
                int read;

                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    var end = Array.IndexOf(buffer, (byte)0, 0, read);

                    reply.Write(buffer, 0, end >= 0 ? end : read);

                    if (end >= 0)
                    {
                        break;
                    }
                }
            }
            catch (IOException) when (reply.Length > 0)
            {
                // The reply arrived before the connection dropped.
            }

            return reply.Length == 0 ? null : Encoding.UTF8.GetString(reply.ToArray()).Trim();
        }
    }
}
