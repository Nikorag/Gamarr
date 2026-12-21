using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using FluentAssertions;
using Moq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using NzbDrone.Common.Http;
using NzbDrone.Core.Notifications.RomM;
using NzbDrone.Core.Test.Framework;
using HttpResponse = NzbDrone.Common.Http.HttpResponse;

namespace NzbDrone.Core.Test.NotificationTests.RomMTests
{
    [TestFixture]
    public class RomMProxyFixture : CoreTest<RomMProxy>
    {
        private RomMSettings _settings;
        private List<HttpRequest> _requests;

        [SetUp]
        public void Setup()
        {
            _settings = new RomMSettings { Url = "http://romm:8080/", ApiToken = "rmm_secret" };
            _requests = new List<HttpRequest>();
        }

        private void GivenResponse(string content, HttpStatusCode status = HttpStatusCode.OK)
        {
            Mocker.GetMock<IHttpClient>()
                  .Setup(s => s.Execute(It.IsAny<HttpRequest>()))
                  .Returns<HttpRequest>(r =>
                  {
                      _requests.Add(r);

                      var response = new HttpResponse(r, new HttpHeader(), content, status);

                      if ((int)status >= 400)
                      {
                          throw new HttpException(response);
                      }

                      return response;
                  });
        }

        private HttpRequest Request => _requests.Single();

        private string Body => Encoding.UTF8.GetString(Request.ContentData);

        [Test]
        public void should_read_version_without_token()
        {
            GivenResponse("{\"SYSTEM\":{\"VERSION\":\"5.4.1\",\"SHOW_SETUP_WIZARD\":false}}");

            Subject.GetVersion(_settings).Should().Be("5.4.1");

            Request.Url.FullUri.Should().Be("http://romm:8080/api/heartbeat");
            Request.Headers.GetSingleValue("Authorization").Should().BeNull();
        }

        [Test]
        public void should_return_null_version_for_other_json()
        {
            GivenResponse("{\"status\":\"ok\"}");

            Subject.GetVersion(_settings).Should().BeNull();
        }

        [Test]
        public void should_fail_on_a_response_that_is_not_json()
        {
            GivenResponse("<html>a different app</html>");

            Assert.Throws<RomMException>(() => Subject.GetVersion(_settings)).Message.Should().Contain("couldn't read");
        }

        [Test]
        public void should_send_token_as_bearer()
        {
            GivenResponse("{}");

            Subject.CheckToken(_settings);

            Request.Url.FullUri.Should().Be("http://romm:8080/api/users/me");
            Request.Headers.GetSingleValue("Authorization").Should().Be("Bearer rmm_secret");
        }

        [Test]
        public void should_ask_for_quick_scan_of_given_platforms()
        {
            GivenResponse("{\"task_id\":\"1\"}");

            Subject.Scan(_settings, new[] { "snes", "psx" }).Should().Be(RomMScanResult.Started);

            Request.Method.Should().Be(HttpMethod.Post);
            Request.Url.FullUri.Should().Be("http://romm:8080/api/tasks/scan");
            Request.Headers.ContentType.Should().StartWith("application/json");
            Request.Headers.GetSingleValue("Authorization").Should().Be("Bearer rmm_secret");

            var body = JObject.Parse(Body);
            body["type"].Value<string>().Should().Be("quick");
            body["platform_fs_slugs"].Values<string>().Should().Equal("snes", "psx");
        }

        [Test]
        public void should_scan_everything_without_platforms()
        {
            GivenResponse("{}");

            Subject.Scan(_settings, new List<string>());

            var body = JObject.Parse(Body);
            body["type"].Value<string>().Should().Be("quick");
            body.ContainsKey("platform_fs_slugs").Should().BeFalse();
        }

        [Test]
        public void should_report_scan_already_running()
        {
            GivenResponse("{\"detail\":\"busy\"}", HttpStatusCode.Conflict);

            Subject.Scan(_settings, new[] { "snes" }).Should().Be(RomMScanResult.AlreadyRunning);
        }

        [TestCase(HttpStatusCode.Unauthorized, "RomM rejected the API token")]
        [TestCase(HttpStatusCode.Forbidden, "scopes")]
        [TestCase(HttpStatusCode.NotFound, "5.4 or later")]
        [TestCase(HttpStatusCode.ServiceUnavailable, "scan worker")]
        [TestCase(HttpStatusCode.InternalServerError, "RomM returned 500")]
        public void should_explain_http_errors(HttpStatusCode status, string message)
        {
            GivenResponse("{}", status);

            Assert.Throws<RomMException>(() => Subject.Scan(_settings, new[] { "snes" })).Message.Should().Contain(message);
        }

        [Test]
        public void should_explain_connection_failure()
        {
            Mocker.GetMock<IHttpClient>().Setup(s => s.Execute(It.IsAny<HttpRequest>())).Throws(new WebException("Connection refused"));

            Assert.Throws<RomMException>(() => Subject.GetPlatforms(_settings)).Message.Should().Contain("Couldn't connect to RomM");
        }

        [Test]
        public void should_read_platforms()
        {
            GivenResponse("[{\"id\":3,\"slug\":\"snes\",\"fs_slug\":\"sfc\",\"name\":\"Super Nintendo\"},{\"id\":4,\"slug\":\"psx\",\"fs_slug\":\"psx\",\"name\":\"PlayStation\"}]");

            var platforms = Subject.GetPlatforms(_settings);

            platforms.Should().HaveCount(2);
            platforms[0].Id.Should().Be(3);
            platforms[0].FsSlug.Should().Be("sfc");
            Request.Url.FullUri.Should().Be("http://romm:8080/api/platforms");
        }

        [Test]
        public void should_search_roms_of_platform()
        {
            GivenResponse("{\"items\":[{\"id\":42,\"platform_id\":3,\"fs_name\":\"Alpha Quest (World).zip\",\"name\":\"Alpha Quest\"}],\"total\":1}");

            var roms = Subject.SearchRoms(_settings, 3, "Alpha Quest");

            roms.Single().Id.Should().Be(42);
            roms.Single().FsName.Should().Be("Alpha Quest (World).zip");

            var uri = Request.Url.FullUri;
            uri.Should().StartWith("http://romm:8080/api/roms?");
            uri.Should().Contain("platform_ids=3");
            uri.Should().Contain("search_term=Alpha%20Quest").And.Subject.Should().Contain("limit=50");
        }

        [Test]
        public void should_return_no_roms_when_page_has_no_items()
        {
            GivenResponse("{}");

            Subject.SearchRoms(_settings, 3, "x").Should().BeEmpty();
        }
    }
}
