using System.Collections.Generic;
using System.Linq;
using System.Net;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Cache;
using NzbDrone.Common.Http;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Import;
using NzbDrone.Core.Notifications;
using NzbDrone.Core.Notifications.RomM;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.NotificationTests.RomMTests
{
    [TestFixture]
    public class RomMFixture : CoreTest<RomM>
    {
        private RomMSettings _settings;
        private PlatformRelease _snes;
        private PlatformRelease _psx;
        private List<IReadOnlyCollection<string>> _scans;

        [SetUp]
        public void Setup()
        {
            _settings = new RomMSettings { Url = "http://romm:8080", ApiToken = "rmm_token" };
            _snes = new PlatformRelease { Id = 1, PlatformId = "snes" };
            _psx = new PlatformRelease { Id = 2, PlatformId = "psx" };
            _scans = new List<IReadOnlyCollection<string>>();

            Mocker.SetConstant<ICacheManager>(new CacheManager());

            Mocker.GetMock<IGamePathBuilder>().Setup(s => s.GetReleaseBasePath(_snes)).Returns("/data/roms/snes/");
            Mocker.GetMock<IGamePathBuilder>().Setup(s => s.GetReleaseBasePath(_psx)).Returns("/data/roms/psx");

            Mocker.GetMock<IRomMProxy>()
                  .Setup(s => s.Scan(It.IsAny<RomMSettings>(), It.IsAny<IReadOnlyCollection<string>>()))
                  .Callback<RomMSettings, IReadOnlyCollection<string>>((s, f) => _scans.Add(f.ToList()))
                  .Returns(RomMScanResult.Started);

            Subject.Definition = new NotificationDefinition { Id = 5, Name = "RomM", Implementation = "RomM", Settings = _settings };
        }

        private void GivenVersion(string version)
        {
            Mocker.GetMock<IRomMProxy>().Setup(s => s.GetVersion(It.IsAny<RomMSettings>())).Returns(version);
        }

        private static ImportMessage Import(PlatformRelease release)
        {
            return new ImportMessage { PlatformRelease = release, GameFile = new GameFile() };
        }

        [Test]
        public void should_send_one_scan_for_all_imported_platforms()
        {
            Subject.OnImport(Import(_snes));
            Subject.OnImport(Import(_snes));
            Subject.OnImport(Import(_psx));

            _scans.Should().BeEmpty();

            Subject.ProcessQueue();

            _scans.Should().ContainSingle().Which.Should().BeEquivalentTo(new[] { "snes", "psx" });
        }

        [Test]
        public void should_not_scan_again_until_something_else_is_imported()
        {
            Subject.OnImport(Import(_snes));
            Subject.ProcessQueue();
            Subject.ProcessQueue();

            _scans.Should().HaveCount(1);

            Subject.OnImport(Import(_psx));
            Subject.ProcessQueue();

            _scans.Should().HaveCount(2);
            _scans[1].Should().Equal("psx");
        }

        [Test]
        public void should_not_scan_when_nothing_happened()
        {
            Subject.ProcessQueue();

            Mocker.GetMock<IRomMProxy>().Verify(s => s.Scan(It.IsAny<RomMSettings>(), It.IsAny<IReadOnlyCollection<string>>()), Times.Never());
        }

        [Test]
        public void should_scan_whole_library_when_not_limited_to_changed_platforms()
        {
            _settings.ScanChangedPlatformsOnly = false;

            Subject.OnImport(Import(_snes));
            Subject.ProcessQueue();

            _scans.Single().Should().BeEmpty();
        }

        [Test]
        public void should_scan_whole_library_after_deleting_files()
        {
            Subject.OnImport(Import(_snes));
            Subject.OnGameDelete(new GameDeleteMessage(new Game { Title = "Alpha" }, true));
            Subject.ProcessQueue();

            _scans.Single().Should().BeEmpty();
        }

        [Test]
        public void should_not_scan_after_deleting_a_game_without_files()
        {
            Subject.OnGameDelete(new GameDeleteMessage(new Game { Title = "Alpha" }, false));
            Subject.ProcessQueue();

            _scans.Should().BeEmpty();
        }

        [Test]
        public void should_keep_queues_of_two_servers_apart()
        {
            var other = new RomM(Mocker.GetMock<IRomMProxy>().Object, Mocker.GetMock<IGamePathBuilder>().Object, Mocker.Resolve<ICacheManager>(), TestLogger)
            {
                Definition = new NotificationDefinition { Id = 6, Name = "RomM 2", Implementation = "RomM", Settings = new RomMSettings { Url = "http://other:8080", ApiToken = "rmm_x" } }
            };

            Subject.OnImport(Import(_snes));
            other.OnImport(Import(_psx));

            Subject.ProcessQueue();
            _scans.Single().Should().Equal("snes");

            other.ProcessQueue();
            _scans.Last().Should().Equal("psx");
        }

        [Test]
        public void should_not_fail_when_romm_is_already_scanning()
        {
            Mocker.GetMock<IRomMProxy>()
                  .Setup(s => s.Scan(It.IsAny<RomMSettings>(), It.IsAny<IReadOnlyCollection<string>>()))
                  .Returns(RomMScanResult.AlreadyRunning);

            Subject.OnImport(Import(_snes));

            Assert.DoesNotThrow(() => Subject.ProcessQueue());
        }

        [TestCase("/data/roms/snes", "snes")]
        [TestCase("/data/roms/snes/", "snes")]
        [TestCase("/data/snes/roms", "snes")]
        [TestCase("/data/snes/Roms/", "snes")]
        public void should_name_platform_by_last_folder_of_release_path(string basePath, string folder)
        {
            var builder = new Mock<IGamePathBuilder>();
            builder.Setup(s => s.GetReleaseBasePath(It.IsAny<PlatformRelease>())).Returns(basePath);

            RomM.PlatformFolder(builder.Object, _snes).Should().Be(folder);
        }

        [Test]
        public void should_have_no_platform_folder_without_release()
        {
            RomM.PlatformFolder(Mocker.GetMock<IGamePathBuilder>().Object, null).Should().BeNull();
        }

        [TestCase("5.4.0")]
        [TestCase("5.10.1")]
        [TestCase("6.0.0-beta.1")]
        [TestCase("development")]
        public void should_pass_test_on_supported_version(string version)
        {
            GivenVersion(version);

            Subject.Test().IsValid.Should().BeTrue();

            Mocker.GetMock<IRomMProxy>().Verify(s => s.CheckToken(_settings), Times.Once());
            Mocker.GetMock<IRomMProxy>().Verify(s => s.CheckCanScan(_settings), Times.Once());
            Mocker.GetMock<IRomMProxy>().Verify(s => s.GetPlatforms(_settings), Times.Once());
        }

        [TestCase("5.3.9")]
        [TestCase("4.8.0")]
        [TestCase("5.3.0-rc.2")]
        public void should_fail_test_on_old_version(string version)
        {
            GivenVersion(version);

            var result = Subject.Test();

            result.IsValid.Should().BeFalse();
            result.Errors.Single().PropertyName.Should().Be("Url");
            result.Errors.Single().ErrorMessage.Should().Contain("too old").And.Contain("5.4.0");
            Mocker.GetMock<IRomMProxy>().Verify(s => s.CheckToken(It.IsAny<RomMSettings>()), Times.Never());
        }

        [TestCase(null)]
        [TestCase("")]
        public void should_fail_test_when_no_version_is_reported(string version)
        {
            GivenVersion(version);

            var result = Subject.Test();

            result.IsValid.Should().BeFalse();
            result.Errors.Single().PropertyName.Should().Be("Url");
        }

        [Test]
        public void should_report_rejected_token_on_api_token_field()
        {
            GivenVersion("5.4.0");
            Mocker.GetMock<IRomMProxy>().Setup(s => s.CheckToken(It.IsAny<RomMSettings>())).Throws(new RomMException("RomM rejected the API token"));

            var result = Subject.Test();

            result.Errors.Single().PropertyName.Should().Be("ApiToken");
        }

        [Test]
        public void should_report_connection_failure_on_url_field()
        {
            Mocker.GetMock<IRomMProxy>().Setup(s => s.GetVersion(It.IsAny<RomMSettings>())).Throws(new RomMException("Couldn't connect to RomM: refused"));

            var result = Subject.Test();

            result.Errors.Single().PropertyName.Should().Be("Url");
        }

        [Test]
        public void should_report_401_from_romm_as_token_error()
        {
            var http = new Mock<IHttpClient>();
            http.Setup(s => s.Execute(It.IsAny<HttpRequest>())).Returns<HttpRequest>(r =>
            {
                if (r.Url.FullUri.EndsWith("api/heartbeat"))
                {
                    return new HttpResponse(r, new HttpHeader(), "{\"SYSTEM\":{\"VERSION\":\"5.4.1\"}}");
                }

                throw new HttpException(new HttpResponse(r, new HttpHeader(), "{\"detail\":\"Invalid token\"}", HttpStatusCode.Unauthorized));
            });

            var subject = new RomM(new RomMProxy(http.Object, TestLogger), Mocker.GetMock<IGamePathBuilder>().Object, new CacheManager(), TestLogger)
            {
                Definition = Subject.Definition
            };

            var result = subject.Test();

            result.IsValid.Should().BeFalse();
            result.Errors.Single().PropertyName.Should().Be("ApiToken");
            result.Errors.Single().ErrorMessage.Should().Be("RomM rejected the API token");
        }
    }
}
