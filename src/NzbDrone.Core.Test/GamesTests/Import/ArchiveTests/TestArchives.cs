using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace NzbDrone.Core.Test.GamesTests.Import.ArchiveTests
{
    // Builds small synthetic zip archives, including malicious ones, for the archive tests.
    public static class TestArchives
    {
        public const int UnixSymbolicLinkAttributes = 0xA1FF << 16;

        public static byte[] Bytes(int length, int seed)
        {
            var bytes = new byte[length];
            new Random(seed).NextBytes(bytes);

            return bytes;
        }

        public static void CreateZip(string path, params (string Name, byte[] Content)[] entries)
        {
            CreateZip(path, CompressionLevel.Optimal, entries.Select(e => (e.Name, e.Content, (int?)null)).ToArray());
        }

        public static void CreateZip(string path, CompressionLevel level, params (string Name, byte[] Content, int? ExternalAttributes)[] entries)
        {
            using (var stream = new FileStream(path, FileMode.Create))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                foreach (var (name, content, attributes) in entries)
                {
                    var entry = zip.CreateEntry(name, level);

                    if (attributes.HasValue)
                    {
                        entry.ExternalAttributes = attributes.Value;
                    }

                    if (content != null)
                    {
                        using (var entryStream = entry.Open())
                        {
                            entryStream.Write(content, 0, content.Length);
                        }
                    }
                }
            }
        }

        // Rewrites the declared uncompressed size of every entry in both the local and central headers.
        public static void PatchUncompressedSize(string path, uint declaredSize)
        {
            var bytes = File.ReadAllBytes(path);

            foreach (var offset in FindSignatures(bytes, 0x04034b50))
            {
                WriteUInt32(bytes, offset + 22, declaredSize);
            }

            foreach (var offset in FindSignatures(bytes, 0x02014b50))
            {
                WriteUInt32(bytes, offset + 24, declaredSize);
            }

            File.WriteAllBytes(path, bytes);
        }

        // Sets the "encrypted" general purpose flag on every entry.
        public static void PatchEncryptedFlag(string path)
        {
            var bytes = File.ReadAllBytes(path);

            foreach (var offset in FindSignatures(bytes, 0x04034b50))
            {
                bytes[offset + 6] |= 1;
            }

            foreach (var offset in FindSignatures(bytes, 0x02014b50))
            {
                bytes[offset + 8] |= 1;
            }

            File.WriteAllBytes(path, bytes);
        }

        private static IEnumerable<int> FindSignatures(byte[] bytes, uint signature)
        {
            for (var i = 0; i + 4 <= bytes.Length; i++)
            {
                if (BitConverter.ToUInt32(bytes, i) == signature)
                {
                    yield return i;
                }
            }
        }

        private static void WriteUInt32(byte[] bytes, int offset, uint value)
        {
            BitConverter.GetBytes(value).CopyTo(bytes, offset);
        }
    }
}
