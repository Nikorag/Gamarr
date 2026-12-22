using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Download;
using NzbDrone.Core.GameMetadata;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Components;
using NzbDrone.Core.Games.Import;
using NzbDrone.Core.Games.Import.Archives;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.RootFolders;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Test.GamesTests.Components;
using NzbDrone.Core.Test.GamesTests.Import.ArchiveTests;
using NzbDrone.Core.VirusScanning;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.GamesTests.Import
{
    [TestFixture]
    public class GameImportServiceFixture : CoreTest<GameImportService>
    {
        private TestDiskProvider _disk;
        private string _downloads;
        private string _root;
        private Game _game;
        private PlatformRelease _release;
        private List<GameFile> _existing;
        private List<GameFile> _inserted;

        [SetUp]
        public void Setup()
        {
            Mocker.UseInMemoryComponents();
            _downloads = Path.Combine(TempFolder, "downloads");
            _root = Path.Combine(TempFolder, "roms");
            Directory.CreateDirectory(_downloads);
            Directory.CreateDirectory(_root);

            _disk = new TestDiskProvider();
            _existing = new List<GameFile>();
            _inserted = new List<GameFile>();

            _game = new Game { Id = 10, Title = "Super Mario World", CleanTitle = GameTitleNormalizer.Clean("Super Mario World") };
            _release = new PlatformRelease { Id = 1, GameId = 10, PlatformId = "snes", RootFolderPath = _root };

            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());
            Mocker.SetConstant<IPlatformRegistry>(Mocker.Resolve<PlatformRegistry>());
            Mocker.SetConstant<IGameReleaseParser>(Mocker.Resolve<GameReleaseParser>());
            Mocker.SetConstant<IDiskProvider>(_disk);
            Mocker.SetConstant<IDiskTransferService>(new DiskTransferService(_disk, TestLogger));
            Mocker.SetConstant<IGameArchiveService>(new GameArchiveService(TestLogger));
            Mocker.SetConstant<IFileHasher>(new FileHasher());
            Mocker.SetConstant<IGamePathBuilder>(Mocker.Resolve<GamePathBuilder>());

            Mocker.GetMock<IRootFolderService>().Setup(s => s.All()).Returns(new List<RootFolder>
            {
                new() { Id = 1, Path = _root, Layout = LibraryLayout.EmuDeck }
            });

            Mocker.GetMock<IGameFileRepository>().Setup(s => s.GetByPlatformReleaseId(1)).Returns(() => _existing.ToList());
            Mocker.GetMock<IGameFileRepository>().Setup(s => s.Insert(It.IsAny<GameFile>())).Returns<GameFile>(f =>
            {
                _inserted.Add(f);
                return f;
            });

            // The recycle bin deletes for real, so replaced files make room as they would in the app.
            Mocker.GetMock<IRecycleBinProvider>().Setup(s => s.DeleteFile(It.IsAny<string>(), It.IsAny<string>()))
                  .Returns<string, string>((path, subfolder) =>
                  {
                      File.Delete(path);
                      return path;
                  });

            GivenArchiveHandling(ArchiveHandling.Auto);
        }

        private void GivenArchiveHandling(ArchiveHandling handling)
        {
            Mocker.GetMock<IConfigService>().SetupGet(s => s.ArchiveHandling).Returns(handling);
        }

        private void GivenPlatform(string platformId)
        {
            _release.PlatformId = platformId;
        }

        private string Download(string relativePath, byte[] content)
        {
            var path = Path.Combine(_downloads, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, content);

            return path;
        }

        private string Download(string relativePath, string content)
        {
            return Download(relativePath, Encoding.UTF8.GetBytes(content));
        }

        private string Library(params string[] parts)
        {
            return Path.Combine(new[] { _root }.Concat(parts).ToArray());
        }

        private static string Cue(params string[] binNames)
        {
            var builder = new StringBuilder();

            for (var i = 0; i < binNames.Length; i++)
            {
                builder.Append($"FILE \"{binNames[i]}\" BINARY\r\n  TRACK {i + 1:00} MODE2/2352\r\n    INDEX 01 00:00:00\r\n");
            }

            return builder.ToString();
        }

        private ImportRequest Request(string sourcePath = null)
        {
            return new ImportRequest
            {
                SourcePath = sourcePath ?? _downloads,
                PlatformRelease = _release,
                Game = _game
            };
        }

        private static FileHashes Hash(byte[] bytes)
        {
            using var stream = new MemoryStream(bytes);

            return FileHasher.Hash(stream);
        }

        // Folder games (PC and modern consoles)

        private void GivenWindowsGame()
        {
            GivenPlatform("win");
            _game.Title = "The Witcher 3";
            _game.CleanTitle = GameTitleNormalizer.Clean("The Witcher 3");
        }

        [Test]
        public void should_import_gog_installer_and_its_parts_as_one_copy_in_a_game_folder()
        {
            GivenWindowsGame();
            var folder = "The Witcher 3 GOG";
            Download($"{folder}/setup_the_witcher_3_4.04_(64bit)_(12345).exe", TestArchives.Bytes(300, 1));
            Download($"{folder}/setup_the_witcher_3_4.04_(64bit)_(12345)-1.bin", TestArchives.Bytes(400, 2));
            Download($"{folder}/setup_the_witcher_3_4.04_(64bit)_(12345)-2.bin", TestArchives.Bytes(400, 3));
            Download($"{folder}/release.nfo", "leftover");

            var result = Subject.Import(Request(Path.Combine(_downloads, folder)));

            result.Problems.Should().BeEmpty();
            var file = result.Imported.Single();

            file.Parts.Should().HaveCount(3, "the .nfo is a download leftover");
            file.RelativePath.Should().Be(Path.Combine(folder, "setup_the_witcher_3_4.04_(64bit)_(12345).exe"));
            file.Quality.Quality.Should().Be(NzbDrone.Core.Qualities.Quality.Gog);
            file.Parts.Should().OnlyContain(p => p.Md5 == null, "folder games are not hashed");

            File.Exists(Library("win", folder, "setup_the_witcher_3_4.04_(64bit)_(12345)-2.bin")).Should().BeTrue();
            File.Exists(Library("win", folder, "release.nfo")).Should().BeFalse();
        }

        [Test]
        public void should_keep_an_installed_games_subfolders_and_empty_files()
        {
            GivenWindowsGame();
            var folder = "The Witcher 3";
            Download($"{folder}/bin/x64/witcher3.exe", TestArchives.Bytes(300, 1));
            Download($"{folder}/content/readme.txt", "part of the game");
            Download($"{folder}/content/blob0.zip", TestArchives.Bytes(50, 4));
            Download($"{folder}/content/empty.cfg", System.Array.Empty<byte>());

            var result = Subject.Import(Request(Path.Combine(_downloads, folder)));

            result.Problems.Should().BeEmpty();
            var file = result.Imported.Single();

            file.Parts.Should().HaveCount(4);
            file.RelativePath.Should().Be(Path.Combine(folder, "bin", "x64", "witcher3.exe"));
            file.Quality.Quality.Should().Be(NzbDrone.Core.Qualities.Quality.Portable);

            File.Exists(Library("win", folder, "bin", "x64", "witcher3.exe")).Should().BeTrue();
            File.Exists(Library("win", folder, "content", "blob0.zip")).Should().BeTrue("an archive beside other files is the game's own");
            File.Exists(Library("win", folder, "content", "empty.cfg")).Should().BeTrue();
        }

        [Test]
        public void should_extract_a_folder_game_delivered_as_an_archive()
        {
            GivenWindowsGame();
            var folder = "The Witcher 3 ISO";
            Directory.CreateDirectory(Path.Combine(_downloads, folder));
            TestArchives.CreateZip(Path.Combine(_downloads, folder, "witcher3.zip"),
                ("witcher3.iso", TestArchives.Bytes(500, 1)),
                ("autorun.inf", TestArchives.Bytes(10, 2)));

            var result = Subject.Import(Request(Path.Combine(_downloads, folder)));

            result.Problems.Should().BeEmpty();
            var file = result.Imported.Single();

            file.Parts.Select(p => Path.GetFileName(p.RelativePath)).Should().BeEquivalentTo("witcher3.iso", "autorun.inf");
            file.RelativePath.Should().Be(Path.Combine(folder, "witcher3.iso"));
            File.Exists(Library("win", folder, "witcher3.iso")).Should().BeTrue();
        }

        // Updates and DLC

        private GameComponent GivenHeldBaseGame()
        {
            GivenPlatform("switch");
            var baseComponent = Mocker.Resolve<IGameComponentService>().GetBase(_release);

            Directory.CreateDirectory(Library("switch"));
            File.WriteAllBytes(Library("switch", "Super Mario World (USA).nsp"), TestArchives.Bytes(50, 9));
            _existing.Add(new GameFile { Id = 1, PlatformReleaseId = 1, ComponentId = baseComponent.Id, Parts = new List<GameFilePart> { new() { RelativePath = "Super Mario World (USA).nsp" } } });
            _release.Path = Library("switch");

            return baseComponent;
        }

        [Test]
        public void should_import_dlc_into_the_games_dlc_folder_without_replacing_the_game()
        {
            GivenHeldBaseGame();
            var dlc = Mocker.Resolve<IGameComponentService>().SyncDlc(_release, new[] { new GameMetadataDlc { SourceId = "7", Title = "Booster Pass" } }, "igdb").Single();

            Download("Super Mario World Booster Pass DLC.nsp", TestArchives.Bytes(100, 1));

            var result = Subject.Import(Request());

            result.Problems.Should().BeEmpty();
            var file = result.Imported.Single();

            file.ComponentId.Should().Be(dlc.Id);
            file.RelativePath.Should().Be(Path.Combine("Super Mario World", "dlc", "Super Mario World Booster Pass DLC", "Super Mario World Booster Pass DLC.nsp"));
            File.Exists(Library("switch", "Super Mario World (USA).nsp")).Should().BeTrue("a DLC never replaces the game");
            Mocker.GetMock<IRecycleBinProvider>().Verify(s => s.DeleteFile(It.IsAny<string>(), It.IsAny<string>()), Times.Never());
        }

        [Test]
        public void should_refuse_dlc_the_game_is_not_known_to_have()
        {
            GivenHeldBaseGame();
            Download("Super Mario World Mystery DLC.nsp", TestArchives.Bytes(100, 1));

            var result = Subject.Import(Request());

            result.Imported.Should().BeEmpty();
            result.Problems.Should().ContainSingle(p => p.Contains("no DLC called 'Mystery'"));
        }

        [Test]
        public void should_keep_only_the_newest_update()
        {
            GivenHeldBaseGame();
            Mocker.GetMock<IConfigService>().SetupGet(s => s.UpdatesToKeep).Returns(1);
            Mocker.GetMock<IGameFileRepository>().Setup(s => s.Insert(It.IsAny<GameFile>())).Returns<GameFile>(f =>
            {
                _inserted.Add(f);
                _existing.Add(f);
                return f;
            });

            var components = Mocker.Resolve<IGameComponentService>();
            var old = components.GetOrAddUpdate(_release, "1.0");
            var oldPath = Path.Combine("Super Mario World", "update", "Super Mario World Update v1.0", "Super Mario World Update v1.0.nsp");
            Directory.CreateDirectory(Path.GetDirectoryName(Library("switch", oldPath)));
            File.WriteAllBytes(Library("switch", oldPath), TestArchives.Bytes(10, 3));
            _existing.Add(new GameFile { Id = 2, PlatformReleaseId = 1, ComponentId = old.Id, Parts = new List<GameFilePart> { new() { RelativePath = oldPath } } });

            Download("Super Mario World Update v2.0.nsp", TestArchives.Bytes(100, 1));

            var result = Subject.Import(Request());

            result.Problems.Should().BeEmpty();
            var file = result.Imported.Single();

            components.Get(file.ComponentId.Value).Key.Should().Be("2.0");
            File.Exists(Library("switch", oldPath)).Should().BeFalse();
            Directory.Exists(Path.GetDirectoryName(Library("switch", oldPath))).Should().BeFalse("its folder is left empty");
            File.Exists(Library("switch", file.RelativePath)).Should().BeTrue();
            components.GetByPlatformReleaseId(1).Should().NotContain(c => c.Key == "1.0");
            VerifyEventPublished<GameFileDeletedEvent>();
        }

        [Test]
        public void should_keep_every_update_when_told_to()
        {
            GivenHeldBaseGame();
            Mocker.GetMock<IConfigService>().SetupGet(s => s.UpdatesToKeep).Returns(0);

            var old = Mocker.Resolve<IGameComponentService>().GetOrAddUpdate(_release, "1.0");
            _existing.Add(new GameFile { Id = 2, PlatformReleaseId = 1, ComponentId = old.Id, Parts = new List<GameFilePart> { new() { RelativePath = "old.nsp" } } });

            Download("Super Mario World Update v2.0.nsp", TestArchives.Bytes(100, 1));

            Subject.Import(Request()).Problems.Should().BeEmpty();

            Mocker.GetMock<IGameFileRepository>().Verify(s => s.Delete(It.IsAny<GameFile>()), Times.Never());
        }

        // Loose files

        [Test]
        public void should_import_loose_rom_into_emudeck_platform_folder_with_checksums()
        {
            var rom = TestArchives.Bytes(4096, 1);
            var source = Download("Super Mario World (USA).sfc", rom);

            var result = Subject.Import(Request());

            result.Problems.Should().BeEmpty();
            result.Success.Should().BeTrue();

            var destination = Library("snes", "Super Mario World (USA).sfc");
            File.ReadAllBytes(destination).Should().Equal(rom);
            File.Exists(source).Should().BeFalse("an import with no download client moves");

            var file = result.Imported.Single();
            var expected = Hash(rom);

            file.RelativePath.Should().Be("Super Mario World (USA).sfc");
            file.GameId.Should().Be(10);
            file.PlatformReleaseId.Should().Be(1);
            file.Regions.Should().Equal(Region.Usa);
            file.OriginalFilePath.Should().Be(source);
            file.Parts.Should().ContainSingle();
            file.Parts[0].Size.Should().Be(4096);
            file.Parts[0].Role.Should().Be(GameFilePartRole.Rom);
            file.Parts[0].Crc32.Should().Be(expected.Crc32);
            file.Parts[0].Md5.Should().Be(expected.Md5);
            file.Parts[0].Sha1.Should().Be(expected.Sha1);

            _inserted.Should().Equal(file);
            _release.Path.Should().Be(Library("snes"));
            Mocker.GetMock<IPlatformReleaseService>().Verify(s => s.Update(_release), Times.Once());
            VerifyEventPublished<GameImportedEvent>();
        }

        [Test]
        public void should_import_a_single_file_source_path()
        {
            var source = Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));

            var result = Subject.Import(Request(source));

            result.Success.Should().BeTrue();
            File.Exists(Library("snes", "Super Mario World (USA).sfc")).Should().BeTrue();
        }

        [Test]
        public void should_place_files_in_existing_release_path()
        {
            _release.Path = Path.Combine(TempFolder, "elsewhere", "snes");
            Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));

            Subject.Import(Request()).Success.Should().BeTrue();

            File.Exists(Path.Combine(_release.Path, "Super Mario World (USA).sfc")).Should().BeTrue();
            Mocker.GetMock<IPlatformReleaseService>().Verify(s => s.Update(It.IsAny<PlatformRelease>()), Times.Never());
        }

        [Test]
        public void should_copy_when_download_client_cannot_move_files()
        {
            var source = Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));
            var request = Request();
            request.DownloadItem = new DownloadClientItem { CanMoveFiles = false };

            Subject.Import(request).Success.Should().BeTrue();

            File.Exists(source).Should().BeTrue();
            File.Exists(Library("snes", "Super Mario World (USA).sfc")).Should().BeTrue();
            _disk.HardLinkAttempts.Should().BeEmpty();
        }

        [Test]
        public void should_try_hardlink_when_download_client_cannot_move_files_and_hardlinks_are_enabled()
        {
            Mocker.GetMock<IConfigService>().SetupGet(s => s.CopyUsingHardlinks).Returns(true);

            var source = Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));
            var request = Request();
            request.DownloadItem = new DownloadClientItem { CanMoveFiles = false };

            Subject.Import(request).Success.Should().BeTrue();

            File.Exists(source).Should().BeTrue();
            _disk.HardLinkAttempts.Should().Equal(Library("snes", "Super Mario World (USA).sfc"));
        }

        [Test]
        public void should_move_when_download_client_can_move_files()
        {
            var source = Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));
            var request = Request();
            request.DownloadItem = new DownloadClientItem { CanMoveFiles = true };

            Subject.Import(request).Success.Should().BeTrue();

            File.Exists(source).Should().BeFalse();
        }

        [Test]
        public void explicit_move_should_move_even_when_download_client_cannot_move_files()
        {
            var source = Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));
            var request = Request();
            request.DownloadItem = new DownloadClientItem { CanMoveFiles = false };
            request.Transfer = ImportTransfer.Move;

            Subject.Import(request).Success.Should().BeTrue();

            File.Exists(source).Should().BeFalse();
        }

        [Test]
        public void explicit_copy_should_keep_source()
        {
            var source = Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));
            var request = Request();
            request.Transfer = ImportTransfer.Copy;

            Subject.Import(request).Success.Should().BeTrue();

            File.Exists(source).Should().BeTrue();
            File.Exists(Library("snes", "Super Mario World (USA).sfc")).Should().BeTrue();
        }

        [Test]
        public void should_set_permissions_on_new_folders_and_files_when_enabled()
        {
            PosixOnly();

            Mocker.GetMock<IConfigService>().SetupGet(s => s.SetPermissionsLinux).Returns(true);
            Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));

            Subject.Import(Request()).Success.Should().BeTrue();

            _disk.PermissionsSet.Should().Equal(Library("snes"), Library("snes", "Super Mario World (USA).sfc"));
        }

        [Test]
        public void should_not_set_permissions_when_disabled()
        {
            Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));

            Subject.Import(Request()).Success.Should().BeTrue();

            _disk.PermissionsSet.Should().BeEmpty();
        }

        [Test]
        public void should_report_missing_source()
        {
            var result = Subject.Import(Request(Path.Combine(_downloads, "nope")));

            result.Success.Should().BeFalse();
            result.Problems.Should().ContainSingle(p => p.Contains("does not exist"));
        }

        [Test]
        public void should_report_unknown_platform()
        {
            GivenPlatform("not-a-platform");

            Subject.Import(Request()).Problems.Should().ContainSingle(p => p.Contains("Unknown platform"));
        }

        [Test]
        public void should_report_when_no_game_files_found()
        {
            Download("readme.txt", "hello");

            var result = Subject.Import(Request());

            result.Problems.Should().ContainSingle(p => p.StartsWith("No ") && p.EndsWith("game files were found"));
            result.Imported.Should().BeEmpty();
        }

        [Test]
        public void should_report_empty_file()
        {
            Download("Super Mario World (USA).sfc", new byte[0]);

            var result = Subject.Import(Request());

            result.Problems.Should().ContainSingle(p => p.Contains("is empty"));
            Directory.Exists(Library("snes")).Should().BeFalse();
        }

        // Free space

        [Test]
        public void should_refuse_import_that_would_leave_less_than_minimum_free_space()
        {
            Mocker.GetMock<IConfigService>().SetupGet(s => s.MinimumFreeSpaceWhenImporting).Returns(int.MaxValue);
            var source = Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));

            var result = Subject.Import(Request());

            ExceptionVerification.ExpectedWarns(1);

            result.Success.Should().BeFalse();
            result.Problems.Should().ContainSingle(p => p.Contains("would leave less than"));
            File.Exists(source).Should().BeTrue();
            Directory.Exists(Library("snes")).Should().BeFalse();
            _inserted.Should().BeEmpty();
        }

        [Test]
        public void should_refuse_to_extract_archive_without_free_space()
        {
            GivenPlatform("psx");
            Mocker.GetMock<IConfigService>().SetupGet(s => s.MinimumFreeSpaceWhenImporting).Returns(int.MaxValue);
            TestArchives.CreateZip(Path.Combine(_downloads, "Game (USA).zip"),
                ("Game (USA).cue", Encoding.UTF8.GetBytes(Cue("Game (USA).bin"))),
                ("Game (USA).bin", TestArchives.Bytes(2000, 1)));

            var result = Subject.Import(Request());

            result.Problems.Should().ContainSingle(p => p.Contains("would leave less than"));
            Directory.Exists(Library(".gamarr-staging")).Should().BeFalse();
            Directory.Exists(Library("psx")).Should().BeFalse();
        }

        [Test]
        public void should_skip_free_space_check_when_configured()
        {
            Mocker.GetMock<IConfigService>().SetupGet(s => s.MinimumFreeSpaceWhenImporting).Returns(int.MaxValue);
            Mocker.GetMock<IConfigService>().SetupGet(s => s.SkipFreeSpaceCheckWhenImporting).Returns(true);
            Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));

            Subject.Import(Request()).Success.Should().BeTrue();

            File.Exists(Library("snes", "Super Mario World (USA).sfc")).Should().BeTrue();
        }

        [Test]
        public void should_import_when_free_space_is_unknown()
        {
            _disk.FreeSpaceUnknown = true;
            Mocker.GetMock<IConfigService>().SetupGet(s => s.MinimumFreeSpaceWhenImporting).Returns(100);
            Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));

            Subject.Import(Request()).Success.Should().BeTrue();
        }

        [Test]
        public void should_not_recycle_old_copy_when_new_copy_does_not_fit()
        {
            Mocker.GetMock<IConfigService>().SetupGet(s => s.MinimumFreeSpaceWhenImporting).Returns(int.MaxValue);
            var old = GivenExistingFile("Super Mario World (Europe).sfc", Region.Europe);
            Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));

            var result = Subject.Import(Request());

            ExceptionVerification.ExpectedWarns(1);

            result.Success.Should().BeFalse();
            File.Exists(Library("snes", "Super Mario World (Europe).sfc")).Should().BeTrue();
            Mocker.GetMock<IGameFileRepository>().Verify(s => s.Delete(old), Times.Never());
            VerifyEventNotPublished<GameFileDeletedEvent>();
        }

        // Multi-disc

        [Test]
        public void should_import_multi_disc_set_into_folder_with_generated_playlist()
        {
            GivenPlatform("psx");
            _game.Title = "Final Quest";
            _game.CleanTitle = GameTitleNormalizer.Clean(_game.Title);

            Download("Final Quest (USA) (Disc 1).cue", Cue("Final Quest (USA) (Disc 1).bin"));
            Download("Final Quest (USA) (Disc 1).bin", TestArchives.Bytes(3000, 1));
            Download("Final Quest (USA) (Disc 2).cue", Cue("Final Quest (USA) (Disc 2).bin"));
            Download("Final Quest (USA) (Disc 2).bin", TestArchives.Bytes(3000, 2));

            var result = Subject.Import(Request());

            result.Problems.Should().BeEmpty();

            var folder = Library("psx", "Final Quest (USA)");
            Directory.GetFiles(folder).Select(Path.GetFileName).Should().BeEquivalentTo(
                "Final Quest (USA) (Disc 1).cue",
                "Final Quest (USA) (Disc 1).bin",
                "Final Quest (USA) (Disc 2).cue",
                "Final Quest (USA) (Disc 2).bin",
                "Final Quest (USA).m3u");

            File.ReadAllText(Path.Combine(folder, "Final Quest (USA).m3u")).Should().Be("Final Quest (USA) (Disc 1).cue\nFinal Quest (USA) (Disc 2).cue\n");

            var file = result.Imported.Single();
            var playlist = Path.Combine("Final Quest (USA)", "Final Quest (USA).m3u");

            file.RelativePath.Should().Be(playlist);
            file.Parts.Should().HaveCount(5);
            file.Parts[0].RelativePath.Should().Be(playlist);
            file.Parts[0].Role.Should().Be(GameFilePartRole.Playlist);
            file.Parts[0].Crc32.Should().NotBeNullOrEmpty();
            file.Parts.Count(p => p.Role == GameFilePartRole.Track).Should().Be(2);
            file.DiscCount.Should().Be(2);
            _release.Path.Should().Be(Library("psx"));
        }

        [Test]
        public void should_keep_shipped_playlist_instead_of_generating_one()
        {
            GivenPlatform("psx");
            Download("Super Mario World (USA) (Disc 1).chd", TestArchives.Bytes(100, 1));
            Download("Super Mario World (USA) (Disc 2).chd", TestArchives.Bytes(100, 2));
            Download("Super Mario World (USA).m3u", "Super Mario World (USA) (Disc 1).chd\nSuper Mario World (USA) (Disc 2).chd\n");

            var result = Subject.Import(Request());

            result.Problems.Should().BeEmpty();
            result.Imported.Single().Parts.Count(p => p.Role == GameFilePartRole.Playlist).Should().Be(1);
            result.Imported.Single().RelativePath.Should().Be(Path.Combine("Super Mario World (USA)", "Super Mario World (USA).m3u"));
        }

        [Test]
        public void single_disc_cue_set_should_get_folder_but_no_playlist()
        {
            GivenPlatform("psx");
            Download("Super Mario World (USA).cue", Cue("Super Mario World (USA).bin"));
            Download("Super Mario World (USA).bin", TestArchives.Bytes(100, 1));

            var result = Subject.Import(Request());

            result.Problems.Should().BeEmpty();
            Directory.GetFiles(Library("psx", "Super Mario World (USA)")).Should().HaveCount(2);
            result.Imported.Single().RelativePath.Should().Be(Path.Combine("Super Mario World (USA)", "Super Mario World (USA).cue"));
        }

        // Validation

        [Test]
        public void should_reject_cue_that_references_missing_bin()
        {
            GivenPlatform("psx");
            Download("Super Mario World (USA).cue", Cue("Super Mario World (USA) (Track 1).bin", "Super Mario World (USA) (Track 2).bin"));
            var track = Download("Super Mario World (USA) (Track 1).bin", TestArchives.Bytes(100, 1));

            var result = Subject.Import(Request());

            result.Success.Should().BeFalse();
            result.Problems.Should().ContainSingle(p => p.Contains("refers to Super Mario World (USA) (Track 2).bin, which is missing"));
            File.Exists(track).Should().BeTrue();
            Directory.Exists(Library("psx")).Should().BeFalse();
            _inserted.Should().BeEmpty();
        }

        [Test]
        public void should_reject_cue_that_points_outside_its_folder()
        {
            GivenPlatform("psx");
            Download("Super Mario World (USA).cue", Cue("../Super Mario World (USA).bin"));
            Download("Super Mario World (USA).bin", TestArchives.Bytes(100, 1));

            var result = Subject.Import(Request());

            result.Problems.Should().ContainSingle(p => p.Contains("points outside its folder"));
        }

        [Test]
        public void should_report_missing_disc()
        {
            GivenPlatform("psx");
            Download("Super Mario World (USA) (Disc 1).chd", TestArchives.Bytes(100, 1));
            Download("Super Mario World (USA) (Disc 3).chd", TestArchives.Bytes(100, 3));

            var result = Subject.Import(Request());

            result.Problems.Should().ContainSingle(p => p.Contains("Disc 2 of 3 is missing"));
            _inserted.Should().BeEmpty();
        }

        [Test]
        public void should_reject_set_with_only_sheets()
        {
            GivenPlatform("psx");
            Download("Super Mario World (USA).m3u", "Super Mario World (USA).m3u\n");

            var result = Subject.Import(Request());

            result.Problems.Should().Contain(p => p.Contains("only sheets or playlists"));
        }

        // Archives

        [Test]
        public void should_keep_zip_holding_single_rom_for_platform_that_loads_zips()
        {
            var zip = Path.Combine(_downloads, "Super Mario World (USA).zip");
            TestArchives.CreateZip(zip, ("Super Mario World (USA).sfc", TestArchives.Bytes(500, 1)));
            var zipBytes = File.ReadAllBytes(zip);

            var result = Subject.Import(Request());

            result.Problems.Should().BeEmpty();
            File.ReadAllBytes(Library("snes", "Super Mario World (USA).zip")).Should().Equal(zipBytes);
            File.Exists(Library("snes", "Super Mario World (USA).sfc")).Should().BeFalse();

            var file = result.Imported.Single();
            file.RelativePath.Should().Be("Super Mario World (USA).zip");
            file.Parts.Single().Crc32.Should().Be(Hash(zipBytes).Crc32);
            file.Regions.Should().Equal(Region.Usa);
        }

        [Test]
        public void should_extract_zip_holding_disc_images()
        {
            GivenPlatform("psx");
            var zip = Path.Combine(_downloads, "Super Mario World (USA).zip");
            var bin = TestArchives.Bytes(2000, 1);
            TestArchives.CreateZip(zip,
                ("Super Mario World (USA).cue", Encoding.UTF8.GetBytes(Cue("Super Mario World (USA).bin"))),
                ("Super Mario World (USA).bin", bin),
                ("readme.txt", Encoding.UTF8.GetBytes("synthetic")));

            var result = Subject.Import(Request());

            result.Problems.Should().BeEmpty();

            var folder = Library("psx", "Super Mario World (USA)");
            Directory.GetFiles(folder).Select(Path.GetFileName).Should().BeEquivalentTo("Super Mario World (USA).cue", "Super Mario World (USA).bin");
            File.ReadAllBytes(Path.Combine(folder, "Super Mario World (USA).bin")).Should().Equal(bin);
            File.Exists(zip).Should().BeTrue("the archive itself is not imported");
            Directory.Exists(Library(".gamarr-staging")).Should().BeFalse();
        }

        [Test]
        public void should_extract_multi_disc_zip_and_generate_playlist()
        {
            GivenPlatform("psx");
            TestArchives.CreateZip(Path.Combine(_downloads, "Super Mario World (USA).zip"),
                ("Super Mario World (USA) (Disc 1).chd", TestArchives.Bytes(200, 1)),
                ("Super Mario World (USA) (Disc 2).chd", TestArchives.Bytes(200, 2)));

            var result = Subject.Import(Request());

            result.Problems.Should().BeEmpty();
            File.ReadAllText(Library("psx", "Super Mario World (USA)", "Super Mario World (USA).m3u"))
                .Should().Be("Super Mario World (USA) (Disc 1).chd\nSuper Mario World (USA) (Disc 2).chd\n");
            Directory.Exists(Library(".gamarr-staging")).Should().BeFalse();
        }

        [Test]
        public void should_extract_single_rom_zip_when_always_extracting()
        {
            GivenArchiveHandling(ArchiveHandling.AlwaysExtract);
            var rom = TestArchives.Bytes(500, 1);
            TestArchives.CreateZip(Path.Combine(_downloads, "Super Mario World (USA).zip"), ("Super Mario World (USA).sfc", rom));

            var result = Subject.Import(Request());

            result.Problems.Should().BeEmpty();
            File.ReadAllBytes(Library("snes", "Super Mario World (USA).sfc")).Should().Equal(rom);
            File.Exists(Library("snes", "Super Mario World (USA).zip")).Should().BeFalse();
            result.Imported.Single().Parts.Single().Crc32.Should().Be(Hash(rom).Crc32);
            Directory.Exists(Library(".gamarr-staging")).Should().BeFalse();
        }

        [Test]
        public void should_report_archive_platform_cannot_load_when_never_extracting()
        {
            GivenPlatform("ps2");
            GivenArchiveHandling(ArchiveHandling.NeverExtract);
            TestArchives.CreateZip(Path.Combine(_downloads, "Super Mario World (USA).zip"), ("Super Mario World (USA).iso", TestArchives.Bytes(500, 1)));

            var result = Subject.Import(Request());

            result.Success.Should().BeFalse();
            result.Problems.Should().ContainSingle(p => p.Contains("needs extracting") && p.Contains("extraction is turned off"));
            Directory.Exists(Library("ps2")).Should().BeFalse();
            Directory.Exists(Library(".gamarr-staging")).Should().BeFalse();
        }

        [Test]
        public void should_keep_loadable_archive_when_never_extracting()
        {
            GivenArchiveHandling(ArchiveHandling.NeverExtract);
            TestArchives.CreateZip(Path.Combine(_downloads, "Super Mario World (USA).zip"),
                ("Super Mario World (USA).sfc", TestArchives.Bytes(500, 1)),
                ("Super Mario World (USA) [hack].sfc", TestArchives.Bytes(500, 2)));

            var result = Subject.Import(Request());

            result.Problems.Should().BeEmpty();
            File.Exists(Library("snes", "Super Mario World (USA).zip")).Should().BeTrue();
        }

        [TestCase(ArchiveHandling.Auto)]
        [TestCase(ArchiveHandling.AlwaysExtract)]
        [TestCase(ArchiveHandling.NeverExtract)]
        public void should_keep_an_arcade_romset_whole(ArchiveHandling handling)
        {
            // A romset zip holds the game's chip dumps: they are not separate ROMs and must stay in the zip.
            GivenPlatform("arcade");
            GivenArchiveHandling(handling);
            TestArchives.CreateZip(Path.Combine(_downloads, "Super Mario World (USA).zip"),
                ("smw.p1", TestArchives.Bytes(500, 1)),
                ("smw.c1", TestArchives.Bytes(500, 2)));

            var result = Subject.Import(Request());

            result.Problems.Should().BeEmpty();
            File.Exists(Library("arcade", "Super Mario World (USA).zip")).Should().BeTrue();
            result.Imported.Single().Parts.Single().RelativePath.Should().Be("Super Mario World (USA).zip");
            Directory.Exists(Library(".gamarr-staging")).Should().BeFalse();
        }

        [Test]
        public void should_report_unsafe_archive()
        {
            TestArchives.CreateZip(Path.Combine(_downloads, "Super Mario World (USA).zip"), ("../evil.sfc", TestArchives.Bytes(10, 1)));

            var result = Subject.Import(Request());

            result.Problems.Should().ContainSingle(p => p.StartsWith("Super Mario World (USA).zip was not imported"));
            _inserted.Should().BeEmpty();
        }

        [Test]
        public void should_leave_other_imports_staging_folders_alone()
        {
            GivenPlatform("psx");
            var other = Library(".gamarr-staging", "other-import");
            Directory.CreateDirectory(other);
            TestArchives.CreateZip(Path.Combine(_downloads, "Super Mario World (USA).zip"),
                ("Super Mario World (USA) (Disc 1).chd", TestArchives.Bytes(200, 1)),
                ("Super Mario World (USA) (Disc 2).chd", TestArchives.Bytes(200, 2)));

            Subject.Import(Request()).Problems.Should().BeEmpty();

            Directory.GetDirectories(Library(".gamarr-staging")).Should().Equal(other);
        }

        [Test]
        public void preview_should_describe_archive_contents_without_writing()
        {
            GivenPlatform("psx");
            TestArchives.CreateZip(Path.Combine(_downloads, "Super Mario World (USA).zip"),
                ("Super Mario World (USA) (Disc 1).chd", TestArchives.Bytes(200, 1)),
                ("Super Mario World (USA) (Disc 2).chd", TestArchives.Bytes(200, 2)));

            var preview = Subject.Preview(_downloads, Mocker.Resolve<IPlatformRegistry>().Get("psx"), _game);

            preview.Problems.Should().BeEmpty();

            var set = preview.Sets.Single();
            set.FromArchive.Should().Be("Super Mario World (USA).zip");
            set.MatchesGame.Should().BeTrue();
            set.Title.Should().Be("Super Mario World");
            set.Set.Parts.Should().HaveCount(2);
            set.Set.Parts.Should().OnlyContain(p => p.Size == 200);

            Directory.GetFileSystemEntries(_root).Should().BeEmpty();
            Directory.GetFileSystemEntries(_downloads).Should().HaveCount(1);
        }

        [Test]
        public void preview_should_describe_kept_archive_and_loose_files()
        {
            TestArchives.CreateZip(Path.Combine(_downloads, "Super Mario World (USA).zip"), ("Super Mario World (USA).sfc", TestArchives.Bytes(500, 1)));
            Download("Other Game (Japan).sfc", TestArchives.Bytes(10, 2));

            var preview = Subject.Preview(_downloads, Mocker.Resolve<IPlatformRegistry>().Get("snes"), _game);

            preview.Sets.Should().HaveCount(2);
            preview.Sets.Single(s => s.MatchesGame).FromArchive.Should().BeNull();
            preview.Sets.Single(s => s.MatchesGame).Set.RelativePath.Should().Be("Super Mario World (USA).zip");
            preview.Sets.Single(s => !s.MatchesGame).Title.Should().Be("Other Game");
        }

        [Test]
        public void preview_should_report_validation_problems_per_set()
        {
            GivenPlatform("psx");
            Download("Super Mario World (USA).cue", Cue("Super Mario World (USA).bin"));

            var preview = Subject.Preview(_downloads, Mocker.Resolve<IPlatformRegistry>().Get("psx"), _game);

            preview.Sets.Single().Problems.Should().Contain(p => p.Contains("which is missing"));
        }

        // Skipped files

        [Test]
        public void should_ignore_junk_files()
        {
            Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));
            var nfo = Download("release.nfo", "synthetic");
            var txt = Download("readme.txt", "synthetic");
            Download("__MACOSX/._Super Mario World (USA).sfc", TestArchives.Bytes(10, 9));

            var result = Subject.Import(Request());

            result.Problems.Should().BeEmpty();
            result.Imported.Should().ContainSingle();
            Directory.GetFiles(Library("snes"), "*", SearchOption.AllDirectories).Select(Path.GetFileName).Should().Equal("Super Mario World (USA).sfc");
            File.Exists(nfo).Should().BeTrue();
            File.Exists(txt).Should().BeTrue();
        }

        [Test]
        public void preview_should_list_unknown_files_but_not_junk()
        {
            Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));
            Download("release.nfo", "synthetic");
            Download("readme.txt", "synthetic");
            Download("manual.pdf", "synthetic");

            var preview = Subject.Preview(_downloads, Mocker.Resolve<IPlatformRegistry>().Get("snes"), _game);

            preview.Sets.Should().ContainSingle();
            preview.IgnoredFiles.Should().Equal("manual.pdf");
        }

        // Upgrades

        private GameFile GivenExistingFile(string relativePath, Region region)
        {
            _release.Path = Library("snes");
            Directory.CreateDirectory(_release.Path);
            File.WriteAllBytes(Path.Combine(_release.Path, relativePath), TestArchives.Bytes(50, 99));

            var old = new GameFile
            {
                Id = 5,
                GameId = 10,
                PlatformReleaseId = 1,
                RelativePath = relativePath,
                Regions = new List<Region> { region },
                Parts = new List<GameFilePart> { new() { RelativePath = relativePath, Size = 50, Role = GameFilePartRole.Rom } }
            };

            _existing.Add(old);

            return old;
        }

        [Test]
        public void should_recycle_competing_files_on_upgrade()
        {
            var old = GivenExistingFile("Super Mario World (Europe).sfc", Region.Europe);
            Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));

            var result = Subject.Import(Request());

            result.Problems.Should().BeEmpty();
            File.Exists(Library("snes", "Super Mario World (Europe).sfc")).Should().BeFalse();
            File.Exists(Library("snes", "Super Mario World (USA).sfc")).Should().BeTrue();

            Mocker.GetMock<IRecycleBinProvider>().Verify(s => s.DeleteFile(Library("snes", "Super Mario World (Europe).sfc"), It.IsAny<string>()), Times.Once());
            Mocker.GetMock<IGameFileRepository>().Verify(s => s.Delete(old), Times.Once());
            Mocker.GetMock<IEventAggregator>().Verify(s => s.PublishEvent(It.Is<GameFileDeletedEvent>(e => e.GameFile == old && e.Reason == GameFileDeleteReason.Upgrade)), Times.Once());
            Mocker.GetMock<IEventAggregator>().Verify(s => s.PublishEvent(It.Is<GameImportedEvent>(e => e.IsUpgrade && e.ReplacedFiles.Single() == old)), Times.Once());
        }

        [Test]
        public void should_replace_old_copy_with_same_file_name()
        {
            GivenExistingFile("Super Mario World (USA).sfc", Region.Usa);
            var rom = TestArchives.Bytes(100, 1);
            Download("Super Mario World (USA).sfc", rom);

            var result = Subject.Import(Request());

            result.Problems.Should().BeEmpty();
            File.ReadAllBytes(Library("snes", "Super Mario World (USA).sfc")).Should().Equal(rom);
            VerifyEventPublished<GameFileDeletedEvent>();
        }

        [Test]
        public void should_remove_empty_folder_of_recycled_multi_file_copy()
        {
            GivenPlatform("psx");
            _release.Path = Library("psx");
            var oldFolder = Library("psx", "Super Mario World (Europe)");
            Directory.CreateDirectory(oldFolder);
            File.WriteAllText(Path.Combine(oldFolder, "Super Mario World (Europe).cue"), Cue("Super Mario World (Europe).bin"));
            File.WriteAllBytes(Path.Combine(oldFolder, "Super Mario World (Europe).bin"), TestArchives.Bytes(10, 1));

            var old = new GameFile
            {
                Id = 5,
                Regions = new List<Region> { Region.Europe },
                Parts = new List<GameFilePart>
                {
                    new() { RelativePath = Path.Combine("Super Mario World (Europe)", "Super Mario World (Europe).cue"), Role = GameFilePartRole.CueSheet },
                    new() { RelativePath = Path.Combine("Super Mario World (Europe)", "Super Mario World (Europe).bin"), Role = GameFilePartRole.Track }
                }
            };
            _existing.Add(old);

            Download("Super Mario World (USA).chd", TestArchives.Bytes(100, 1));

            Subject.Import(Request()).Problems.Should().BeEmpty();

            Directory.Exists(oldFolder).Should().BeFalse();
            File.Exists(Library("psx", "Super Mario World (USA).chd")).Should().BeTrue();
        }

        [Test]
        public void should_recycle_old_copy_whose_parts_are_in_different_folders()
        {
            GivenPlatform("psx");
            _release.Path = Library("psx");
            var oldFolder = Library("psx", "Old");
            Directory.CreateDirectory(oldFolder);
            File.WriteAllBytes(Path.Combine(oldFolder, "Super Mario World (Europe) (Disc 1).chd"), TestArchives.Bytes(10, 1));
            File.WriteAllBytes(Library("psx", "Super Mario World (Europe) (Disc 2).chd"), TestArchives.Bytes(10, 2));

            var old = new GameFile
            {
                Id = 5,
                Regions = new List<Region> { Region.Europe },
                Parts = new List<GameFilePart>
                {
                    new() { RelativePath = Path.Combine("Old", "Super Mario World (Europe) (Disc 1).chd"), Role = GameFilePartRole.DiscImage, DiscNumber = 1 },
                    new() { RelativePath = "Super Mario World (Europe) (Disc 2).chd", Role = GameFilePartRole.DiscImage, DiscNumber = 2 }
                }
            };
            _existing.Add(old);

            Download("Super Mario World (USA).chd", TestArchives.Bytes(100, 1));

            Subject.Import(Request()).Problems.Should().BeEmpty();

            File.Exists(Library("psx", "Super Mario World (Europe) (Disc 2).chd")).Should().BeFalse();
            Directory.Exists(oldFolder).Should().BeTrue("the parts don't share one folder, so no folder is removed");
            Mocker.GetMock<IGameFileRepository>().Verify(s => s.Delete(old), Times.Once());
        }

        [Test]
        public void should_not_recycle_other_variants()
        {
            _release.VariantMonitoring = VariantMonitoring.AllVariants;
            GivenExistingFile("Super Mario World (Europe).sfc", Region.Europe);
            Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));

            Subject.Import(Request()).Problems.Should().BeEmpty();

            File.Exists(Library("snes", "Super Mario World (Europe).sfc")).Should().BeTrue();
            VerifyEventNotPublished<GameFileDeletedEvent>();
        }

        // Clashes

        [Test]
        public void should_not_overwrite_file_that_is_not_in_the_library()
        {
            var existing = TestArchives.Bytes(100, 50);
            Directory.CreateDirectory(Library("snes"));
            File.WriteAllBytes(Library("snes", "Super Mario World (USA).sfc"), existing);
            var source = Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));

            var result = Subject.Import(Request());

            ExceptionVerification.ExpectedWarns(1);

            result.Success.Should().BeFalse();
            result.Problems.Should().ContainSingle(p => p.Contains("A file not in the library already exists"));
            File.ReadAllBytes(Library("snes", "Super Mario World (USA).sfc")).Should().Equal(existing);
            File.Exists(source).Should().BeTrue();
            _inserted.Should().BeEmpty();
        }

        [Test]
        public void should_not_overwrite_another_copy_in_the_library()
        {
            _release.VariantMonitoring = VariantMonitoring.AllVariants;

            // An old copy, filed under another region, whose file has the name the new copy would take.
            GivenExistingFile("Super Mario World (USA).sfc", Region.Europe);
            var source = Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));

            var result = Subject.Import(Request());

            ExceptionVerification.ExpectedWarns(1);

            result.Problems.Should().ContainSingle(p => p.Contains("is already in the library as another copy"));
            File.Exists(source).Should().BeTrue();
        }

        // Multiple sets

        [Test]
        public void should_refuse_several_sets_none_named_like_the_game_automatically()
        {
            Download("Alpha Quest (USA).sfc", TestArchives.Bytes(100, 1));
            Download("Beta Quest (USA).sfc", TestArchives.Bytes(100, 2));

            var result = Subject.Import(Request());

            result.Success.Should().BeFalse();
            result.Problems.Should().ContainSingle(p => p.Contains("Found 2 games, none named like Super Mario World"));
            Directory.Exists(Library("snes")).Should().BeFalse();
        }

        [Test]
        public void should_import_only_sets_named_like_the_game_automatically()
        {
            Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));
            var other = Download("Beta Quest (USA).sfc", TestArchives.Bytes(100, 2));

            var result = Subject.Import(Request());

            result.Problems.Should().BeEmpty();
            result.Imported.Single().RelativePath.Should().Be("Super Mario World (USA).sfc");
            File.Exists(other).Should().BeTrue();
        }

        [Test]
        public void should_match_alternative_titles()
        {
            _game.AlternativeTitles.Add(new GameAlternativeTitle { Title = "Alpha Quest" });
            Download("Alpha Quest (USA).sfc", TestArchives.Bytes(100, 1));
            Download("Beta Quest (USA).sfc", TestArchives.Bytes(100, 2));

            var result = Subject.Import(Request());

            result.Imported.Single().RelativePath.Should().Be("Alpha Quest (USA).sfc");
        }

        [Test]
        public void manual_import_should_import_chosen_sets()
        {
            Download("Alpha Quest (USA).sfc", TestArchives.Bytes(100, 1));
            Download("Beta Quest (USA).sfc", TestArchives.Bytes(100, 2));
            Download("Gamma Quest (USA).sfc", TestArchives.Bytes(100, 3));

            var request = Request();
            request.IsManual = true;
            request.SetNames = new List<string> { "alpha quest (usa)", "Gamma Quest (USA)" };

            var result = Subject.Import(request);

            result.Problems.Should().BeEmpty();
            result.Imported.Select(f => f.RelativePath).Should().BeEquivalentTo("Alpha Quest (USA).sfc", "Gamma Quest (USA).sfc");
            File.Exists(Library("snes", "Beta Quest (USA).sfc")).Should().BeFalse();
        }

        [Test]
        public void manual_import_without_set_names_should_import_every_set()
        {
            Download("Alpha Quest (USA).sfc", TestArchives.Bytes(100, 1));
            Download("Beta Quest (Europe).sfc", TestArchives.Bytes(100, 2));

            var request = Request();
            request.IsManual = true;
            _release.VariantMonitoring = VariantMonitoring.AllVariants;

            Subject.Import(request).Imported.Should().HaveCount(2);
        }

        [Test]
        public void should_report_chosen_set_that_is_not_in_the_source()
        {
            Download("Alpha Quest (USA).sfc", TestArchives.Bytes(100, 1));

            var request = Request();
            request.IsManual = true;
            request.SetNames = new List<string> { "Alpha Quest (USA)", "Missing Quest" };

            var result = Subject.Import(request);

            result.Imported.Should().ContainSingle();
            result.Problems.Should().ContainSingle(p => p.StartsWith("Missing Quest: not found"));
        }

        private List<string> GivenVirusScan(System.Func<string, VirusScanReport> scan, VirusScanFailureAction failureAction = VirusScanFailureAction.Hold)
        {
            var scanned = new List<string>();

            Mocker.GetMock<IVirusScanService>().SetupGet(s => s.Enabled).Returns(true);
            Mocker.GetMock<IVirusScanService>().SetupGet(s => s.FailureAction).Returns(failureAction);
            Mocker.GetMock<IVirusScanService>()
                  .Setup(s => s.Scan(It.IsAny<IEnumerable<string>>()))
                  .Returns<IEnumerable<string>>(paths =>
                  {
                      var list = paths.ToList();
                      scanned.AddRange(list);

                      // Extracted files are only on disk while the import runs: record that they were.
                      scanned.AddRange(list.Where(File.Exists).Select(p => "exists:" + Path.GetFileName(p)));

                      return list.Select(scan).FirstOrDefault(r => !r.IsClean) ?? new VirusScanReport();
                  });

            return scanned;
        }

        [Test]
        public void should_not_scan_when_virus_scanning_is_off()
        {
            Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));

            Subject.Import(Request()).Success.Should().BeTrue();

            Mocker.GetMock<IVirusScanService>().Verify(s => s.Scan(It.IsAny<IEnumerable<string>>()), Times.Never());
        }

        [Test]
        public void should_scan_files_extracted_from_archives_before_importing()
        {
            GivenArchiveHandling(ArchiveHandling.AlwaysExtract);
            var scanned = GivenVirusScan(p => new VirusScanReport());
            TestArchives.CreateZip(Path.Combine(_downloads, "smw.zip"), ("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1)));

            var result = Subject.Import(Request());

            result.Success.Should().BeTrue();
            scanned.Should().Contain(p => p.EndsWith("Super Mario World (USA).sfc") && !p.StartsWith(_downloads));
            scanned.Should().Contain("exists:Super Mario World (USA).sfc");
        }

        [Test]
        public void should_scan_an_archive_that_is_kept_as_it_is()
        {
            var scanned = GivenVirusScan(p => new VirusScanReport());
            TestArchives.CreateZip(Path.Combine(_downloads, "smw.zip"), ("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1)));

            Subject.Import(Request()).Success.Should().BeTrue();

            scanned.Should().Contain(Path.Combine(_downloads, "smw.zip"));
        }

        [Test]
        public void should_import_nothing_when_a_file_is_infected()
        {
            Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));
            Download("Super Mario World (Europe).sfc", TestArchives.Bytes(100, 2));
            GivenVirusScan(p => p.Contains("Europe")
                ? new VirusScanReport { Infected = { new VirusScanFinding { Path = p, Detail = "Win.Test.EICAR_HDB-1" } } }
                : new VirusScanReport());

            var result = Subject.Import(Request());

            result.Imported.Should().BeEmpty();
            result.Infected.Should().ContainSingle(f => f.Detail == "Win.Test.EICAR_HDB-1");
            result.Problems.Should().ContainSingle(p => p == "Super Mario World (Europe).sfc: virus found (Win.Test.EICAR_HDB-1)");
            File.Exists(Library("snes", "Super Mario World (USA).sfc")).Should().BeFalse();
            _inserted.Should().BeEmpty();
        }

        [Test]
        public void should_hold_the_import_when_a_file_could_not_be_scanned()
        {
            Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));
            GivenVirusScan(p => new VirusScanReport { Failed = { new VirusScanFinding { Path = p, Detail = "INSTREAM size limit exceeded." } } });

            var result = Subject.Import(Request());

            result.Imported.Should().BeEmpty();
            result.Infected.Should().BeEmpty();
            result.Problems.Should().ContainSingle(p => p.Contains("couldn't be scanned for viruses (INSTREAM size limit exceeded.)"));
        }

        [Test]
        public void should_import_files_that_could_not_be_scanned_when_set_to_import_anyway()
        {
            Download("Super Mario World (USA).sfc", TestArchives.Bytes(100, 1));
            GivenVirusScan(p => new VirusScanReport { Failed = { new VirusScanFinding { Path = p, Detail = "clamd unreachable" } } }, VirusScanFailureAction.ImportAnyway);

            Subject.Import(Request()).Success.Should().BeTrue();
        }
    }
}
