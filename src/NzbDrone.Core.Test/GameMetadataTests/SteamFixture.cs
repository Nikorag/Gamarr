using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Http;
using NzbDrone.Core.GameMetadata;
using NzbDrone.Core.GameMetadata.Steam;
using NzbDrone.Core.Games;
using NzbDrone.Core.MediaCover;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GameMetadataTests
{
    [TestFixture]
    public class SteamFixture : CoreTest<Steam>
    {
        private List<HttpRequest> _requests;

        [SetUp]
        public void Setup()
        {
            _requests = new List<HttpRequest>();

            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());
            Mocker.SetConstant<IPlatformRegistry>(Mocker.Resolve<PlatformRegistry>());

            Mocker.GetMock<IHttpClient>()
                  .Setup(c => c.Execute(It.IsAny<HttpRequest>()))
                  .Returns<HttpRequest>(r =>
                  {
                      _requests.Add(r);

                      var file = r.Url.Path.EndsWith("/appdetails") ? "steam_appdetails_9990001.json" : "steam_search_lumen.json";

                      return new HttpResponse(r, new HttpHeader(), ReadAllText("Files/GameMetadata/" + file));
                  });

            Subject.Definition = new GameMetadataSourceDefinition { Id = 4, Name = "Steam", Settings = new SteamSettings { CountryCode = "gb" } };
        }

        [Test]
        public void should_search_the_store_in_english_for_the_country()
        {
            Subject.Search(new GameSearchRequest { Term = "lumen drift" });

            var search = _requests.Single();
            search.Url.Host.Should().Be("store.steampowered.com");
            search.Url.Path.Should().Be("/api/storesearch/");
            Uri.UnescapeDataString(search.Url.Query).Should().Contain("term=lumen drift").And.Contain("l=english").And.Contain("cc=gb");
        }

        [Test]
        public void should_map_search_results_with_pc_platforms()
        {
            var results = Subject.Search(new GameSearchRequest { Term = "lumen drift" });

            results.Should().HaveCount(3);

            var game = results.First();
            game.SourceId.Should().Be("9990001");
            game.Title.Should().Be("Lumen Drift");
            game.Url.Should().Be("https://store.steampowered.com/app/9990001");
            game.Platforms.Select(p => p.SourcePlatformId).Should().Equal("windows", "linux");
            game.Images.Single().CoverType.Should().Be(MediaCoverTypes.Poster);
            game.ExternalIds.Single().Source.Should().Be(ExternalIdSources.Steam);
        }

        [Test]
        public void should_only_return_games_on_the_requested_pc_platform()
        {
            var results = Subject.Search(new GameSearchRequest { Term = "lumen drift", PlatformId = "mac" });

            results.Select(r => r.SourceId).Should().Equal("9990002", "9990003");
        }

        [Test]
        public void should_not_search_steam_for_console_platforms()
        {
            Subject.Search(new GameSearchRequest { Term = "lumen drift", PlatformId = "snes" }).Should().BeEmpty();

            _requests.Should().BeEmpty();
        }

        [Test]
        public void should_map_app_details()
        {
            var game = Subject.GetGame("9990001");

            _requests.Single().Url.Query.Should().Contain("appids=9990001");

            game.Title.Should().Be("Lumen Drift");
            game.GameType.Should().Be(GameType.MainGame);
            game.Overview.Should().Be("A \"drifting\" puzzle game about light.");
            game.FirstReleaseDate.Should().Be(new DateTime(2019, 4, 18, 0, 0, 0, DateTimeKind.Utc));
            game.Developers.Should().Equal("Example Studio");
            game.Publishers.Should().Equal("Example Publishing", "Example Studio");
            game.Genres.Should().Equal("Adventure", "Indie");
            game.GameModes.Should().Equal("Single-player", "Co-op");
            game.Platforms.Select(p => p.SourcePlatformId).Should().Equal("windows", "linux");
            game.Platforms.Should().OnlyContain(p => p.FirstReleaseDate == game.FirstReleaseDate);
            game.Images.Select(i => i.CoverType).Should().Equal(MediaCoverTypes.Poster, MediaCoverTypes.Banner, MediaCoverTypes.Fanart, MediaCoverTypes.Screenshot, MediaCoverTypes.Screenshot);
        }

        [Test]
        public void should_return_null_for_an_unknown_app()
        {
            Subject.GetGame("9990009").Should().BeNull();
        }

        [TestCase("18 Apr, 2019", 2019, 4, 18)]
        [TestCase("Apr 18, 2019", 2019, 4, 18)]
        [TestCase("Apr 2019", 2019, 4, 1)]
        public void should_parse_store_release_dates(string value, int year, int month, int day)
        {
            Steam.ParseReleaseDate(value).Should().Be(new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Utc));
        }

        [TestCase("Coming soon")]
        [TestCase("Q3 2026")]
        [TestCase("")]
        public void should_not_parse_vague_release_dates(string value)
        {
            Steam.ParseReleaseDate(value).Should().BeNull();
        }

        [TestCase("windows", "win")]
        [TestCase("mac", "mac")]
        [TestCase("linux", "linux")]
        public void should_map_steam_platforms_to_gamarr_platforms(string steamPlatform, string platformId)
        {
            Mocker.Resolve<IPlatformRegistry>().FindByProviderId(ExternalIdSources.Steam, steamPlatform).Id.Should().Be(platformId);
        }
    }
}
