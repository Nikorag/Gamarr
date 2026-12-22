using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.DecisionEngine.Specifications;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Components;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.DecisionEngineTests
{
    [TestFixture]
    public class MonitoredComponentSpecificationFixture : CoreTest<MonitoredSpecification>
    {
        private RemoteGame Release(GameComponent component, bool monitorUpdates = false)
        {
            return new RemoteGame
            {
                Game = new Game { Monitored = true },
                PlatformRelease = new PlatformRelease { Monitored = true, MonitorUpdates = monitorUpdates },
                Component = component
            };
        }

        private DownloadSpecDecision Decide(RemoteGame remoteGame) => Subject.IsSatisfiedBy(remoteGame, new ReleaseDecisionInformation(false, null));

        [TestCase(true, true)]
        [TestCase(false, false)]
        public void should_grab_dlc_only_when_it_is_monitored(bool monitored, bool accepted)
        {
            Decide(Release(new GameComponent { Type = GameComponentType.Dlc, Monitored = monitored })).Accepted.Should().Be(accepted);
        }

        [TestCase(true, true)]
        [TestCase(false, false)]
        public void should_grab_new_updates_only_when_the_release_monitors_updates(bool monitorUpdates, bool accepted)
        {
            Decide(Release(new GameComponent { Type = GameComponentType.Update, Monitored = monitorUpdates }, monitorUpdates)).Accepted.Should().Be(accepted);
        }

        [Test]
        public void should_grab_the_base_game_of_a_monitored_release()
        {
            Decide(Release(new GameComponent { Type = GameComponentType.Base, Monitored = false })).Accepted.Should().BeTrue();
        }
    }
}
