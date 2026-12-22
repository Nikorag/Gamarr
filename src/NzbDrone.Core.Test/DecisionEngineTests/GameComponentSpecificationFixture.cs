using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.DecisionEngine.Specifications;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Components;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.IndexerSearch.Definitions;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Test.GamesTests.Components;

namespace NzbDrone.Core.Test.DecisionEngineTests
{
    [TestFixture]
    public class GameComponentSpecificationFixture : CoreTest<GameComponentSpecification>
    {
        private List<GameComponent> _components;
        private List<GameFile> _files;
        private PlatformRelease _release;

        [SetUp]
        public void Setup()
        {
            _components = Mocker.UseInMemoryComponents();
            _files = new List<GameFile>();
            _release = new PlatformRelease { Id = 2, GameId = 1, PlatformId = "switch" };

            _components.Add(new GameComponent { Id = 10, PlatformReleaseId = 2, Type = GameComponentType.Base, Key = "base" });
            _components.Add(new GameComponent { Id = 11, PlatformReleaseId = 2, Type = GameComponentType.Dlc, Key = "igdb:1", Title = "Booster Pass" });

            Mocker.GetMock<IGameFileService>().Setup(s => s.GetByPlatformReleaseId(2)).Returns(() => _files);
        }

        private RemoteGame Release(GameComponent component, string problem = null)
        {
            return new RemoteGame { PlatformRelease = _release, Component = component, ComponentProblem = problem, ParsedRelease = new ParsedGameRelease() };
        }

        private void GivenHeldUpdate(string version)
        {
            var update = new GameComponent { Id = 20 + _components.Count, PlatformReleaseId = 2, Type = GameComponentType.Update, Key = version };
            _components.Add(update);
            _files.Add(new GameFile { PlatformReleaseId = 2, ComponentId = update.Id });
        }

        private static GameComponent Update(string version) => new() { Type = GameComponentType.Update, Key = version };

        [Test]
        public void should_reject_a_release_whose_component_is_unknown()
        {
            var decision = Subject.IsSatisfiedBy(Release(null, "no DLC called 'X'"), new ReleaseDecisionInformation(false, null));

            decision.Accepted.Should().BeFalse();
            decision.Reason.Should().Be(DownloadRejectionReason.UnknownComponent);
        }

        [TestCase("3.0.0", true)]
        [TestCase("2.4.0", true)]
        [TestCase("2.3.9", false)]
        public void should_take_only_updates_as_new_as_the_newest_held(string version, bool accepted)
        {
            GivenHeldUpdate("2.4.0");
            GivenHeldUpdate("1.0");

            Subject.IsSatisfiedBy(Release(Update(version)), new ReleaseDecisionInformation(false, null)).Accepted.Should().Be(accepted);
        }

        [Test]
        public void a_dlc_search_should_take_only_that_dlc()
        {
            var criteria = new GameSearchCriteria { ComponentType = GameComponentType.Dlc, Component = _components[1] };
            var information = new ReleaseDecisionInformation(false, criteria);

            Subject.IsSatisfiedBy(Release(_components[1]), information).Accepted.Should().BeTrue();
            Subject.IsSatisfiedBy(Release(_components[0]), information).Accepted.Should().BeFalse();
            Subject.IsSatisfiedBy(Release(Update("1.0")), information).Accepted.Should().BeFalse();
        }

        [Test]
        public void a_game_search_should_not_take_dlc_or_updates()
        {
            var information = new ReleaseDecisionInformation(false, new GameSearchCriteria());

            Subject.IsSatisfiedBy(Release(_components[0]), information).Accepted.Should().BeTrue();
            Subject.IsSatisfiedBy(Release(_components[1]), information).Accepted.Should().BeFalse();
            Subject.IsSatisfiedBy(Release(Update("1.0")), information).Accepted.Should().BeFalse();
        }
    }
}
