using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Http;
using NzbDrone.Core.GameMetadata;
using NzbDrone.Core.GameMetadata.Rawg;
using NzbDrone.Core.Games;
using NzbDrone.Core.MediaCover;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GameMetadataTests
{
    [TestFixture]
    public class RawgFixture : CoreTest<Rawg>
    {
        private List<HttpRequest> _requests;
        private bool _failAdditions;

        [SetUp]
        public void Setup()
        {
            _requests = new List<HttpRequest>();
            _failAdditions = false;

            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());
            Mocker.SetConstant<IPlatformRegistry>(Mocker.Resolve<PlatformRegistry>());

            Mocker.GetMock<IHttpClient>()
                  .Setup(c => c.Execute(It.IsAny<HttpRequest>()))
                  .Returns<HttpRequest>(r =>
                  {
                      _requests.Add(r);

                      if (r.Url.Path.EndsWith("/additions") && _failAdditions)
                      {
                          return new HttpResponse(r, new HttpHeader(), "{}", System.Net.HttpStatusCode.NotFound);
                      }

                      var file = r.Url.Path switch
                      {
                          "/api/games/880001" => "rawg_game_880001.json",
                          "/api/games/880001/additions" => "rawg_additions_880001.json",
                          _ => "rawg_search_lumen.json"
                      };

                      return new HttpResponse(r, new HttpHeader(), ReadAllText("Files/GameMetadata/" + file));
                  });

            Subject.Definition = new GameMetadataSourceDefinition { Id = 5, Name = "RAWG", Settings = new RawgSettings { ApiKey = "key" } };
        }

        [Test]
        public void should_search_with_key_and_platform_filter()
        {
            Subject.Search(new GameSearchRequest { Term = "lumen drift", PlatformId = "nds", Limit = 5 });

            var search = _requests.Single();
            search.Url.Host.Should().Be("api.rawg.io");
            search.Url.Path.Should().Be("/api/games");
            Uri.UnescapeDataString(search.Url.Query).Should().Contain("key=key").And.Contain("search=lumen drift")
                .And.Contain("search_precise=true").And.Contain("page_size=5").And.Contain("platforms=9,13");
        }

        [Test]
        public void should_not_search_platforms_rawg_does_not_list()
        {
            Subject.Search(new GameSearchRequest { Term = "lumen drift", PlatformId = "msx" }).Should().BeEmpty();

            _requests.Should().BeEmpty();
        }

        [Test]
        public void should_map_search_results()
        {
            var results = Subject.Search(new GameSearchRequest { Term = "lumen drift" });

            results.Should().HaveCount(2);

            var game = results.First();
            game.SourceId.Should().Be("880001");
            game.Url.Should().Be("https://rawg.io/games/lumen-drift");
            game.Year.Should().Be(2019);
            game.Platforms.Select(p => p.SourcePlatformId).Should().Equal("4", "7", "171");
            game.Platforms[1].FirstReleaseDate.Should().Be(new DateTime(2020, 10, 1, 0, 0, 0, DateTimeKind.Utc));
            game.Platforms[2].FirstReleaseDate.Should().Be(game.FirstReleaseDate);
            game.Images.Select(i => i.CoverType).Should().Equal(MediaCoverTypes.Fanart, MediaCoverTypes.Screenshot);

            var tba = results.Last();
            tba.FirstReleaseDate.Should().BeNull();
            tba.Platforms.Should().BeEmpty();
            tba.Images.Should().BeEmpty();
        }

        [Test]
        public void should_map_game_details_with_steam_id_and_dlc()
        {
            var game = Subject.GetGame("880001");

            game.Title.Should().Be("Lumen Drift");
            game.GameType.Should().Be(GameType.MainGame);
            game.Overview.Should().Be("A drifting puzzle game.");
            game.Developers.Should().Equal("Example Studio");
            game.Publishers.Should().Equal("Example Publishing");
            game.Genres.Should().Equal("Adventure", "Indie");
            game.AlternativeTitles.Select(a => a.Title).Should().Equal("Lumen Drift: Deluxe");
            game.ExternalIds.Select(e => e.Source + ":" + e.ExternalId).Should().Equal("rawg:880001", "steam:9990001");

            var dlc = game.Dlcs.Single();
            dlc.SourceId.Should().Be("880010");
            dlc.Title.Should().Be("Lumen Drift: Night Shift");
            dlc.ReleaseDate.Should().Be(new DateTime(2020, 2, 3, 0, 0, 0, DateTimeKind.Utc));
            dlc.SourcePlatformIds.Should().Equal("4", "7");
        }

        [Test]
        public void should_keep_the_game_when_additions_fail()
        {
            _failAdditions = true;

            var game = Subject.GetGame("880001");

            game.Title.Should().Be("Lumen Drift");
            game.Dlcs.Should().BeEmpty();
        }

        [TestCase("4", "win")]
        [TestCase("7", "switch")]
        [TestCase("13", "nds")]
        [TestCase("27", "psx")]
        [TestCase("167", "genesis")]
        [TestCase("186", "xboxseries")]
        public void should_map_rawg_platforms_to_gamarr_platforms(string rawgPlatform, string platformId)
        {
            Mocker.Resolve<IPlatformRegistry>().FindByProviderId(ExternalIdSources.Rawg, rawgPlatform).Id.Should().Be(platformId);
        }
    }
}
