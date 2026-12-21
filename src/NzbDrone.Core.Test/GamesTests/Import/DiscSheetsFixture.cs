using System.Collections.Generic;
using System.IO;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Import;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GamesTests.Import
{
    [TestFixture]
    public class DiscSheetsFixture : CoreTest
    {
        private static List<string> Read(string sheetName, string content)
        {
            return DiscSheets.ReadReferences(sheetName, p =>
            {
                p.Should().Be(sheetName);
                return content;
            });
        }

        [Test]
        public void cue_should_list_quoted_and_unquoted_files()
        {
            var cue = "REM synthetic\r\n" +
                      "FILE \"Game (USA) (Track 1).bin\" BINARY\r\n" +
                      "  TRACK 01 MODE2/2352\r\n" +
                      "    INDEX 01 00:00:00\r\n" +
                      "file track2.bin binary\r\n" +
                      "  TRACK 02 AUDIO\n" +
                      "  FILE \"sub/Track 3.wav\" WAVE  \r" +
                      "FILE missing-type\n";

            Read("Game.cue", cue).Should().Equal("Game (USA) (Track 1).bin", "track2.bin", "sub/Track 3.wav");
        }

        [Test]
        public void cue_with_no_files_should_be_empty()
        {
            Read("Game.CUE", "TRACK 01 AUDIO\n").Should().BeEmpty();
        }

        [Test]
        public void gdi_should_skip_track_count_and_read_file_names()
        {
            var gdi = "3\n" +
                      "1 0 4 2352 track01.bin 0\n" +
                      "2 756 0 2352 \"track 02.raw\" 0\n" +
                      "3 45000 4 2352 track03.bin -1\n" +
                      "not a track line\n";

            Read("Game.gdi", gdi).Should().Equal("track01.bin", "track 02.raw", "track03.bin");
        }

        [Test]
        public void m3u_should_skip_comments_and_blank_lines()
        {
            var m3u = "#EXTM3U\n\nGame (Disc 1).cue\r\n  Game (Disc 2).cue  \n# comment\n";

            Read("Game.m3u", m3u).Should().Equal("Game (Disc 1).cue", "Game (Disc 2).cue");
        }

        [Test]
        public void ccd_should_reference_img_with_same_name()
        {
            Read(Path.Combine("folder", "Game (Europe).ccd"), "[CloneCD]\nVersion=3\n").Should().Equal("Game (Europe).img");
        }

        [Test]
        public void unknown_sheet_should_have_no_references()
        {
            Read("Game.sfc", "FILE \"x.bin\" BINARY").Should().BeEmpty();
        }

        [TestCase("track.bin", true)]
        [TestCase("sub/track.bin", true)]
        [TestCase("sub\\track.bin", true)]
        [TestCase("..track.bin", true)]
        [TestCase("../track.bin", false)]
        [TestCase("sub/../../track.bin", false)]
        [TestCase("..\\track.bin", false)]
        [TestCase("/etc/passwd", false)]
        [TestCase("\\server\\share.bin", false)]
        [TestCase("", false)]
        [TestCase(" ", false)]
        [TestCase(null, false)]
        public void is_safe_reference(string reference, bool expected)
        {
            DiscSheets.IsSafeReference(reference).Should().Be(expected);
        }

        [Test]
        public void rooted_windows_reference_should_not_be_safe()
        {
            if (Path.IsPathRooted("C:\\track.bin"))
            {
                DiscSheets.IsSafeReference("C:\\track.bin").Should().BeFalse();
            }
        }

        [Test]
        public void sheet_size_limit()
        {
            DiscSheets.IsTooLargeForSheet(1024 * 1024).Should().BeFalse();
            DiscSheets.IsTooLargeForSheet((1024 * 1024) + 1).Should().BeTrue();
        }

        [Test]
        public void playlist_should_list_each_disc_cue_relative_to_folder()
        {
            var folder = "Game (USA)";
            var parts = new List<GameFilePart>
            {
                new() { RelativePath = Path.Combine(folder, "Game (USA) (Disc 2).bin"), Role = GameFilePartRole.Track, DiscNumber = 2 },
                new() { RelativePath = Path.Combine(folder, "Game (USA) (Disc 2).cue"), Role = GameFilePartRole.CueSheet, DiscNumber = 2 },
                new() { RelativePath = Path.Combine(folder, "Game (USA) (Disc 1).bin"), Role = GameFilePartRole.Track, DiscNumber = 1 },
                new() { RelativePath = Path.Combine(folder, "Game (USA) (Disc 1).cue"), Role = GameFilePartRole.CueSheet, DiscNumber = 1 },
                new() { RelativePath = Path.Combine(folder, "Game (USA).nfo"), Role = GameFilePartRole.Other, DiscNumber = 0 }
            };

            DiscSheets.BuildPlaylist(parts, folder).Should().Be("Game (USA) (Disc 1).cue\nGame (USA) (Disc 2).cue\n");
        }

        [Test]
        public void playlist_should_use_images_when_discs_have_no_cue()
        {
            var parts = new List<GameFilePart>
            {
                new() { RelativePath = "Game (Disc 1).sub", Role = GameFilePartRole.Other, DiscNumber = 1 },
                new() { RelativePath = "Game (Disc 1).chd", Role = GameFilePartRole.DiscImage, DiscNumber = 1 },
                new() { RelativePath = "Game (Disc 2).chd", Role = GameFilePartRole.DiscImage, DiscNumber = 2 },
                new() { RelativePath = "Game (Disc 3).sub", Role = GameFilePartRole.Other, DiscNumber = 3 }
            };

            DiscSheets.BuildPlaylist(parts, null).Should().Be("Game (Disc 1).chd\nGame (Disc 2).chd\nGame (Disc 3).sub\n");
        }

        [Test]
        public void playlist_should_use_forward_slashes()
        {
            var parts = new List<GameFilePart>
            {
                new() { RelativePath = Path.Combine("Game", "discs", "Game (Disc 1).chd"), Role = GameFilePartRole.DiscImage, DiscNumber = 1 },
                new() { RelativePath = Path.Combine("Game", "discs", "Game (Disc 2).chd"), Role = GameFilePartRole.DiscImage, DiscNumber = 2 }
            };

            DiscSheets.BuildPlaylist(parts, "Game").Should().Be("discs/Game (Disc 1).chd\ndiscs/Game (Disc 2).chd\n");
        }
    }
}
