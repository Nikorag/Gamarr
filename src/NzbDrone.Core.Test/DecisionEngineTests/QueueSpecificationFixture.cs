using System.Collections.Generic;
using System.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.DecisionEngine.Specifications;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Queue;
using NzbDrone.Core.Test.CustomFormats;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.DecisionEngineTests
{
    [TestFixture]
    public class QueueSpecificationFixture : CoreTest<QueueSpecification>
    {
        private PlatformRelease _platformRelease;
        private PlatformRelease _otherPlatformRelease;
        private RemoteGame _remoteGame;

        [SetUp]
        public void Setup()
        {
            Mocker.Resolve<UpgradableSpecification>();

            CustomFormatsTestHelpers.GivenCustomFormats();

            _platformRelease = Builder<PlatformRelease>.CreateNew()
                                     .With(p => p.Id = 1)
                                     .With(p => p.VariantMonitoring = VariantMonitoring.BestOnly)
                                     .With(e => e.QualityProfile = new QualityProfile
                                                                {
                                                                    UpgradeAllowed = true,
                                                                    Items = Qualities.QualityFixture.GetDefaultQualities(),
                                                                    FormatItems = CustomFormatsTestHelpers.GetSampleFormatItems(),
                                                                    MinFormatScore = 0
                                                                })
                                     .Build();

            _otherPlatformRelease = Builder<PlatformRelease>.CreateNew()
                                          .With(s => s.Id = 2)
                                          .Build();

            _remoteGame = GivenRemoteGame(_platformRelease, Quality.DVD);

            Mocker.GetMock<ICustomFormatCalculationService>()
                  .Setup(x => x.ParseCustomFormat(It.IsAny<RemoteGame>(), It.IsAny<long>()))
                  .Returns(new List<CustomFormat>());
        }

        private RemoteGame GivenRemoteGame(PlatformRelease platformRelease, Quality quality, int revision = 1)
        {
            return new RemoteGame
            {
                PlatformRelease = platformRelease,
                ParsedRelease = new ParsedGameRelease { Title = "Super Mario 64" },
                Quality = new QualityModel(quality, new Revision(version: revision)),
                Release = Builder<ReleaseInfo>.CreateNew().Build(),
                CustomFormats = new List<CustomFormat>()
            };
        }

        private void GivenEmptyQueue()
        {
            Mocker.GetMock<IQueueService>()
                .Setup(s => s.GetQueue())
                .Returns(new List<Queue.Queue>());
        }

        private void GivenQueue(IEnumerable<RemoteGame> remoteGames, TrackedDownloadState trackedDownloadState = TrackedDownloadState.Downloading)
        {
            var queue = remoteGames.Select(remoteGame => new Queue.Queue
            {
                RemoteGame = remoteGame,
                TrackedDownloadState = trackedDownloadState
            });

            Mocker.GetMock<IQueueService>()
                .Setup(s => s.GetQueue())
                .Returns(queue.ToList());
        }

        [Test]
        public void should_return_true_when_queue_is_empty()
        {
            GivenEmptyQueue();
            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_return_true_when_platform_release_doesnt_match()
        {
            GivenQueue(new List<RemoteGame> { GivenRemoteGame(_otherPlatformRelease, Quality.DVD) });

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_return_false_if_everything_is_the_same()
        {
            _platformRelease.QualityProfile.Value.Cutoff = Quality.Bluray1080p.Id;

            GivenQueue(new List<RemoteGame> { GivenRemoteGame(_platformRelease, Quality.DVD) });

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeFalse();
        }

        [Test]
        public void should_return_true_when_quality_in_queue_is_lower()
        {
            _platformRelease.QualityProfile.Value.Cutoff = Quality.Bluray1080p.Id;

            GivenQueue(new List<RemoteGame> { GivenRemoteGame(_platformRelease, Quality.SDTV) });

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_return_false_when_quality_in_queue_is_better()
        {
            _platformRelease.QualityProfile.Value.Cutoff = Quality.Bluray1080p.Id;

            GivenQueue(new List<RemoteGame> { GivenRemoteGame(_platformRelease, Quality.HDTV720p) });

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeFalse();
        }

        [Test]
        public void should_return_false_when_queued_release_meets_cutoff()
        {
            _platformRelease.QualityProfile.Value.Cutoff = Quality.SDTV.Id;
            _remoteGame.Quality = new QualityModel(Quality.HDTV720p);

            GivenQueue(new List<RemoteGame> { GivenRemoteGame(_platformRelease, Quality.SDTV) });

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeFalse();
        }

        [Test]
        public void should_return_true_if_queued_release_is_failed_pending()
        {
            _platformRelease.QualityProfile.Value.Cutoff = Quality.Bluray1080p.Id;

            GivenQueue(new List<RemoteGame> { GivenRemoteGame(_platformRelease, Quality.DVD) }, TrackedDownloadState.FailedPending);

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_return_false_if_same_quality_non_proper_in_queue_and_download_propers_is_do_not_upgrade()
        {
            _platformRelease.QualityProfile.Value.Cutoff = Quality.Bluray1080p.Id;
            _remoteGame.Quality = new QualityModel(Quality.DVD, new Revision(version: 2));

            Mocker.GetMock<IConfigService>()
                  .Setup(s => s.DownloadPropersAndRepacks)
                  .Returns(ProperDownloadTypes.DoNotUpgrade);

            GivenQueue(new List<RemoteGame> { GivenRemoteGame(_platformRelease, Quality.DVD) });

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeFalse();
        }
    }
}
