using System.Linq;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Games;
using NzbDrone.Core.IndexerSearch;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.IndexerSearchTests
{
    [TestFixture]
    public class SearchOnAddServiceFixture : CoreTest<SearchOnAddService>
    {
        private void Added(bool monitored, bool search)
        {
            Subject.Handle(new PlatformReleaseAddedEvent(new PlatformRelease { Id = 12, GameId = 3, PlatformId = "snes", Monitored = monitored }, search));
        }

        [Test]
        public void should_search_for_a_monitored_release_when_asked()
        {
            Added(true, true);

            Mocker.GetMock<IManageCommandQueue>()
                  .Verify(s => s.Push(It.Is<GameSearchCommand>(c => c.PlatformReleaseIds.Single() == 12), It.IsAny<CommandPriority>(), It.IsAny<CommandTrigger>()), Times.Once());
        }

        [TestCase(true, false)]
        [TestCase(false, true)]
        public void should_not_search_unless_asked_and_monitored(bool monitored, bool search)
        {
            Added(monitored, search);

            Mocker.GetMock<IManageCommandQueue>()
                  .Verify(s => s.Push(It.IsAny<GameSearchCommand>(), It.IsAny<CommandPriority>(), It.IsAny<CommandTrigger>()), Times.Never());
        }
    }
}
