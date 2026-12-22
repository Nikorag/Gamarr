using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Exceptions;
using NzbDrone.Core.GameMetadata;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Commands;
using NzbDrone.Core.Games.Components;
using NzbDrone.Core.Games.LibraryScan;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.RootFolders;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Test.GamesTests.Components;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.GamesTests.LibraryScan
{
    [TestFixture]
    public class LibraryScanServiceFixture : CoreTest<LibraryScanService>
    {
        private string _root;
        private List<string> _files;
        private List<Game> _games;
        private List<PlatformRelease> _releases;
        private List<GameFile> _gameFiles;

        [SetUp]
        public void Setup()
        {
            Mocker.UseInMemoryComponents();
            _root = @"C:\roms".AsOsAgnostic();
            _files = new List<string>();
            _games = new List<Game>();
            _releases = new List<PlatformRelease>();
            _gameFiles = new List<GameFile>();

            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());
            Mocker.SetConstant<IPlatformRegistry>(Mocker.Resolve<PlatformRegistry>());
            Mocker.SetConstant<IGameReleaseParser>(Mocker.Resolve<GameReleaseParser>());

            Mocker.GetMock<IRootFolderService>().Setup(s => s.All()).Returns(new List<RootFolder> { new() { Id = 1, Path = _root } });
            Mocker.GetMock<IGameMetadataSourceFactory>().Setup(s => s.SearchEnabled()).Returns(new List<IGameMetadataSource> { Mock.Of<IGameMetadataSource>() });
            Mocker.GetMock<IQualityProfileService>().Setup(s => s.Exists(1)).Returns(true);

            Mocker.GetMock<IGameService>().Setup(s => s.GetAllGames()).Returns(() => _games);
            Mocker.GetMock<IPlatformReleaseService>().Setup(s => s.GetAll()).Returns(() => _releases);
            Mocker.GetMock<IGameFileRepository>().Setup(s => s.All()).Returns(() => _gameFiles);
            Mocker.GetMock<IGameFileRepository>().Setup(s => s.GetByPlatformReleaseId(It.IsAny<int>())).Returns(new List<GameFile>());

            Mocker.GetMock<IGameLookupService>().Setup(s => s.Search(It.IsAny<string>(), It.IsAny<string>())).Returns(new List<GameMetadataResult>());

            var disk = Mocker.GetMock<IDiskProvider>();
            disk.Setup(s => s.FolderExists(It.IsAny<string>())).Returns<string>(p => p.PathEquals(_root) || _files.Any(f => f.StartsWith(p + Path.DirectorySeparatorChar)));
            disk.Setup(s => s.GetDirectories(It.IsAny<string>())).Returns<string>(p => _files.Where(f => f.StartsWith(p + Path.DirectorySeparatorChar))
                                                                                             .Select(f => f.Substring(p.Length + 1).Split(Path.DirectorySeparatorChar))
                                                                                             .Where(parts => parts.Length > 1)
                                                                                             .Select(parts => Path.Combine(p, parts[0]))
                                                                                             .Distinct()
                                                                                             .ToList());
            disk.Setup(s => s.GetFiles(It.IsAny<string>(), It.IsAny<bool>())).Returns<string, bool>((p, recursive) =>
                _files.Where(f => f.StartsWith(p + Path.DirectorySeparatorChar) && (recursive || Path.GetDirectoryName(f).PathEquals(p))).ToList());
            disk.Setup(s => s.GetFileSize(It.IsAny<string>())).Returns(1000);
        }

        private void GivenFiles(params string[] relativePaths)
        {
            _files.AddRange(relativePaths.Select(p => Path.Combine(_root, p.Replace('/', Path.DirectorySeparatorChar))));
        }

        private static GameMetadataResult Result(string id, string title, params string[] platformIds)
        {
            return new GameMetadataResult
            {
                Source = "igdb",
                SourceId = id,
                Title = title,
                FirstReleaseDate = new DateTime(1996, 1, 1),
                Platforms = platformIds.Select(p => new GameMetadataPlatform { PlatformId = p }).ToList()
            };
        }

        private void GivenSearchResults(string title, string platformId, params GameMetadataResult[] results)
        {
            Mocker.GetMock<IGameLookupService>().Setup(s => s.Search(title, platformId)).Returns(results.ToList());
        }

        [Test]
        public void should_find_platform_folders_and_report_unrecognised_ones()
        {
            GivenFiles("snes/Super Mario World (USA).sfc", "Holiday Photos/beach.sfc", "media/snes/Super Mario World.png");

            var report = Subject.Scan(_root);

            report.Candidates.Should().ContainSingle(c => c.PlatformId == "snes");
            report.UnrecognisedFolders.Should().Equal("Holiday Photos");
        }

        [Test]
        public void should_group_regional_variants_of_a_loose_rom_into_one_game()
        {
            GivenFiles("snes/Super Mario World (USA).sfc", "snes/Super Mario World (Europe) (Rev 1).sfc", "snes/readme.txt");
            GivenSearchResults("Super Mario World", "snes", Result("1070", "Super Mario World", "snes"));

            var candidate = Subject.Scan(_root).Candidates.Single();

            candidate.Status.Should().Be(LibraryScanCandidateStatus.Matched);
            candidate.Match.SourceId.Should().Be("1070");
            candidate.IsGameFolder.Should().BeFalse();
            candidate.FileSets.Should().HaveCount(2);
            candidate.FileSets.Single(f => f.Regions.Contains(Region.Europe)).Revision.Should().Be("1");
        }

        [Test]
        public void should_not_match_a_title_that_only_starts_with_the_same_words()
        {
            GivenFiles("n64/Super Mario 64 (USA).z64");
            GivenSearchResults("Super Mario 64", "n64", Result("2", "Super Mario 64 DS", "nds"), Result("3", "Super Mario 64 Hack Collection", "n64"));

            var candidate = Subject.Scan(_root).Candidates.Single();

            candidate.Status.Should().Be(LibraryScanCandidateStatus.Unmatched);
            candidate.Match.Should().BeNull();
            candidate.Suggestions.Select(s => s.SourceId).Should().Equal("3", "2");
        }

        [Test]
        public void should_not_match_an_exact_title_on_another_platform()
        {
            GivenFiles("n64/Super Mario 64 (USA).z64");
            GivenSearchResults("Super Mario 64", "n64", Result("1074", "Super Mario 64", "nds"));

            Subject.Scan(_root).Candidates.Single().Status.Should().Be(LibraryScanCandidateStatus.Unmatched);
        }

        [Test]
        public void should_mark_several_exact_matches_as_ambiguous()
        {
            GivenFiles("genesis/Aladdin (USA).md");
            GivenSearchResults("Aladdin", "genesis", Result("10", "Aladdin", "genesis"), Result("11", "Aladdin", "genesis", "snes"));

            var candidate = Subject.Scan(_root).Candidates.Single();

            candidate.Status.Should().Be(LibraryScanCandidateStatus.Ambiguous);
            candidate.Match.Should().BeNull();
            candidate.Suggestions.Should().HaveCount(2);
        }

        [Test]
        public void should_treat_a_game_folder_as_one_multi_disc_set()
        {
            GivenFiles("psx/Final Fantasy VII (USA)/Final Fantasy VII (USA) (Disc 1).chd",
                       "psx/Final Fantasy VII (USA)/Final Fantasy VII (USA) (Disc 2).chd",
                       "psx/Final Fantasy VII (USA)/Final Fantasy VII (USA) (Disc 3).chd",
                       "psx/Final Fantasy VII (USA)/Final Fantasy VII (USA).m3u");
            GivenSearchResults("Final Fantasy VII", "psx", Result("427", "Final Fantasy VII", "psx"));

            var candidate = Subject.Scan(_root).Candidates.Single();

            candidate.IsGameFolder.Should().BeTrue();
            candidate.Path.Should().Be(Path.Combine(_root, "psx", "Final Fantasy VII (USA)"));
            candidate.PlatformFolder.Should().Be(Path.Combine(_root, "psx"));
            candidate.FileSets.Should().ContainSingle();

            // Relative to the platform folder, as downloaded games are, so RomM and later downloads see the platform folder.
            var set = candidate.FileSets.Single();
            set.RelativePath.Should().Be(Path.Combine("Final Fantasy VII (USA)", "Final Fantasy VII (USA).m3u"));
            set.Parts.Where(p => p.Role == GameFilePartRole.DiscImage).Select(p => p.DiscNumber).Should().Equal(1, 2, 3);
        }

        [Test]
        public void should_keep_cue_sheet_and_tracks_together_with_cue_as_entry_point()
        {
            GivenFiles("psx/Crash Bandicoot (USA).cue", "psx/Crash Bandicoot (USA) (Track 1).bin", "psx/Crash Bandicoot (USA) (Track 2).bin");

            var set = Subject.Scan(_root).Candidates.Single().FileSets.Single();

            set.RelativePath.Should().Be("Crash Bandicoot (USA).cue");
            set.Parts.Count(p => p.Role == GameFilePartRole.Track).Should().Be(2);
        }

        [Test]
        public void should_read_romm_layout()
        {
            GivenFiles("roms/snes/Super Mario World (USA).sfc", "n64/roms/Super Mario 64 (USA).z64");

            var report = Subject.Scan(_root);

            report.Candidates.Select(c => c.PlatformId).Should().BeEquivalentTo("snes", "n64");
            report.UnrecognisedFolders.Should().BeEmpty();
        }

        [Test]
        public void should_report_games_already_in_library_without_looking_them_up()
        {
            GivenFiles("snes/Super Mario World (USA).sfc");
            _games.Add(new Game { Id = 5, Title = "Super Mario World", CleanTitle = "supermarioworld", MetadataSource = "igdb", MetadataId = "1070" });
            _releases.Add(new PlatformRelease { Id = 7, GameId = 5, PlatformId = "snes", Path = Path.Combine(_root, "snes") });
            _gameFiles.Add(new GameFile { Id = 1, GameId = 5, PlatformReleaseId = 7, RelativePath = "Super Mario World (USA).sfc" });

            var candidate = Subject.Scan(_root).Candidates.Single();

            candidate.Status.Should().Be(LibraryScanCandidateStatus.AlreadyInLibrary);
            candidate.GameId.Should().Be(5);
            Mocker.GetMock<IGameLookupService>().Verify(s => s.Search(It.IsAny<string>(), It.IsAny<string>()), Times.Never());
        }

        [Test]
        public void should_offer_to_link_files_to_a_game_added_without_files()
        {
            GivenFiles("snes/Super Mario World (USA).sfc");
            _games.Add(new Game { Id = 5, Title = "Super Mario World", CleanTitle = "supermarioworld", MetadataSource = "igdb", MetadataId = "1070" });
            _releases.Add(new PlatformRelease { Id = 7, GameId = 5, PlatformId = "snes" });

            var candidate = Subject.Scan(_root).Candidates.Single();

            candidate.Status.Should().Be(LibraryScanCandidateStatus.Matched);
            candidate.Match.SourceId.Should().Be("1070");
        }

        [Test]
        public void should_not_change_anything_on_a_dry_run()
        {
            GivenFiles("snes/Super Mario World (USA).sfc");
            GivenSearchResults("Super Mario World", "snes", Result("1070", "Super Mario World", "snes"));

            Subject.Scan(_root);

            Mocker.GetMock<IAddGameService>().Verify(s => s.AddGame(It.IsAny<AddGameOptions>()), Times.Never());
            Mocker.GetMock<IGameFileRepository>().Verify(s => s.Insert(It.IsAny<GameFile>()), Times.Never());
            Mocker.GetMock<IPlatformReleaseService>().Verify(s => s.Update(It.IsAny<PlatformRelease>()), Times.Never());
        }

        [Test]
        public void should_refuse_a_folder_that_is_not_a_root_folder()
        {
            Assert.Throws<NzbDroneClientException>(() => Subject.Scan(@"C:\elsewhere".AsOsAgnostic()));
        }

        [Test]
        public void should_refuse_to_scan_without_a_metadata_source()
        {
            Mocker.GetMock<IGameMetadataSourceFactory>().Setup(s => s.SearchEnabled()).Returns(new List<IGameMetadataSource>());

            Assert.Throws<GameMetadataException>(() => Subject.Scan(_root));
        }

        [Test]
        public void should_import_matched_candidate_with_its_files()
        {
            GivenFiles("snes/Super Mario World (USA).sfc", "snes/Super Mario World (Europe).sfc");
            GivenSearchResults("Super Mario World", "snes", Result("1070", "Super Mario World", "snes"));

            var release = new PlatformRelease { Id = 3, GameId = 9, PlatformId = "snes" };
            Mocker.GetMock<IAddGameService>().Setup(s => s.AddGame(It.IsAny<AddGameOptions>()))
                  .Returns(new AddGameResult { Game = new Game { Id = 9 }, GameCreated = true, PlatformReleases = new List<PlatformRelease> { release } });

            var candidate = Subject.Scan(_root).Candidates.Single();

            Subject.Execute(new LibraryImportCommand
            {
                RootFolderPath = _root,
                QualityProfileId = 1,
                Items = new List<LibraryImportItem> { new() { CandidateId = candidate.Id } }
            });

            Mocker.GetMock<IAddGameService>().Verify(s => s.AddGame(It.Is<AddGameOptions>(o => o.SourceId == "1070" && o.Platforms.Single().PlatformId == "snes" && o.RootFolderPath == _root)), Times.Once());
            Mocker.GetMock<IGameFileRepository>().Verify(s => s.Insert(It.Is<GameFile>(f => f.PlatformReleaseId == 3 && f.GameId == 9)), Times.Exactly(2));

            // GameFiles.Quality is NOT NULL: every imported file needs one. A DAT-style name on a cartridge platform is No-Intro.
            Mocker.GetMock<IGameFileRepository>().Verify(s => s.Insert(It.Is<GameFile>(f => f.Quality != null && f.Quality.Quality == Quality.NoIntro)), Times.Exactly(2));
            Mocker.GetMock<IPlatformReleaseService>().Verify(s => s.Update(It.Is<PlatformRelease>(r => r.Status == GameStatus.Available)), Times.Once());
            Mocker.GetMock<IPlatformReleaseService>().Verify(s => s.Update(It.Is<PlatformRelease>(r => r.Path == Path.Combine(_root, "snes"))), Times.Once());
            Mocker.GetMock<IManageCommandQueue>().Verify(s => s.Push(It.Is<RefreshGameCommand>(c => c.GameIds.Single() == 9), It.IsAny<CommandPriority>(), It.IsAny<CommandTrigger>()), Times.Once());

            Subject.GetReport(_root).Find(candidate.Id).Status.Should().Be(LibraryScanCandidateStatus.Imported);
        }

        [Test]
        public void should_import_a_game_folders_updates_and_dlc_as_components()
        {
            GivenFiles("switch/Mario Kart 8 Deluxe/Mario Kart 8 Deluxe [0100152000022000][v0].nsp",
                       "switch/Mario Kart 8 Deluxe/update/Mario Kart 8 Deluxe [0100152000022800][v196608].nsp",
                       "switch/Mario Kart 8 Deluxe/dlc/Booster Course Pass/Booster Course Pass [0100152000023001].nsp");
            GivenSearchResults("Mario Kart 8 Deluxe", "switch", Result("26758", "Mario Kart 8 Deluxe", "switch"));

            var release = new PlatformRelease { Id = 5, GameId = 12, PlatformId = "switch" };
            Mocker.GetMock<IAddGameService>().Setup(s => s.AddGame(It.IsAny<AddGameOptions>()))
                  .Returns(new AddGameResult { Game = new Game { Id = 12 }, GameCreated = true, PlatformReleases = new List<PlatformRelease> { release } });
            Mocker.GetMock<IGameService>().Setup(s => s.GetGame(12)).Returns(new Game { Id = 12, Title = "Mario Kart 8 Deluxe", CleanTitle = "mariokart8deluxe" });

            var candidate = Subject.Scan(_root).Candidates.Single();

            candidate.FileSets.Select(f => f.ComponentType).Should().BeEquivalentTo(new GameComponentType?[] { null, GameComponentType.Update, GameComponentType.Dlc });

            Subject.Execute(new LibraryImportCommand
            {
                RootFolderPath = _root,
                QualityProfileId = 1,
                Items = new List<LibraryImportItem> { new() { CandidateId = candidate.Id } }
            });

            var components = Mocker.Resolve<IGameComponentService>().GetByPlatformReleaseId(5);

            components.Select(c => (c.Type, c.Key)).Should().BeEquivalentTo(new[]
            {
                (GameComponentType.Base, "base"),
                (GameComponentType.Update, "196608"),
                (GameComponentType.Dlc, "local:boostercoursepass")
            });

            foreach (var component in components)
            {
                Mocker.GetMock<IGameFileRepository>().Verify(s => s.Insert(It.Is<GameFile>(f => f.ComponentId == component.Id)), Times.Once());
            }
        }

        [Test]
        public void should_record_the_platform_folder_for_a_game_in_its_own_folder()
        {
            GivenFiles("psx/Final Fantasy VII (USA)/Final Fantasy VII (USA) (Disc 1).chd",
                       "psx/Final Fantasy VII (USA)/Final Fantasy VII (USA) (Disc 2).chd");
            GivenSearchResults("Final Fantasy VII", "psx", Result("427", "Final Fantasy VII", "psx"));

            var release = new PlatformRelease { Id = 4, GameId = 11, PlatformId = "psx" };
            Mocker.GetMock<IAddGameService>().Setup(s => s.AddGame(It.IsAny<AddGameOptions>()))
                  .Returns(new AddGameResult { Game = new Game { Id = 11 }, GameCreated = true, PlatformReleases = new List<PlatformRelease> { release } });

            var candidate = Subject.Scan(_root).Candidates.Single();

            Subject.Execute(new LibraryImportCommand
            {
                RootFolderPath = _root,
                QualityProfileId = 1,
                Items = new List<LibraryImportItem> { new() { CandidateId = candidate.Id } }
            });

            Mocker.GetMock<IPlatformReleaseService>().Verify(s => s.Update(It.Is<PlatformRelease>(r => r.Path == Path.Combine(_root, "psx"))), Times.Once());
            var gameFolder = Path.Combine(_root, "psx", "Final Fantasy VII (USA)");
            Mocker.GetMock<IGameFileRepository>()
                  .Verify(s => s.Insert(It.Is<GameFile>(f => f.RelativePath.StartsWith("Final Fantasy VII (USA)" + Path.DirectorySeparatorChar) && f.OriginalFilePath.StartsWith(gameFolder))), Times.Once());
        }

        [Test]
        public void should_import_an_unmatched_candidate_as_the_chosen_suggestion()
        {
            GivenFiles("n64/Super Mario 64 (USA).z64");
            GivenSearchResults("Super Mario 64", "n64", Result("3", "Super Mario 64 Hack Collection", "n64"));

            Mocker.GetMock<IAddGameService>().Setup(s => s.AddGame(It.IsAny<AddGameOptions>()))
                  .Returns(new AddGameResult { Game = new Game { Id = 9 }, PlatformReleases = new List<PlatformRelease> { new() { Id = 3, GameId = 9, PlatformId = "n64" } } });

            var candidate = Subject.Scan(_root).Candidates.Single();

            Subject.Execute(new LibraryImportCommand
            {
                RootFolderPath = _root,
                QualityProfileId = 1,
                Items = new List<LibraryImportItem> { new() { CandidateId = candidate.Id, Source = "igdb", SourceId = "1074" } }
            });

            Mocker.GetMock<IAddGameService>().Verify(s => s.AddGame(It.Is<AddGameOptions>(o => o.SourceId == "1074")), Times.Once());
        }

        [Test]
        public void should_fail_an_unmatched_candidate_imported_without_a_choice()
        {
            GivenFiles("n64/Super Mario 64 (USA).z64");

            var candidate = Subject.Scan(_root).Candidates.Single();

            Subject.Execute(new LibraryImportCommand
            {
                RootFolderPath = _root,
                QualityProfileId = 1,
                Items = new List<LibraryImportItem> { new() { CandidateId = candidate.Id } }
            });

            Subject.GetReport(_root).Find(candidate.Id).Status.Should().Be(LibraryScanCandidateStatus.ImportFailed);
            Mocker.GetMock<IAddGameService>().Verify(s => s.AddGame(It.IsAny<AddGameOptions>()), Times.Never());
        }

        [Test]
        public void should_require_a_scan_before_importing()
        {
            Assert.Throws<NzbDroneClientException>(() => Subject.Execute(new LibraryImportCommand { RootFolderPath = _root, QualityProfileId = 1 }));
        }
    }
}
