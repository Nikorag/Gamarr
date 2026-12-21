using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games.Import;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Test.GamesTests.Import.ArchiveTests;

namespace NzbDrone.Core.Test.GamesTests.Import
{
    [TestFixture]
    public class FileHasherFixture : CoreTest<FileHasher>
    {
        private static FileHashes HashBytes(byte[] bytes)
        {
            using var stream = new MemoryStream(bytes);

            return FileHasher.Hash(stream);
        }

        // Bit-by-bit CRC-32 (IEEE 802.3, reflected), independent of the table the hasher uses.
        private static string ReferenceCrc32(byte[] bytes)
        {
            var crc = 0xFFFFFFFFu;

            foreach (var b in bytes)
            {
                crc ^= b;

                for (var bit = 0; bit < 8; bit++)
                {
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
                }
            }

            return (crc ^ 0xFFFFFFFFu).ToString("x8");
        }

        [Test]
        public void check_string_should_match_known_vectors()
        {
            var hashes = HashBytes(Encoding.ASCII.GetBytes("123456789"));

            hashes.Crc32.Should().Be("cbf43926");
            hashes.Md5.Should().Be("25f9e794323b453885f5181f1b624d0b");
            hashes.Sha1.Should().Be("f7c3bc1d808e04732adf679965ccc34ca7ae3441");
        }

        [Test]
        public void empty_input_should_match_known_vectors()
        {
            var hashes = HashBytes(Array.Empty<byte>());

            hashes.Crc32.Should().Be("00000000");
            hashes.Md5.Should().Be("d41d8cd98f00b204e9800998ecf8427e");
            hashes.Sha1.Should().Be("da39a3ee5e6b4b0d3255bfef95601890afd80709");
        }

        [Test]
        public void should_hash_files_larger_than_the_buffer()
        {
            var bytes = TestArchives.Bytes((3 * 1024 * 1024) + 17, 42);
            var path = Path.Combine(TempFolder, "big.bin");
            File.WriteAllBytes(path, bytes);

            var hashes = Subject.Hash(path);

            hashes.Crc32.Should().Be(ReferenceCrc32(bytes));
            hashes.Md5.Should().Be(Convert.ToHexString(MD5.HashData(bytes)).ToLowerInvariant());
            hashes.Sha1.Should().Be(Convert.ToHexString(SHA1.HashData(bytes)).ToLowerInvariant());
        }

        [Test]
        public void hashes_should_be_lower_case_hex_of_fixed_length()
        {
            var hashes = HashBytes(TestArchives.Bytes(1000, 7));

            hashes.Crc32.Should().MatchRegex("^[0-9a-f]{8}$");
            hashes.Md5.Should().MatchRegex("^[0-9a-f]{32}$");
            hashes.Sha1.Should().MatchRegex("^[0-9a-f]{40}$");
        }

        [Test]
        public void should_not_lock_file_against_readers()
        {
            var path = Path.Combine(TempFolder, "rom.sfc");
            File.WriteAllBytes(path, Encoding.ASCII.GetBytes("123456789"));

            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Subject.Hash(path).Crc32.Should().Be("cbf43926");
            }
        }
    }
}
