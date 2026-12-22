using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Indexers.Direct;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.IndexerTests.Direct
{
    [TestFixture]
    public class DirectIndexerSettingsFixture : CoreTest
    {
        [Test]
        public void defaults_should_be_configured_and_valid()
        {
            var settings = new DirectIndexerSettings();

            settings.BaseUrl.Should().Be("https://uptobox.dlarchive.my.id");
            settings.ProviderHosts.Should().Contain("archive.org");
            settings.MultiLanguages.Should().BeEmpty();
            settings.FailDownloads.Should().BeEmpty();
            settings.Validate().IsValid.Should().BeTrue();
        }

        [TestCase("http://example.com")]
        [TestCase("https://example.com/path")]
        [TestCase(null)]
        public void valid_or_null_base_url_should_pass_validation(string baseUrl)
        {
            var settings = new DirectIndexerSettings { BaseUrl = baseUrl };

            settings.Validate().IsValid.Should().BeTrue();
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("ftp://example.com/file")]
        [TestCase("not-a-url")]
        [TestCase("/relative/path")]
        public void invalid_base_url_should_fail_validation(string baseUrl)
        {
            var settings = new DirectIndexerSettings { BaseUrl = baseUrl };

            var result = settings.Validate();
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.PropertyName == nameof(DirectIndexerSettings.BaseUrl));
        }
    }
}
