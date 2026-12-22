using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Annotations;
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

            settings.BaseUrl.Should().BeEmpty();
            settings.MultiLanguages.Should().BeEmpty();
            settings.FailDownloads.Should().BeEmpty();
            settings.Validate().IsValid.Should().BeTrue();
        }

        [Test]
        public void host_settings_should_not_be_exposed_as_fields()
        {
            typeof(DirectIndexerSettings).GetProperty("ProviderHosts").Should().BeNull();
            typeof(DirectIndexerSettings)
                .GetProperty(nameof(DirectIndexerSettings.BaseUrl))
                .GetCustomAttributes(typeof(FieldDefinitionAttribute), false)
                .Should().BeEmpty();
        }
    }
}
