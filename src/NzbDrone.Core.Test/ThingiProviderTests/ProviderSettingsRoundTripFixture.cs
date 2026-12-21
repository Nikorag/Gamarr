using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Download;
using NzbDrone.Core.Download.Clients.Transmission;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.ThingiProvider;

namespace NzbDrone.Core.Test.ThingiProviderTests
{
    // Every provider's settings must survive being saved and read back. A settings class whose [JsonConstructor]
    // parameters don't match its properties saves without error and then fails every read, which breaks the whole
    // provider list (Transmission's tvCategory parameter, left behind by the TvCategory -> GameCategory rename).
    [TestFixture]
    public class ProviderSettingsRoundTripFixture : DbTest<DownloadClientRepository, DownloadClientDefinition>
    {
        private static IEnumerable<Type> SettingsTypes()
        {
            return typeof(IProviderConfig).Assembly.GetTypes()
                .Where(t => typeof(IProviderConfig).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract && !t.IsGenericTypeDefinition)
                .Where(t => t != typeof(NullConfig))
                .Where(t => t.GetConstructor(Type.EmptyTypes) != null)
                .OrderBy(t => t.FullName);
        }

        [Test]
        public void should_find_provider_settings_types()
        {
            SettingsTypes().Should().Contain(typeof(TransmissionSettings));
        }

        [TestCaseSource(nameof(SettingsTypes))]
        public void settings_should_read_back_after_saving(Type settingsType)
        {
            var settings = (IProviderConfig)Activator.CreateInstance(settingsType);

            Subject.Insert(new DownloadClientDefinition
            {
                Name = settingsType.Name,
                Implementation = settingsType.Name,
                ConfigContract = settingsType.Name,
                Settings = settings
            });

            var read = Subject.All().Single();

            read.Settings.Should().BeOfType(settingsType);
        }

        [Test]
        public void transmission_category_should_read_back()
        {
            var settings = new TransmissionSettings { GameCategory = "games" };

            Subject.Insert(new DownloadClientDefinition
            {
                Name = "Transmission",
                Implementation = "Transmission",
                ConfigContract = nameof(TransmissionSettings),
                Settings = settings
            });

            var read = (TransmissionSettings)Subject.All().Single().Settings;

            read.GameCategory.Should().Be("games");
        }
    }
}
