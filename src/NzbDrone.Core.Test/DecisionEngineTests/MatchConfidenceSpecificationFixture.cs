using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.DecisionEngine.Specifications;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.DecisionEngineTests
{
    [TestFixture]
    public class MatchConfidenceSpecificationFixture : CoreTest<MatchConfidenceSpecification>
    {
        private RemoteGame _remoteGame;

        [SetUp]
        public void Setup()
        {
            _remoteGame = new RemoteGame
            {
                Release = new ReleaseInfo { Title = "Super Mario 64 (USA)" },
                PlatformRelease = new PlatformRelease { Id = 1, PlatformId = "n64" },
                Match = new GameReleaseMatch { Confidence = 70 }
            };

            Mocker.GetMock<IConfigService>()
                  .SetupGet(s => s.MatchConfidenceThreshold)
                  .Returns(80);
        }

        [Test]
        public void should_reject_when_confidence_is_below_threshold()
        {
            var result = Subject.IsSatisfiedBy(_remoteGame, new());

            result.Accepted.Should().BeFalse();
            result.Reason.Should().Be(DownloadRejectionReason.LowMatchConfidence);
        }

        [TestCase(80)]
        [TestCase(95)]
        public void should_accept_when_confidence_meets_threshold(int confidence)
        {
            _remoteGame.Match.Confidence = confidence;

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_use_configured_threshold()
        {
            Mocker.GetMock<IConfigService>()
                  .SetupGet(s => s.MatchConfidenceThreshold)
                  .Returns(60);

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_accept_overridden_match_regardless_of_confidence()
        {
            _remoteGame.Match.Confidence = 0;
            _remoteGame.MatchOverridden = true;

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_reject_when_there_is_no_match()
        {
            _remoteGame.Match = null;

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeFalse();
        }
    }
}
