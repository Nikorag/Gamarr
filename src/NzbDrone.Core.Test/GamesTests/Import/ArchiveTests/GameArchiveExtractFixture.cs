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
    public class GameArchiveExtractFixture : CoreTest<GameArchiveService>
    {
        private string _archive;
        private string _destination;

        [SetUp]
        public void Setup()
        {
            _archive = Path.Combine(TempFolder, "test.zip");
            _destination = Path.Combine(TempFolder, "staging", "extract");
        }

        private string Destination(params string[] parts)
        {
            return Path.Combine(new[] { _destination }.Concat(parts).ToArray());
        }

        [Test]
        public void should_extract_files_and_preserve_folders()
        {
            var track = TestArchives.Bytes(5000, 1);
            var cue = TestArchives.Bytes(70, 2);
            var readme = TestArchives.Bytes(20, 3);

            TestArchives.CreateZip(
                _archive,
                CompressionLevel.Optimal,
                ("Game (USA)/", null, null),
                ("Game (USA)/Disc 1/track01.bin", track, null),
                ("Game (USA)/Disc 1/game.cue", cue, null),
                ("readme.txt", readme, null),
                ("empty/", null, null));

            var result = Subject.Extract(_archive, _destination, ArchiveLimits.Default);

            result.Should().BeEquivalentTo(
                Destination("Game (USA)", "Disc 1", "track01.bin"),
                Destination("Game (USA)", "Disc 1", "game.cue"),
                Destination("readme.txt"));

            result.Should().OnlyContain(p => Path.IsPathRooted(p));
            File.ReadAllBytes(Destination("Game (USA)", "Disc 1", "track01.bin")).Should().Equal(track);
            File.ReadAllBytes(Destination("Game (USA)", "Disc 1", "game.cue")).Should().Equal(cue);
            File.ReadAllBytes(Destination("readme.txt")).Should().Equal(readme);
            Directory.Exists(Destination("empty")).Should().BeTrue();
        }

        [Test]
        public void should_extract_into_existing_empty_folder()
        {
            TestArchives.CreateZip(_archive, ("rom.bin", TestArchives.Bytes(10, 1)));
            Directory.CreateDirectory(_destination);

            Subject.Extract(_archive, _destination, ArchiveLimits.Default).Should().Equal(Destination("rom.bin"));
        }

        [Test]
        public void should_extract_stored_entries()
        {
            var rom = TestArchives.Bytes(300000, 1);
            TestArchives.CreateZip(_archive, CompressionLevel.NoCompression, ("rom.bin", rom, null));

            Subject.Extract(_archive, _destination, ArchiveLimits.Default);

            File.ReadAllBytes(Destination("rom.bin")).Should().Equal(rom);
        }

        [Test]
        public void should_refuse_non_empty_destination()
        {
            TestArchives.CreateZip(_archive, ("rom.bin", TestArchives.Bytes(10, 1)));
            Directory.CreateDirectory(_destination);
            File.WriteAllText(Destination("existing.txt"), "keep me");

            Assert.Throws<ArchiveRejectedException>(() => Subject.Extract(_archive, _destination, ArchiveLimits.Default));

            File.ReadAllText(Destination("existing.txt")).Should().Be("keep me");
            File.Exists(Destination("rom.bin")).Should().BeFalse();
        }

        [Test]
        public void should_refuse_destination_that_is_a_file()
        {
            TestArchives.CreateZip(_archive, ("rom.bin", TestArchives.Bytes(10, 1)));
            Directory.CreateDirectory(Path.GetDirectoryName(_destination));
            File.WriteAllText(_destination, "keep me");

            Assert.Throws<ArchiveRejectedException>(() => Subject.Extract(_archive, _destination, ArchiveLimits.Default));

            File.ReadAllText(_destination).Should().Be("keep me");
        }

        [Test]
        public void should_not_write_anything_for_unsafe_archive()
        {
            TestArchives.CreateZip(_archive, ("good.bin", TestArchives.Bytes(10, 1)), ("../evil.bin", TestArchives.Bytes(10, 2)));

            var ex = Assert.Throws<ArchiveRejectedException>(() => Subject.Extract(_archive, _destination, ArchiveLimits.Default));

            ex.Message.Should().Contain("escapes the archive");
            Directory.Exists(_destination).Should().BeFalse();
            File.Exists(Path.Combine(TempFolder, "staging", "evil.bin")).Should().BeFalse();
        }

        [Test]
        public void should_reject_and_clean_up_when_declared_size_lies()
        {
            TestArchives.CreateZip(
                _archive,
                CompressionLevel.Optimal,
                ("a.bin", TestArchives.Bytes(10, 1), null),
                ("b.bin", TestArchives.Bytes(1000, 2), null));
            TestArchives.PatchUncompressedSize(_archive, 10);

            Subject.Inspect(_archive, ArchiveLimits.Default).UncompressedSize.Should().Be(20);

            Assert.Throws<ArchiveRejectedException>(() => Subject.Extract(_archive, _destination, ArchiveLimits.Default));

            Directory.Exists(_destination).Should().BeFalse();
        }

        [Test]
        public void should_enforce_size_limit_on_actual_bytes()
        {
            TestArchives.CreateZip(
                _archive,
                CompressionLevel.Optimal,
                ("a.bin", TestArchives.Bytes(10, 1), null),
                ("b.bin", TestArchives.Bytes(100000, 2), null));
            TestArchives.PatchUncompressedSize(_archive, 10);

            var ex = Assert.Throws<ArchiveRejectedException>(() => Subject.Extract(_archive, _destination, new ArchiveLimits { MaxUncompressedBytes = 50000 }));

            ex.Message.Should().ContainAny("expands to more than", "declared");
            Directory.Exists(_destination).Should().BeFalse();
        }

        [Test]
        public void should_clean_up_existing_empty_destination_contents_on_failure_but_keep_folder()
        {
            TestArchives.CreateZip(
                _archive,
                CompressionLevel.Optimal,
                ("a/a.bin", TestArchives.Bytes(10, 1), null),
                ("b.bin", TestArchives.Bytes(1000, 2), null));
            TestArchives.PatchUncompressedSize(_archive, 10);
            Directory.CreateDirectory(_destination);

            Assert.Throws<ArchiveRejectedException>(() => Subject.Extract(_archive, _destination, ArchiveLimits.Default));

            Directory.Exists(_destination).Should().BeTrue();
            Directory.EnumerateFileSystemEntries(_destination).Should().BeEmpty();
        }

        [Test]
        public void should_throw_rejected_for_corrupt_archive()
        {
            File.WriteAllBytes(_archive, TestArchives.Bytes(1000, 1));

            Assert.Throws<ArchiveRejectedException>(() => Subject.Extract(_archive, _destination, ArchiveLimits.Default));

            Directory.Exists(_destination).Should().BeFalse();
        }

        [Test]
        public void should_throw_rejected_for_bomb()
        {
            TestArchives.CreateZip(_archive, ("zeros.bin", new byte[2 * 1024 * 1024]));

            Assert.Throws<ArchiveRejectedException>(() => Subject.Extract(_archive, _destination, new ArchiveLimits { RatioCheckMinBytes = 1024 * 1024, MaxCompressionRatio = 10 }));

            Directory.Exists(_destination).Should().BeFalse();
        }

        [Test]
        public void should_throw_rejected_for_symlink()
        {
            TestArchives.CreateZip(
                _archive,
                CompressionLevel.Optimal,
                ("link.bin", System.Text.Encoding.UTF8.GetBytes("/etc/passwd"), TestArchives.UnixSymbolicLinkAttributes));

            Assert.Throws<ArchiveRejectedException>(() => Subject.Extract(_archive, _destination, ArchiveLimits.Default));

            Directory.Exists(_destination).Should().BeFalse();
        }

        [Test]
        public void should_reject_empty_destination_argument()
        {
            TestArchives.CreateZip(_archive, ("rom.bin", TestArchives.Bytes(10, 1)));

            Assert.Throws<ArchiveRejectedException>(() => Subject.Extract(_archive, " ", ArchiveLimits.Default));
        }

        [Test]
        public void should_not_leave_files_after_failure_in_unrelated_folder()
        {
            TestArchives.CreateZip(_archive, ("rom.bin", TestArchives.Bytes(10, 1)));
            var sibling = Path.Combine(TempFolder, "staging", "other.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(sibling));
            File.WriteAllText(sibling, "keep me");

            TestArchives.PatchUncompressedSize(_archive, 1);
            Assert.Throws<ArchiveRejectedException>(() => Subject.Extract(_archive, _destination, ArchiveLimits.Default));

            File.ReadAllText(sibling).Should().Be("keep me");
            Directory.Exists(_destination).Should().BeFalse();
        }
    }
}
