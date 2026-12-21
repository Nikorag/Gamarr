using System.IO;
using System.IO.Compression;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games.Import.Archives;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GamesTests.Import.ArchiveTests
{
    [TestFixture]
    public class GameArchiveInspectFixture : CoreTest<GameArchiveService>
    {
        private string _archive;

        [SetUp]
        public void Setup()
        {
            _archive = Path.Combine(TempFolder, "test.zip");
        }

        private void GivenZip(params string[] names)
        {
            TestArchives.CreateZip(_archive, names.Select((n, i) => (n, TestArchives.Bytes(100, i))).ToArray());
        }

        private void ShouldBeRejected(string problem, ArchiveLimits limits = null)
        {
            var result = Subject.Inspect(_archive, limits ?? ArchiveLimits.Default);

            result.IsSafe.Should().BeFalse();
            result.Problem.Should().Contain(problem);
            result.Entries.Should().BeEmpty();
        }

        [Test]
        public void should_list_entries_of_good_archive()
        {
            var rom = TestArchives.Bytes(5000, 1);
            var cue = TestArchives.Bytes(70, 2);

            TestArchives.CreateZip(
                _archive,
                CompressionLevel.Optimal,
                ("Game (USA)/", null, null),
                ("Game (USA)/Game (USA) (Track 1).bin", rom, null),
                ("Game (USA)\\Game (USA).cue", cue, null),
                ("empty.txt", new byte[0], null));

            var result = Subject.Inspect(_archive, ArchiveLimits.Default);

            result.IsSafe.Should().BeTrue(result.Problem);
            result.Problem.Should().BeNull();
            result.Entries.Select(e => e.Path).Should().Equal("Game (USA)/Game (USA) (Track 1).bin", "Game (USA)/Game (USA).cue", "empty.txt");
            result.Entries[0].Size.Should().Be(5000);
            result.Entries[0].Crc32.Should().Be(Crc32(rom));
            result.Entries[1].Crc32.Should().Be(Crc32(cue));
            result.Entries[2].Size.Should().Be(0);
            result.Entries[2].Crc32.Should().Be(0);
            result.UncompressedSize.Should().Be(5070);
            result.CompressedSize.Should().Be(new FileInfo(_archive).Length);
        }

        [Test]
        public void should_allow_nested_archives()
        {
            var inner = Path.Combine(TempFolder, "inner.zip");
            TestArchives.CreateZip(inner, ("rom.bin", TestArchives.Bytes(100, 1)));
            TestArchives.CreateZip(_archive, ("inner.zip", File.ReadAllBytes(inner)));

            Subject.Inspect(_archive, ArchiveLimits.Default).IsSafe.Should().BeTrue();
        }

        [Test]
        public void should_normalise_dot_segments()
        {
            GivenZip("./a//b/./c.bin");

            var result = Subject.Inspect(_archive, ArchiveLimits.Default);

            result.IsSafe.Should().BeTrue(result.Problem);
            result.Entries.Single().Path.Should().Be("a/b/c.bin");
        }

        [TestCase("../evil.bin")]
        [TestCase("a/../../evil.bin")]
        [TestCase("a/../evil.bin")]
        [TestCase("a\\..\\..\\evil.bin")]
        [TestCase("../")]
        public void should_reject_parent_segments(string name)
        {
            GivenZip("good.bin", name);

            ShouldBeRejected("escapes the archive");
        }

        [TestCase("/abs.bin")]
        [TestCase("\\abs.bin")]
        [TestCase("C:/x.bin")]
        [TestCase("C:x.bin")]
        [TestCase("c:\\x.bin")]
        [TestCase("\\\\server\\share\\x.bin")]
        [TestCase("//server/share/x.bin")]
        public void should_reject_absolute_paths(string name)
        {
            GivenZip(name);

            ShouldBeRejected("absolute path");
        }

        [Test]
        public void should_reject_colon_in_name()
        {
            GivenZip("rom.bin:stream");

            ShouldBeRejected("':'");
        }

        [Test]
        public void should_reject_unix_symlink()
        {
            TestArchives.CreateZip(
                _archive,
                CompressionLevel.Optimal,
                ("rom.bin", TestArchives.Bytes(10, 1), null),
                ("link.bin", System.Text.Encoding.UTF8.GetBytes("/etc/passwd"), TestArchives.UnixSymbolicLinkAttributes));

            ShouldBeRejected("is a link");
        }

        [Test]
        public void should_reject_encrypted_entries()
        {
            GivenZip("rom.bin");
            TestArchives.PatchEncryptedFlag(_archive);

            var result = Subject.Inspect(_archive, ArchiveLimits.Default);

            result.IsSafe.Should().BeFalse();
            result.Problem.Should().Contain("encrypted");
        }

        [Test]
        public void should_reject_names_that_differ_only_by_case()
        {
            GivenZip("Game/ROM.bin", "game/rom.bin");

            ShouldBeRejected("collides");
        }

        [Test]
        public void should_reject_file_and_folder_with_same_name()
        {
            GivenZip("Game", "game/rom.bin");

            ShouldBeRejected("collides");
        }

        [Test]
        public void should_reject_too_many_entries()
        {
            GivenZip("1.bin", "2.bin", "3.bin", "4.bin");

            ShouldBeRejected("more than 3 entries", new ArchiveLimits { MaxEntries = 3 });
        }

        [Test]
        public void should_accept_entries_at_limit()
        {
            GivenZip("1.bin", "2.bin", "3.bin");

            Subject.Inspect(_archive, new ArchiveLimits { MaxEntries = 3 }).IsSafe.Should().BeTrue();
        }

        [Test]
        public void should_reject_too_much_uncompressed_data()
        {
            GivenZip("1.bin", "2.bin");

            ShouldBeRejected("expands to more than 150 bytes", new ArchiveLimits { MaxUncompressedBytes = 150 });
        }

        [Test]
        public void should_reject_compression_bomb()
        {
            TestArchives.CreateZip(_archive, ("zeros.bin", new byte[2 * 1024 * 1024]));

            ShouldBeRejected("compression ratio", new ArchiveLimits { RatioCheckMinBytes = 1024 * 1024, MaxCompressionRatio = 10 });
        }

        [Test]
        public void should_not_check_ratio_below_minimum_size()
        {
            TestArchives.CreateZip(_archive, ("zeros.bin", new byte[512 * 1024]));

            Subject.Inspect(_archive, new ArchiveLimits { RatioCheckMinBytes = 1024 * 1024, MaxCompressionRatio = 10 }).IsSafe.Should().BeTrue();
        }

        [Test]
        public void should_report_corrupt_archive_without_throwing()
        {
            File.WriteAllBytes(_archive, TestArchives.Bytes(1000, 1));

            var result = Subject.Inspect(_archive, ArchiveLimits.Default);

            result.IsSafe.Should().BeFalse();
            result.Problem.Should().NotBeNullOrWhiteSpace();
        }

        [Test]
        public void should_report_truncated_archive_without_throwing()
        {
            GivenZip("1.bin", "2.bin");
            var bytes = File.ReadAllBytes(_archive);
            File.WriteAllBytes(_archive, bytes.Take(bytes.Length / 2).ToArray());

            var result = Subject.Inspect(_archive, ArchiveLimits.Default);

            result.IsSafe.Should().BeFalse();
            result.Problem.Should().NotBeNullOrWhiteSpace();
        }

        [Test]
        public void should_report_missing_archive_without_throwing()
        {
            var result = Subject.Inspect(Path.Combine(TempFolder, "missing.zip"), ArchiveLimits.Default);

            result.IsSafe.Should().BeFalse();
            result.Problem.Should().NotBeNullOrWhiteSpace();
        }

        [Test]
        public void should_use_default_limits()
        {
            var limits = ArchiveLimits.Default;

            limits.MaxUncompressedBytes.Should().Be(64L * 1024 * 1024 * 1024);
            limits.MaxEntries.Should().Be(10000);
            limits.MaxCompressionRatio.Should().Be(200);
            limits.RatioCheckMinBytes.Should().Be(1024L * 1024 * 1024);
        }

        private static long Crc32(byte[] data)
        {
            var crc = 0xFFFFFFFFu;

            foreach (var b in data)
            {
                crc ^= b;

                for (var i = 0; i < 8; i++)
                {
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
                }
            }

            return ~crc;
        }
    }
}
