using System;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.VirusScanning;

namespace NzbDrone.Core.Test.VirusScanningTests
{
    [TestFixture]
    public class VirusScanServiceFixture : CoreTest<VirusScanService>
    {
        [SetUp]
        public void Setup()
        {
            Mocker.GetMock<IConfigService>().SetupGet(c => c.VirusScanHost).Returns("clamav");
            Mocker.GetMock<IConfigService>().SetupGet(c => c.VirusScanPort).Returns(3310);
        }

        private void GivenVerdict(string path, ClamdVerdict verdict, string detail = null)
        {
            Mocker.GetMock<IClamdClient>()
                  .Setup(c => c.Scan(It.Is<VirusScanSettings>(s => s.Host == "clamav" && s.Port == 3310), path))
                  .Returns(new ClamdScanResult { Verdict = verdict, Detail = detail });
        }

        [Test]
        public void should_sort_files_into_infected_and_failed()
        {
            GivenVerdict("/a", ClamdVerdict.Clean);
            GivenVerdict("/b", ClamdVerdict.Infected, "Win.Test.EICAR_HDB-1");
            GivenVerdict("/c", ClamdVerdict.Error, "INSTREAM size limit exceeded.");

            var report = Subject.Scan(new[] { "/a", "/b", "/c" });

            report.IsClean.Should().BeFalse();
            report.Infected.Should().ContainSingle(f => f.Path == "/b" && f.Detail == "Win.Test.EICAR_HDB-1");
            report.Failed.Should().ContainSingle(f => f.Path == "/c");
        }

        [Test]
        public void should_stop_when_clamd_cant_be_reached()
        {
            Mocker.GetMock<IClamdClient>()
                  .Setup(c => c.Scan(It.IsAny<VirusScanSettings>(), It.IsAny<string>()))
                  .Throws(new ClamdException("Couldn't connect to clamd at clamav:3310"));

            var report = Subject.Scan(new[] { "/a", "/b" });

            report.Failed.Should().ContainSingle(f => f.Path == "/a");
            Mocker.GetMock<IClamdClient>().Verify(c => c.Scan(It.IsAny<VirusScanSettings>(), It.IsAny<string>()), Times.Once());
        }

        [Test]
        public void should_report_a_failure_reading_a_file()
        {
            Mocker.GetMock<IClamdClient>()
                  .Setup(c => c.Scan(It.IsAny<VirusScanSettings>(), It.IsAny<string>()))
                  .Throws(new System.IO.FileNotFoundException("gone"));

            Subject.Scan(new[] { "/a", "/b" }).Failed.Should().HaveCount(2);
        }

        [Test]
        public void should_pass_a_test_with_current_definitions()
        {
            Mocker.GetMock<IClamdClient>().Setup(c => c.Version(It.IsAny<VirusScanSettings>()))
                  .Returns(new ClamdVersion { Version = "ClamAV 1.4.1", DatabaseVersion = 27490, DatabaseDate = DateTime.UtcNow.AddHours(-5) });

            var result = Subject.Test(new VirusScanSettings { Host = "clamav", Port = 3310 });

            result.IsValid.Should().BeTrue();
            result.Message.Should().StartWith("ClamAV 1.4.1, definitions 27490 from");
        }

        [Test]
        public void should_warn_about_old_definitions_in_the_test()
        {
            Mocker.GetMock<IClamdClient>().Setup(c => c.Version(It.IsAny<VirusScanSettings>()))
                  .Returns(new ClamdVersion { Version = "ClamAV 1.4.1", DatabaseDate = DateTime.UtcNow.AddDays(-10) });

            var result = Subject.Test(new VirusScanSettings { Host = "clamav", Port = 3310 });

            result.IsValid.Should().BeTrue();
            result.Message.Should().Contain("freshclam");
        }

        [Test]
        public void should_fail_a_test_without_definitions_or_host()
        {
            Mocker.GetMock<IClamdClient>().Setup(c => c.Version(It.IsAny<VirusScanSettings>()))
                  .Returns(new ClamdVersion { Version = "ClamAV 1.4.1" });

            Subject.Test(new VirusScanSettings { Host = "clamav", Port = 3310 }).IsValid.Should().BeFalse();
            Subject.Test(new VirusScanSettings { Host = "", Port = 3310 }).IsValid.Should().BeFalse();
        }

        [Test]
        public void should_fail_a_test_when_clamd_cant_be_reached()
        {
            Mocker.GetMock<IClamdClient>().Setup(c => c.Version(It.IsAny<VirusScanSettings>()))
                  .Throws(new ClamdException("Couldn't connect to clamd at clamav:3310: refused"));

            var result = Subject.Test(new VirusScanSettings { Host = "clamav", Port = 3310 });

            result.IsValid.Should().BeFalse();
            result.Message.Should().Contain("refused");
        }
    }
}
