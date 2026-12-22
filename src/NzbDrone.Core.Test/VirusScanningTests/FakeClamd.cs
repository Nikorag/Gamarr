using System;
using System.Buffers.Binary;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace NzbDrone.Core.Test.VirusScanningTests
{
    // Speaks enough of clamd's protocol for the client tests. Streams containing the marker are "infected", and
    // streams longer than StreamMaxLength get clamd's size-limit error before the connection is closed.
    public sealed class FakeClamd : IDisposable
    {
        public const string Marker = "GAMARR-TEST-MARKER";

        private readonly TcpListener _listener;

        public FakeClamd()
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            _ = Task.Run(AcceptLoop);
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
        public string VersionReply { get; set; } = "ClamAV 1.4.1/27490/Mon Dec  7 08:35:01 2026";
        public long StreamMaxLength { get; set; } = long.MaxValue;
        public string LastCommand { get; private set; }
        public long LastStreamLength { get; private set; }

        public void Dispose()
        {
            _listener.Stop();
        }

        private async Task AcceptLoop()
        {
            while (true)
            {
                TcpClient client;

                try
                {
                    client = await _listener.AcceptTcpClientAsync();
                }
                catch (Exception)
                {
                    return;
                }

                using (client)
                {
                    try
                    {
                        Handle(client.GetStream());
                    }
                    catch (IOException)
                    {
                    }
                }
            }
        }

        private void Handle(NetworkStream stream)
        {
            var command = ReadCommand(stream);
            LastCommand = command;

            if (command == "zVERSION")
            {
                Reply(stream, VersionReply);
            }
            else if (command.StartsWith("zSCAN "))
            {
                var path = command.Substring(6);
                var content = File.Exists(path) ? File.ReadAllText(path) : null;

                Reply(stream, content == null ? $"{path}: lstat() failed: No such file or directory. ERROR" : content.Contains(Marker) ? $"{path}: Gamarr.Test.Marker FOUND" : $"{path}: OK");
            }
            else if (command == "zINSTREAM")
            {
                var received = new MemoryStream();
                var header = new byte[4];

                while (true)
                {
                    ReadExactly(stream, header);
                    var length = BinaryPrimitives.ReadInt32BigEndian(header);

                    if (length == 0)
                    {
                        break;
                    }

                    var chunk = new byte[length];
                    ReadExactly(stream, chunk);
                    received.Write(chunk);

                    if (received.Length > StreamMaxLength)
                    {
                        LastStreamLength = received.Length;
                        Reply(stream, "INSTREAM size limit exceeded. ERROR");

                        return;
                    }
                }

                LastStreamLength = received.Length;
                Reply(stream, Encoding.UTF8.GetString(received.ToArray()).Contains(Marker) ? "stream: Gamarr.Test.Marker FOUND" : "stream: OK");
            }
            else
            {
                Reply(stream, "UNKNOWN COMMAND");
            }
        }

        private static string ReadCommand(NetworkStream stream)
        {
            var bytes = new MemoryStream();
            int b;

            while ((b = stream.ReadByte()) > 0)
            {
                bytes.WriteByte((byte)b);
            }

            return Encoding.UTF8.GetString(bytes.ToArray());
        }

        private static void ReadExactly(NetworkStream stream, byte[] buffer)
        {
            var offset = 0;

            while (offset < buffer.Length)
            {
                var read = stream.Read(buffer, offset, buffer.Length - offset);

                if (read == 0)
                {
                    throw new IOException("Connection closed");
                }

                offset += read;
            }
        }

        private static void Reply(NetworkStream stream, string reply)
        {
            var bytes = Encoding.UTF8.GetBytes(reply + "\0");
            stream.Write(bytes, 0, bytes.Length);
        }
    }
}
