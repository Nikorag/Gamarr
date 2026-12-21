using System.Collections.Generic;
using System.Linq;
using System.Net;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Http;
using NzbDrone.Core.GameMetadata;
using NzbDrone.Core.GameMetadata.ScreenScraper;
using NzbDrone.Core.Games;
using NzbDrone.Core.MediaCover;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GameMetadataTests
{
    [TestFixture]
    public class ScreenScraperFixture : CoreTest<ScreenScraper>
    {
        private List<HttpRequest> _requests;

        [SetUp]
        public void Setup()
        {
            _requests = new List<HttpRequest>();

            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());
            Mocker.SetConstant<IPlatformRegistry>(Mocker.Resolve<PlatformRegistry>());

            GivenResponse(r => new HttpResponse(r, new HttpHeader(), ReadAllText("Files/GameMetadata/screenscraper_search_ff7.json")));

            Subject.Definition = new GameMetadataSourceDefinition
            {
                Id = 3,
                Name = "ScreenScraper",
                Settings = new ScreenScraperSettings { DevId = "dev", DevPassword = "devpass", Username = "user", Password = "pass" }
            };
        }

        private void GivenResponse(System.Func<HttpRequest, HttpResponse> response)
        {
            Mocker.GetMock<IHttpClient>()
                  .Setup(c => c.Execute(It.IsAny<HttpRequest>()))
                  .Returns<HttpRequest>(r =>
                  {
                      _requests.Add(r);
                      return response(r);
                  });
        }

        [Test]
        public void should_send_developer_and_user_credentials()
        {
            Subject.Search(new GameSearchRequest { Term = "final fantasy vii", PlatformId = "psx" });

            var query = _requests.Single().Url.Query;
            query.Should().Contain("devid=dev").And.Contain("devpassword=devpass").And.Contain("softname=Gamarr");
            query.Should().Contain("ssid=user").And.Contain("sspassword=pass").And.Contain("output=json");
            query.Should().Contain("systemeid=57");
            _requests.Single().Url.Path.Should().EndWith("/jeuRecherche.php");
        }

        [Test]
        public void should_map_game_and_skip_empty_results()
        {
            var result = Subject.Search(new GameSearchRequest { Term = "final fantasy vii" }).Single();

            result.Title.Should().Be("Final Fantasy VII");
            result.Overview.Should().Be("Cloud joins Avalanche.");
            result.Year.Should().Be(1997);
            result.Developers.Should().Equal("Square");
            result.Publishers.Should().Equal("Squaresoft");
            result.Genres.Should().Equal("Role playing game");
            result.AlternativeTitles.Single().Region.Should().Be(Region.Japan);
            result.Platforms.Single().SourcePlatformId.Should().Be("57");
            result.Platforms.Single().RegionalReleases.Select(r => r.Region).Should().BeEquivalentTo(new[] { Region.Japan, Region.Usa, Region.Europe });
            result.Images.Single(i => i.CoverType == MediaCoverTypes.Poster).RemoteUrl.Should().EndWith("box-2D(us)");
            result.Images.Should().Contain(i => i.CoverType == MediaCoverTypes.Screenshot);
        }

        [Test]
        public void should_report_quota_exhaustion_as_unavailable()
        {
            GivenResponse(r => throw new HttpException(new HttpResponse(r, new HttpHeader(), "Quota exceeded", (HttpStatusCode)430)));

            Assert.Throws<GameMetadataSourceUnavailableException>(() => Subject.Search(new GameSearchRequest { Term = "x" }));
        }

        [Test]
        public void should_reject_plain_text_errors()
        {
            GivenResponse(r => new HttpResponse(r, new HttpHeader(), "Erreur de login : Vérifier vos identifiants développeur !"));

            Assert.Throws<GameMetadataException>(() => Subject.Search(new GameSearchRequest { Term = "x" }));
        }
    }
}
