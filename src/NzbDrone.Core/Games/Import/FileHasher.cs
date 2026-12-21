using System;
using System.IO;
using System.Security.Cryptography;

namespace NzbDrone.Core.Games.Import
{
    public class FileHashes
    {
        public string Crc32 { get; set; }
        public string Md5 { get; set; }
        public string Sha1 { get; set; }
    }

    public interface IFileHasher
    {
        FileHashes Hash(string path);
    }

    // CRC32, MD5 and SHA-1 in one read of the file: the three hashes DAT files (No-Intro, Redump, TOSEC) list.
    public class FileHasher : IFileHasher
    {
        private const int BufferSize = 1024 * 1024;

        private static readonly uint[] CrcTable = BuildCrcTable();

        public FileHashes Hash(string path)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.SequentialScan);

            return Hash(stream);
        }

        public static FileHashes Hash(Stream stream)
        {
            using var md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
            using var sha1 = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);

            var crc = 0xFFFFFFFFu;
            var buffer = new byte[BufferSize];
            int read;

            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                md5.AppendData(buffer, 0, read);
                sha1.AppendData(buffer, 0, read);

                for (var i = 0; i < read; i++)
                {
                    crc = CrcTable[(crc ^ buffer[i]) & 0xFF] ^ (crc >> 8);
                }
            }

            return new FileHashes
            {
                Crc32 = (crc ^ 0xFFFFFFFFu).ToString("x8"),
                Md5 = Convert.ToHexString(md5.GetHashAndReset()).ToLowerInvariant(),
                Sha1 = Convert.ToHexString(sha1.GetHashAndReset()).ToLowerInvariant()
            };
        }

        private static uint[] BuildCrcTable()
        {
            var table = new uint[256];

            for (uint i = 0; i < 256; i++)
            {
                var value = i;

                for (var bit = 0; bit < 8; bit++)
                {
                    value = (value & 1) != 0 ? 0xEDB88320u ^ (value >> 1) : value >> 1;
                }

                table[i] = value;
            }

            return table;
        }
    }
}
