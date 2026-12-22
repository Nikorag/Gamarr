using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Exceptions;
using NzbDrone.Core.GameMetadata;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Components;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Test.GamesTests.Components;

namespace NzbDrone.Core.Test.GamesTests
{
    [TestFixture]
    public class AddGameServiceFixture : CoreTest<AddGameService>
    {
        private GameMetadataResult _metadata;
        private AddGameOptions _options;
        private List<PlatformRelease> _inserted;

        [SetUp]
        public void Setup()
        {
            Mocker.UseInMemoryComponents();
            _inserted = new List<PlatformRelease>();

            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());
            Mocker.SetConstant<IPlatformRegistry>(Mocker.Resolve<PlatformRegistry>());

            _metadata = new GameMetadataResult
            {
                Source = "igdb",
                SourceId = "1074",
                Title = "Super Mario 64",
                Slug = "super-mario-64",
                FirstReleaseDate = new DateTime(1996, 6, 23),
                Platforms = new List<GameMetadataPlatform>
                {
                    new()
                    {
                        PlatformId = "n64",
                        FirstReleaseDate = new DateTime(1996, 6, 23),
                        RegionalReleases = new List<RegionalRelease> { new() { Region = Region.Japan, ReleaseDate = new DateTime(1996, 6, 23) } }
                    }
                },
                ExternalIds = new List<GameExternalId> { new() { Source = "screenscraper", ExternalId = "3" } }
            };

            _options = new AddGameOptions
            {
                Source = "igdb",
                SourceId = "1074",
                Platforms = new List<AddPlatformReleaseOptions> { new() { PlatformId = "n64" } },
                QualityProfileId = 1,
                RootFolderPath = "/roms",
                PreferredRegions = new List<Region> { Region.Usa }
            };

            Mocker.GetMock<IGameLookupService>().Setup(s => s.GetGame("igdb", "1074", false)).Returns(_metadata);

            Mocker.GetMock<IGameService>().Setup(s => s.InsertGame(It.IsAny<Game>())).Returns<Game>(g =>
            {
                g.Id = 10;
                return g;
            });

            Mocker.GetMock<IPlatformReleaseService>().Setup(s => s.Insert(It.IsAny<PlatformRelease>())).Returns<PlatformRelease>(r =>
            {
                r.Id = _inserted.Count + 1;
                _inserted.Add(r);
                return r;
            });
        }

        [Test]
        public void should_create_game_and_platform_release()
        {
            var result = Subject.AddGame(_options);

            result.GameCreated.Should().BeTrue();
            result.Game.Title.Should().Be("Super Mario 64");
            result.Game.TitleSlug.Should().Be("super-mario-64");
            result.Game.CleanTitle.Should().Be("supermario64");
            result.Game.Year.Should().Be(1996);

            var release = _inserted.Single();
            release.GameId.Should().Be(10);
            release.PlatformId.Should().Be("n64");
            release.Status.Should().Be(GameStatus.Missing);
            release.ReleaseDate.Should().Be(new DateTime(1996, 6, 23));
            release.RegionalReleases.Single().Region.Should().Be(Region.Japan);
            release.PreferredRegions.Should().Equal(Region.Usa);
            release.RootFolderPath.Should().Be("/roms");

            Mocker.GetMock<IGameExternalIdRepository>()
                  .Verify(r => r.InsertMany(It.Is<IList<GameExternalId>>(ids => ids.Count == 2 && ids.All(i => i.GameId == 10))), Times.Once());
        }

        [Test]
        public void should_add_platform_to_existing_game()
        {
            var existing = new Game { Id = 5, Title = "Super Mario 64", TitleSlug = "super-mario-64" };
            Mocker.GetMock<IGameService>().Setup(s => s.FindByMetadataId("igdb", "1074")).Returns(existing);
            _options.Platforms = new List<AddPlatformReleaseOptions> { new() { PlatformId = "nds" } };

            var result = Subject.AddGame(_options);

            result.GameCreated.Should().BeFalse();
            _inserted.Single().GameId.Should().Be(5);
            _inserted.Single().ReleaseDate.Should().BeNull();
            Mocker.GetMock<IGameService>().Verify(s => s.InsertGame(It.IsAny<Game>()), Times.Never());
        }

        [Test]
        public void should_match_existing_game_through_shared_external_id()
        {
            var existing = new Game { Id = 7, Title = "Super Mario 64" };
            Mocker.GetMock<IGameService>().Setup(s => s.FindByExternalId("screenscraper", "3")).Returns(existing);
            _options.Platforms = new List<AddPlatformReleaseOptions> { new() { PlatformId = "wii" } };

            Subject.AddGame(_options).Game.Id.Should().Be(7);
        }

        [Test]
        public void should_reject_duplicate_platform_release()
        {
            Mocker.GetMock<IGameService>().Setup(s => s.FindByMetadataId("igdb", "1074")).Returns(new Game { Id = 5, Title = "Super Mario 64" });
            Mocker.GetMock<IPlatformReleaseService>().Setup(s => s.Find(5, "n64", null)).Returns(new PlatformRelease { Id = 1 });

            var ex = Assert.Throws<NzbDroneClientException>(() => Subject.AddGame(_options));

            ex.StatusCode.Should().Be(HttpStatusCode.Conflict);
            ex.Message.Should().Contain("Nintendo 64");
            _inserted.Should().BeEmpty();
        }

        [Test]
        public void should_allow_second_edition_on_same_platform()
        {
            Mocker.GetMock<IGameService>().Setup(s => s.FindByMetadataId("igdb", "1074")).Returns(new Game { Id = 5, Title = "Super Mario 64" });
            Mocker.GetMock<IPlatformReleaseService>().Setup(s => s.Find(5, "n64", null)).Returns(new PlatformRelease { Id = 1 });
            _options.Platforms = new List<AddPlatformReleaseOptions> { new() { PlatformId = "n64", Edition = " Shindou Edition " } };

            Subject.AddGame(_options);

            _inserted.Single().Edition.Should().Be("Shindou Edition");
        }

        [Test]
        public void should_reject_unknown_platform()
        {
            _options.Platforms = new List<AddPlatformReleaseOptions> { new() { PlatformId = "virtualboy-xl" } };

            Assert.Throws<NzbDroneClientException>(() => Subject.AddGame(_options)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Test]
        public void should_reject_missing_platforms()
        {
            _options.Platforms.Clear();

            Assert.Throws<NzbDroneClientException>(() => Subject.AddGame(_options));
        }

        [Test]
        public void should_report_missing_source_game()
        {
            Mocker.GetMock<IGameLookupService>().Setup(s => s.GetGame("igdb", "1074", false)).Returns((GameMetadataResult)null);

            Assert.Throws<NzbDroneClientException>(() => Subject.AddGame(_options)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        [Test]
        public void should_make_slug_unique()
        {
            Mocker.GetMock<IGameService>().Setup(s => s.TitleSlugInUse("super-mario-64", 0)).Returns(true);

            Subject.AddGame(_options).Game.TitleSlug.Should().Be("super-mario-64-1996");
        }

        [Test]
        public void should_slug_title_when_source_has_no_slug()
        {
            _metadata.Slug = null;
            _metadata.Title = "Pokémon Red & Blue";

            Subject.AddGame(_options).Game.TitleSlug.Should().Be("pokemon-red-blue");
        }

        [Test]
        public void should_publish_events()
        {
            _options.SearchOnAdd = true;

            Subject.AddGame(_options);

            Mocker.GetMock<NzbDrone.Core.Messaging.Events.IEventAggregator>().Verify(e => e.PublishEvent(It.IsAny<GameAddedEvent>()), Times.Once());
            Mocker.GetMock<NzbDrone.Core.Messaging.Events.IEventAggregator>().Verify(e => e.PublishEvent(It.Is<PlatformReleaseAddedEvent>(a => a.SearchForRelease)), Times.Once());
        }
    }

    [TestFixture]
    public class RefreshGameServiceFixture : CoreTest<RefreshGameService>
    {
        [Test]
        public void should_refresh_never_synced_game()
        {
            RefreshGameService.ShouldRefresh(new Game { LastInfoSync = null }).Should().BeTrue();
        }

        [Test]
        public void should_skip_old_game_synced_recently()
        {
            RefreshGameService.ShouldRefresh(new Game { LastInfoSync = DateTime.UtcNow.AddDays(-1), FirstReleaseDate = new DateTime(1996, 6, 23) }).Should().BeFalse();
        }

        [Test]
        public void should_refresh_new_game_daily()
        {
            RefreshGameService.ShouldRefresh(new Game { LastInfoSync = DateTime.UtcNow.AddDays(-1), FirstReleaseDate = DateTime.UtcNow.AddMonths(-2) }).Should().BeTrue();
        }

        [Test]
        public void should_refresh_stale_game()
        {
            RefreshGameService.ShouldRefresh(new Game { LastInfoSync = DateTime.UtcNow.AddDays(-8), FirstReleaseDate = new DateTime(1996, 6, 23) }).Should().BeTrue();
        }

        [Test]
        public void should_update_release_dates_on_refresh()
        {
            var game = new Game { Id = 1, Title = "Old", MetadataSource = "igdb", MetadataId = "1" };
            var release = new PlatformRelease { Id = 2, GameId = 1, PlatformId = "n64" };

            Mocker.GetMock<IGameService>().Setup(s => s.GetGames(It.IsAny<IEnumerable<int>>())).Returns(new List<Game> { game });
            Mocker.GetMock<IPlatformReleaseService>().Setup(s => s.GetByGameId(1)).Returns(new List<PlatformRelease> { release });
            Mocker.GetMock<IGameLookupService>().Setup(s => s.GetGame("igdb", "1", true)).Returns(new GameMetadataResult
            {
                Title = "New",
                Platforms = new List<GameMetadataPlatform> { new() { PlatformId = "n64", FirstReleaseDate = new DateTime(1996, 6, 23) } }
            });

            Subject.Execute(new Games.Commands.RefreshGameCommand(new List<int> { 1 }));

            game.Title.Should().Be("New");
            release.ReleaseDate.Should().Be(new DateTime(1996, 6, 23));

            // Only metadata is written, so the refresh can't undo changes the user made meanwhile.
            Mocker.GetMock<IGameService>().Verify(s => s.UpdateGameMetadata(game), Times.Once());
            Mocker.GetMock<IGameService>().Verify(s => s.UpdateGame(It.IsAny<Game>()), Times.Never());
            Mocker.GetMock<IPlatformReleaseService>().Verify(s => s.UpdateReleaseDates(It.Is<List<PlatformRelease>>(l => l.Single() == release)), Times.Once());
            Mocker.GetMock<IPlatformReleaseService>().Verify(s => s.Update(It.IsAny<List<PlatformRelease>>()), Times.Never());
        }

        [Test]
        public void should_add_dlc_on_the_release_platform_and_keep_existing_dlc_on_refresh()
        {
            var components = Mocker.UseInMemoryComponents();
            var game = new Game { Id = 1, Title = "The Witcher 3", MetadataSource = "igdb", MetadataId = "1" };
            var release = new PlatformRelease { Id = 2, GameId = 1, PlatformId = "win" };

            components.Add(new GameComponent { Id = 50, GameId = 1, PlatformReleaseId = 2, Type = GameComponentType.Dlc, Key = "igdb:9", Title = "Old Name", Monitored = true });

            Mocker.GetMock<IGameService>().Setup(s => s.GetGames(It.IsAny<IEnumerable<int>>())).Returns(new List<Game> { game });
            Mocker.GetMock<IPlatformReleaseService>().Setup(s => s.GetByGameId(1)).Returns(new List<PlatformRelease> { release });
            Mocker.GetMock<IGameLookupService>().Setup(s => s.GetGame("igdb", "1", true)).Returns(new GameMetadataResult
            {
                Source = "igdb",
                Title = "The Witcher 3",
                Dlcs = new List<GameMetadataDlc>
                {
                    new() { SourceId = "9", Title = "Hearts of Stone", PlatformIds = new List<string> { "win" } },
                    new() { SourceId = "10", Title = "Blood and Wine", PlatformIds = new List<string> { "win", "ps4" } },
                    new() { SourceId = "11", Title = "Switch Only Pack", PlatformIds = new List<string> { "switch" } }
                }
            });

            Subject.Execute(new Games.Commands.RefreshGameCommand(new List<int> { 1 }));

            components.Where(c => c.Type == GameComponentType.Dlc).Select(c => c.Title).Should().BeEquivalentTo("Hearts of Stone", "Blood and Wine");
            components.Single(c => c.Key == "igdb:9").Monitored.Should().BeTrue("renaming keeps the user's choice");
            components.Single(c => c.Key == "igdb:10").Monitored.Should().BeFalse("new DLC starts unmonitored");
        }
    }
}
