using System.Collections.Generic;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.GameMetadata;
using NzbDrone.Core.HealthCheck.Checks;
using NzbDrone.Core.Localization;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.HealthCheck.Checks
{
    [TestFixture]
    public class GameMetadataSourceCheckFixture : CoreTest<GameMetadataSourceCheck>
    {
        private IGameMetadataSource _source;

        [SetUp]
        public void SetUp()
        {
            _source = Mock.Of<IGameMetadataSource>();

            Mocker.GetMock<IGameMetadataSourceFactory>()
                  .Setup(s => s.SearchConfigured())
                  .Returns(new List<IGameMetadataSource>());

            Mocker.GetMock<IGameMetadataSourceFactory>()
                  .Setup(s => s.SearchEnabled())
                  .Returns(new List<IGameMetadataSource>());

            Mocker.GetMock<ILocalizationService>()
                  .Setup(s => s.GetLocalizedString(It.IsAny<string>()))
                  .Returns("Some Message");
        }

        private void GivenConfigured()
        {
            Mocker.GetMock<IGameMetadataSourceFactory>()
                  .Setup(s => s.SearchConfigured())
                  .Returns(new List<IGameMetadataSource> { _source });
        }

        private void GivenAvailable()
        {
            Mocker.GetMock<IGameMetadataSourceFactory>()
                  .Setup(s => s.SearchEnabled())
                  .Returns(new List<IGameMetadataSource> { _source });
        }

        [Test]
        public void should_return_error_when_no_metadata_source_is_enabled_for_search()
        {
            Subject.Check().ShouldBeError();
        }

        [Test]
        public void should_return_warning_when_every_search_source_is_backing_off()
        {
            GivenConfigured();

            Subject.Check().ShouldBeWarning();
        }

        [Test]
        public void should_return_ok_when_a_search_source_is_available()
        {
            GivenConfigured();
            GivenAvailable();

            Subject.Check().ShouldBeOk();
        }
    }
}
