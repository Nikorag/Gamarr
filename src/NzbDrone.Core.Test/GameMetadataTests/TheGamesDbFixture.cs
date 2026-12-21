using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Cache;
using NzbDrone.Common.Http;
using NzbDrone.Core.GameMetadata;
using NzbDrone.Core.GameMetadata.TheGamesDb;
using NzbDrone.Core.MediaCover;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GameMetadataTests
{
    [TestFixture]
    public class TheGamesDbFixture : CoreTest<TheGamesDb>
    {
        private List<HttpRequest> _requests;

        [SetUp]
        public void Setup()
        {
            _requests = new List<HttpRequest>();

            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());
            Mocker.SetConstant<IPlatformRegistry>(Mocker.Resolve<PlatformRegistry>());
            Mocker.SetConstant<ICacheManager>(new CacheManager());

            Mocker.GetMock<IHttpClient>()
                  .Setup(c => c.Execute(It.IsAny<HttpRequest>()))
                  .Returns<HttpRequest>(r =>
                  {
                      _requests.Add(r);

                      var file = r.Url.Path switch
                      {
                          "/v1/Genres" => "thegamesdb_genres.json",
                          "/v1/Developers" => "thegamesdb_developers.json",
                          "/v1/Publishers" => "thegamesdb_publishers.json",
                          _ => "thegamesdb_search_sonic.json"
                      };

                      return new HttpResponse(r, new HttpHeader(), ReadAllText("Files/GameMetadata/" + file));
                  });

            Subject.Definition = new GameMetadataSourceDefinition { Id = 2, Name = "TheGamesDB", Settings = new TheGamesDbSettings { ApiKey = "key" } };
        }

        [Test]
        public void should_search_with_api_key_and_platform_filter()
        {
            Subject.Search(new GameSearchRequest { Term = "sonic", PlatformId = "genesis" });

            var search = _requests.First();
            search.Url.Path.Should().Be("/v1.1/Games/ByGameName");
            search.Url.Query.Should().Contain("apikey=key").And.Contain("name=sonic").And.Contain("include=boxart");
            System.Uri.UnescapeDataString(search.Url.Query).Should().Contain("filter[platform]=18,36");
        }

        [Test]
        public void should_map_games_per_platform()
        {
            var results = Subject.Search(new GameSearchRequest { Term = "sonic" });

            results.Should().HaveCount(2);

            var genesis = results.First();
            genesis.SourceId.Should().Be("1234");
            genesis.Year.Should().Be(1991);
            genesis.Platforms.Single().SourcePlatformId.Should().Be("18");
            genesis.Developers.Should().Equal("Sonic Team");
            genesis.Publishers.Should().Equal("Sega");
            genesis.Genres.Should().Equal("Platform");
            genesis.AlternativeTitles.Select(a => a.Title).Should().Equal("Sonic 1");
            genesis.Images.Single().CoverType.Should().Be(MediaCoverTypes.Poster);
            genesis.Images.Single().RemoteUrl.Should().Be("https://cdn.thegamesdb.net/images/large/boxart/front/1234-1.jpg");

            results.Last().Images.Should().BeEmpty();
        }

        [Test]
        public void should_cache_lookup_tables()
        {
            Subject.Search(new GameSearchRequest { Term = "sonic" });
            Subject.Search(new GameSearchRequest { Term = "sonic 2" });

            _requests.Count(r => r.Url.Path == "/v1/Publishers").Should().Be(1);
        }
    }
}
