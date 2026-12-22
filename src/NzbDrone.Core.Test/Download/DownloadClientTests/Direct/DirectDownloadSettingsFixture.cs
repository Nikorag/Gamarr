using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Download.Clients.Direct;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.Download.DownloadClientTests.Direct
{
    [TestFixture]
    public class DirectDownloadSettingsFixture : CoreTest
    {
        [Test]
        public void defaults_should_be_populated()
        {
            var settings = new DirectDownloadSettings
            {
                DownloadFolder = @"c:\downloads\direct".AsOsAgnostic()
            };

            settings.AllowedHosts.Should().Contain("archive.org");
            settings.MaxParallelDownloads.Should().Be(2);
            settings.GameCategory.Should().Be(DirectDownload.Category);
            settings.Validate().IsValid.Should().BeTrue();
        }

        [TestCase(1)]
        [TestCase(8)]
        public void valid_parallel_downloads_should_pass(int maxParallel)
        {
            var settings = new DirectDownloadSettings
            {
                DownloadFolder = @"c:\downloads\direct".AsOsAgnostic(),
                MaxParallelDownloads = maxParallel
            };

            settings.Validate().IsValid.Should().BeTrue();
        }

        [TestCase(0)]
        [TestCase(9)]
        public void out_of_range_parallel_downloads_should_fail(int maxParallel)
        {
            var settings = new DirectDownloadSettings
            {
                DownloadFolder = @"c:\downloads\direct".AsOsAgnostic(),
                MaxParallelDownloads = maxParallel
            };

            var result = settings.Validate();
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.PropertyName == nameof(DirectDownloadSettings.MaxParallelDownloads));
        }

        [TestCase("")]
        [TestCase("   ")]
        public void empty_allowed_hosts_should_fail(string hosts)
        {
            var settings = new DirectDownloadSettings
            {
                DownloadFolder = @"c:\downloads\direct".AsOsAgnostic(),
                AllowedHosts = hosts
            };

            var result = settings.Validate();
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.PropertyName == nameof(DirectDownloadSettings.AllowedHosts));
        }
    }
}
