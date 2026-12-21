using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Cache;
using NzbDrone.Common.Http;
using NzbDrone.Core.GameMetadata;
using NzbDrone.Core.GameMetadata.Igdb;
using NzbDrone.Core.Games;
using NzbDrone.Core.MediaCover;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.GameMetadataTests
{
    [TestFixture]
    public class IgdbFixture : CoreTest<Igdb>
    {
        private List<HttpRequest> _requests;
        private int _tokenCalls;
        private Func<HttpRequest, HttpResponse> _gamesResponse;

        [SetUp]
        public void Setup()
        {
            _requests = new List<HttpRequest>();
            _tokenCalls = 0;
            _gamesResponse = r => new HttpResponse(r, new HttpHeader(), ReadAllText("Files/GameMetadata/igdb_search_super_mario_64.json"));

            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());
            Mocker.SetConstant<IPlatformRegistry>(Mocker.Resolve<PlatformRegistry>());
            Mocker.SetConstant<ICacheManager>(new CacheManager());

            Mocker.GetMock<IHttpClient>()
                  .Setup(c => c.Execute(It.IsAny<HttpRequest>()))
                  .Returns<HttpRequest>(r =>
                  {
                      _requests.Add(r);

                      if (r.Url.Host == "id.twitch.tv")
                      {
                          _tokenCalls++;
                          return new HttpResponse(r, new HttpHeader(), $"{{\"access_token\":\"token{_tokenCalls}\",\"expires_in\":5000000,\"token_type\":\"bearer\"}}");
                      }

                      return _gamesResponse(r);
                  });

            Subject.Definition = new GameMetadataSourceDefinition
            {
                Id = 1,
                Name = "IGDB",
                Settings = new IgdbSettings { ClientId = "client", ClientSecret = "secret" }
            };
        }

        private HttpRequest LastGamesRequest => _requests.Last(r => r.Url.Host == "api.igdb.com");

        [Test]
        public void should_authenticate_with_twitch_client_credentials()
        {
            Subject.Search(new GameSearchRequest { Term = "super mario 64" });

            var tokenRequest = _requests.First();
            tokenRequest.Method.Should().Be(System.Net.Http.HttpMethod.Post);
            tokenRequest.Url.Query.Should().Contain("client_id=client").And.Contain("client_secret=secret").And.Contain("grant_type=client_credentials");

            LastGamesRequest.Method.Should().Be(System.Net.Http.HttpMethod.Post);
            LastGamesRequest.Url.FullUri.Should().Be("https://api.igdb.com/v4/games");
            LastGamesRequest.Headers.GetSingleValue("Client-ID").Should().Be("client");
            LastGamesRequest.Headers.GetSingleValue("Authorization").Should().Be("Bearer token1");
        }

        [Test]
        public void should_reuse_token_until_it_expires()
        {
            Subject.Search(new GameSearchRequest { Term = "a" });
            Subject.Search(new GameSearchRequest { Term = "b" });

            _tokenCalls.Should().Be(1);
        }

        [Test]
        public void should_refresh_token_once_when_rejected()
        {
            var calls = 0;
            _gamesResponse = r =>
            {
                calls++;

                if (calls == 1)
                {
                    throw new HttpException(new HttpResponse(r, new HttpHeader(), "Unauthorized", HttpStatusCode.Unauthorized));
                }

                return new HttpResponse(r, new HttpHeader(), "[]");
            };

            Subject.Search(new GameSearchRequest { Term = "a" });

            _tokenCalls.Should().Be(2);
            LastGamesRequest.Headers.GetSingleValue("Authorization").Should().Be("Bearer token2");
        }

        [Test]
        public void should_build_search_query_with_platform_filter()
        {
            Subject.Search(new GameSearchRequest { Term = "mario \"kart\"", PlatformId = "neogeo", Limit = 10 });

            var body = Encoding.UTF8.GetString(LastGamesRequest.ContentData);
            body.Should().StartWith("search \"mario \\\"kart\\\"\";");
            body.Should().Contain("where platforms = (80,79);");
            body.Should().EndWith("limit 10;");
        }

        [Test]
        public void should_map_game()
        {
            var result = Subject.Search(new GameSearchRequest { Term = "super mario 64" }).First();

            result.SourceId.Should().Be("1074");
            result.Title.Should().Be("Super Mario 64");
            result.Year.Should().Be(1996);
            result.GameType.Should().Be(GameType.MainGame);
            result.Developers.Should().Equal("Nintendo EAD");
            result.Publishers.Should().Equal("Nintendo");
            result.Genres.Should().Equal("Platform", "Adventure");
            result.Franchises.Should().Equal("Super Mario", "Mario");
            result.AlternativeTitles.Select(a => a.Title).Should().Equal("スーパーマリオ64", "SM64");
            result.AlternativeTitles.First().Region.Should().Be(Region.Japan);
            result.Images.Single(i => i.CoverType == MediaCoverTypes.Poster).RemoteUrl.Should().Be("https://images.igdb.com/igdb/image/upload/t_cover_big_2x/co721v.jpg");
            result.Images.Single(i => i.CoverType == MediaCoverTypes.Fanart).RemoteUrl.Should().Contain("ar1xyz");
            result.Images.Count(i => i.CoverType == MediaCoverTypes.Screenshot).Should().Be(2);
            result.ExternalIds.Single().ExternalId.Should().Be("1074");
        }

        [Test]
        public void should_map_platforms_with_regional_release_dates()
        {
            var result = Subject.Search(new GameSearchRequest { Term = "super mario 64" }).First();

            var n64 = result.Platforms.Single(p => p.SourcePlatformId == "4");
            n64.FirstReleaseDate.Should().Be(new DateTime(1996, 6, 23, 0, 0, 0, DateTimeKind.Utc));
            n64.RegionalReleases.Select(r => r.Region).Should().Equal(Region.Japan, Region.Usa, Region.Europe);

            result.Platforms.Single(p => p.SourcePlatformId == "5").RegionalReleases.Single().Region.Should().Be(Region.World);
        }

        [Test]
        public void should_map_remake()
        {
            Subject.Search(new GameSearchRequest { Term = "super mario 64" }).Last().GameType.Should().Be(GameType.Remake);
        }

        [Test]
        public void should_get_game_by_id()
        {
            Subject.GetGame("1074").Title.Should().Be("Super Mario 64");

            Encoding.UTF8.GetString(LastGamesRequest.ContentData).Should().Contain("where id = 1074;");
        }

        [Test]
        public void should_return_null_for_non_numeric_id()
        {
            Subject.GetGame("abc").Should().BeNull();
            _requests.Should().BeEmpty();
        }

        [Test]
        public void test_should_fail_when_twitch_rejects_credentials()
        {
            Mocker.GetMock<IHttpClient>()
                  .Setup(c => c.Execute(It.Is<HttpRequest>(r => r.Url.Host == "id.twitch.tv")))
                  .Returns<HttpRequest>(r => throw new HttpException(new HttpResponse(r, new HttpHeader(), "{\"status\":400,\"message\":\"invalid client\"}", HttpStatusCode.BadRequest)));

            var result = Subject.Test();

            result.IsValid.Should().BeFalse();
            result.Errors.Single().ErrorMessage.Should().Contain("Twitch rejected");
            ExceptionVerification.ExpectedWarns(1);
        }

        [Test]
        public void test_should_fail_without_credentials()
        {
            Subject.Definition.Settings = new IgdbSettings();

            Subject.Test().IsValid.Should().BeFalse();
            _requests.Should().BeEmpty();
        }
    }
}
