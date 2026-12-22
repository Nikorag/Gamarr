using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Import;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.GamesTests.Import
{
    [TestFixture]
    public class GameFileSetsFixture : CoreTest
    {
        private string _base;

        [SetUp]
        public void Setup()
        {
            _base = @"C:\downloads\release".AsOsAgnostic();
        }

        private List<string> Files(params string[] relativePaths)
        {
            return relativePaths.Select(p => Path.Combine(_base, p.Replace('/', Path.DirectorySeparatorChar))).ToList();
        }

        private static PlatformDefinition DiscPlatform()
        {
            return new PlatformDefinition
            {
                Id = "psx",
                FileExtensions = new List<string> { ".chd", ".cue", ".iso" },
                ArchiveExtensions = new List<string> { ".zip" },
                MultiDisc = MultiDiscConvention.M3uPlaylist
            };
        }

        private static PlatformDefinition CartridgePlatform()
        {
            return new PlatformDefinition
            {
                Id = "snes",
                FileExtensions = new List<string> { ".sfc", ".smc" },
                ArchiveExtensions = new List<string> { ".zip", ".7z" },
                MultiDisc = MultiDiscConvention.None
            };
        }

        [Test]
        public void folder_games_should_take_every_file_but_download_leftovers()
        {
            var pc = new PlatformDefinition { Id = "win", FolderGames = true };

            GameFileSets.IsGameFile(pc, "/dl/Game/data/pak0.pak").Should().BeTrue();
            GameFileSets.IsGameFile(pc, "/dl/Game/readme.txt").Should().BeTrue();
            GameFileSets.IsGameFile(pc, "/dl/Game/release.nfo").Should().BeFalse();
            GameFileSets.IsGameFile(pc, "/dl/Game/Thumbs.db").Should().BeFalse();
        }

        [TestCase("Game/bin/game.exe|Game/setup_game_1.0_(1).exe|Game/setup_game_1.0_(1)-1.bin", "setup_game_1.0_(1).exe")]
        [TestCase("Game/data/game.iso|Game/tools/patch.exe", "game.iso")]
        [TestCase("Game/data/readme.txt|Game/bin/x64/game.exe|Game/launcher.exe", "launcher.exe")]
        [TestCase("Game/a.txt|Game/b.dat", "a.txt")]
        public void folder_set_should_start_at_the_installer_then_a_disc_then_an_executable(string files, string expected)
        {
            var paths = files.Split('|').Select(f => Path.Combine("/dl", f.Replace('/', Path.DirectorySeparatorChar))).ToList();

            var set = GameFileSets.BuildFolder("/dl", "Game", paths, _ => 1);

            set.Name.Should().Be("Game");
            set.Parts.Should().HaveCount(paths.Count);
            Path.GetFileName(set.RelativePath).Should().Be(expected);
        }

        [Test]
        public void should_group_discs_tracks_and_sheets_into_one_set()
        {
            var files = Files("Game (USA) (Disc 2).cue",
                              "Game (USA) (Disc 2).bin",
                              "Game (USA) (Disc 1).cue",
                              "Game (USA) (Disc 1) (Track 1).bin",
                              "Game (USA) (Disc 1) (Track 2).bin",
                              "Other Game (Europe) (Rev 1).sfc");

            var sets = GameFileSets.Build(_base, files, f => 100);

            sets.Select(s => s.Name).Should().Equal("Game (USA)", "Other Game (Europe) (Rev 1)");

            var game = sets[0];
            game.IsMultiFile.Should().BeTrue();
            game.Regions.Should().Equal(Region.Usa);
            game.RelativePath.Should().Be("Game (USA) (Disc 1).cue");
            game.Parts.Select(p => p.DiscNumber).Should().Equal(1, 1, 1, 2, 2);
            game.Parts.Where(p => p.RelativePath.EndsWith(".bin")).Should().OnlyContain(p => p.Role == GameFilePartRole.Track);
            game.Parts.Where(p => p.RelativePath.EndsWith(".cue")).Should().OnlyContain(p => p.Role == GameFilePartRole.CueSheet);
            game.Parts.Should().OnlyContain(p => p.Size == 100);

            var other = sets[1];
            other.IsMultiFile.Should().BeFalse();
            other.Revision.Should().Be("1");
            other.Regions.Should().Equal(Region.Europe);
            other.Parts.Single().Role.Should().Be(GameFilePartRole.Rom);
            other.Parts.Single().DiscNumber.Should().Be(0);
        }

        [Test]
        public void should_keep_relative_paths_of_files_in_sub_folders()
        {
            var sets = GameFileSets.Build(_base, Files("sub/Game (Japan).iso"), f => 1);

            sets.Single().RelativePath.Should().Be(Path.Combine("sub", "Game (Japan).iso"));
            sets.Single().Parts.Single().Role.Should().Be(GameFilePartRole.DiscImage);
        }

        [Test]
        public void bin_without_cue_should_be_disc_image()
        {
            var sets = GameFileSets.Build(_base, Files("Game (USA) (Disc 1).bin", "Game (USA) (Disc 2).bin"), f => 1);

            sets.Single().Parts.Should().OnlyContain(p => p.Role == GameFilePartRole.DiscImage);
            sets.Single().RelativePath.Should().Be("Game (USA) (Disc 1).bin");
        }

        [Test]
        public void set_names_should_group_case_insensitively()
        {
            var sets = GameFileSets.Build(_base, Files("game (usa) (Disc 1).chd", "Game (USA) (Disc 2).chd"), f => 1);

            sets.Should().ContainSingle();
        }

        [Test]
        public void playlist_should_be_entry_point()
        {
            var sets = GameFileSets.Build(_base, Files("Game (USA) (Disc 1).chd", "Game (USA) (Disc 2).chd", "Game (USA).m3u"), f => 1);

            sets.Single().RelativePath.Should().Be("Game (USA).m3u");
        }

        [TestCase(".m3u", false, GameFilePartRole.Playlist)]
        [TestCase(".M3U", false, GameFilePartRole.Playlist)]
        [TestCase(".cue", false, GameFilePartRole.CueSheet)]
        [TestCase(".gdi", false, GameFilePartRole.CueSheet)]
        [TestCase(".ccd", false, GameFilePartRole.CueSheet)]
        [TestCase(".bin", true, GameFilePartRole.Track)]
        [TestCase(".raw", true, GameFilePartRole.Track)]
        [TestCase(".img", true, GameFilePartRole.Track)]
        [TestCase(".bin", false, GameFilePartRole.DiscImage)]
        [TestCase(".img", false, GameFilePartRole.DiscImage)]
        [TestCase(".chd", true, GameFilePartRole.DiscImage)]
        [TestCase(".iso", false, GameFilePartRole.DiscImage)]
        [TestCase(".raw", false, GameFilePartRole.Rom)]
        [TestCase(".sfc", false, GameFilePartRole.Rom)]
        [TestCase(".zip", false, GameFilePartRole.Rom)]
        public void part_role(string extension, bool setHasCue, GameFilePartRole expected)
        {
            GameFileSets.PartRole(extension, setHasCue).Should().Be(expected);
        }

        [Test]
        public void entry_point_should_prefer_playlist_then_cue_then_image()
        {
            var playlist = new GameFilePart { RelativePath = "a.m3u", Role = GameFilePartRole.Playlist };
            var cue = new GameFilePart { RelativePath = "a.cue", Role = GameFilePartRole.CueSheet };
            var track = new GameFilePart { RelativePath = "a.bin", Role = GameFilePartRole.Track };
            var image = new GameFilePart { RelativePath = "a.iso", Role = GameFilePartRole.DiscImage };
            var rom = new GameFilePart { RelativePath = "a.sfc", Role = GameFilePartRole.Rom };
            var other = new GameFilePart { RelativePath = "a.sub", Role = GameFilePartRole.Other };

            GameFileSets.EntryPoint(new List<GameFilePart> { track, image, cue, playlist }).Should().BeSameAs(playlist);
            GameFileSets.EntryPoint(new List<GameFilePart> { track, image, cue }).Should().BeSameAs(cue);
            GameFileSets.EntryPoint(new List<GameFilePart> { track, image }).Should().BeSameAs(image);
            GameFileSets.EntryPoint(new List<GameFilePart> { track, rom }).Should().BeSameAs(rom);
            GameFileSets.EntryPoint(new List<GameFilePart> { other, track }).Should().BeSameAs(other);
        }

        [TestCase("Game.chd", true)]
        [TestCase("Game.CHD", true)]
        [TestCase("Game.zip", true)]
        [TestCase("Game.m3u", true)]
        [TestCase("Game.gdi", true)]
        [TestCase("Game.bin", true)]
        [TestCase("Game.sub", true)]
        [TestCase("Game.mds", true)]
        [TestCase("Game.sfc", false)]
        [TestCase("Game.txt", false)]
        [TestCase("Game", false)]
        public void is_game_file_for_disc_platform(string path, bool expected)
        {
            GameFileSets.IsGameFile(DiscPlatform(), path).Should().Be(expected);
        }

        [TestCase("Game.sfc", true)]
        [TestCase("Game.SMC", true)]
        [TestCase("Game.7z", true)]
        [TestCase("Game.m3u", true)]
        [TestCase("Game.cue", true)]
        [TestCase("Game.bin", false)]
        [TestCase("Game.sub", false)]
        [TestCase("Game.nfo", false)]
        public void is_game_file_for_cartridge_platform(string path, bool expected)
        {
            GameFileSets.IsGameFile(CartridgePlatform(), path).Should().Be(expected);
        }
    }
}
