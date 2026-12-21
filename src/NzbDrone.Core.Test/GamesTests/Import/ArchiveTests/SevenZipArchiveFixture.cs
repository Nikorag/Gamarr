using System.IO;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games.Import.Archives;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GamesTests.Import.ArchiveTests
{
    // good.7z and symlink.7z were made with bsdtar (libarchive) from synthetic bytes:
    // good.7z holds readme.txt (20 bytes), disc/ (folder), disc/track01.bin (5000 seeded random bytes, CRC 0xe64f851c) and disc/game.cue (70 bytes).
    // symlink.7z holds target.bin and link.bin, a symbolic link to target.bin.
    [TestFixture]
    public class SevenZipArchiveFixture : CoreTest<GameArchiveService>
    {
        private string GoodArchive => GetTestPath("Files/Archives/good.7z");

        [Test]
        public void should_inspect_7z()
        {
            var result = Subject.Inspect(GoodArchive, ArchiveLimits.Default);

            result.IsSafe.Should().BeTrue(result.Problem);
            result.Entries.Select(e => e.Path).Should().BeEquivalentTo("readme.txt", "disc/track01.bin", "disc/game.cue");
            result.Entries.Single(e => e.Path == "disc/track01.bin").Size.Should().Be(5000);
            result.Entries.Single(e => e.Path == "disc/track01.bin").Crc32.Should().Be(0xe64f851c);
            result.UncompressedSize.Should().Be(5090);
            result.CompressedSize.Should().Be(new FileInfo(GoodArchive).Length);
        }

        [Test]
        public void should_extract_7z()
        {
            var destination = Path.Combine(TempFolder, "extract");

            var result = Subject.Extract(GoodArchive, destination, ArchiveLimits.Default);

            result.Should().HaveCount(3);
            new FileInfo(Path.Combine(destination, "disc", "track01.bin")).Length.Should().Be(5000);
            File.ReadAllText(Path.Combine(destination, "disc", "game.cue")).Should().StartWith("FILE \"track01.bin\" BINARY");
            File.ReadAllText(Path.Combine(destination, "readme.txt")).Should().Be("synthetic test data\n");
        }

        [Test]
        public void should_reject_7z_symlink()
        {
            var result = Subject.Inspect(GetTestPath("Files/Archives/symlink.7z"), ArchiveLimits.Default);

            result.IsSafe.Should().BeFalse();
            result.Problem.Should().Contain("is a link");
        }

        [Test]
        public void should_reject_truncated_7z()
        {
            var path = Path.Combine(TempFolder, "truncated.7z");
            var bytes = File.ReadAllBytes(GoodArchive);
            File.WriteAllBytes(path, bytes.Take(bytes.Length - 100).ToArray());

            var result = Subject.Inspect(path, ArchiveLimits.Default);

            result.IsSafe.Should().BeFalse();
            result.Problem.Should().NotBeNullOrWhiteSpace();
        }

        [Test]
        public void should_reject_7z_over_entry_limit()
        {
            Subject.Inspect(GoodArchive, new ArchiveLimits { MaxEntries = 2 }).IsSafe.Should().BeFalse();
        }
    }
}
