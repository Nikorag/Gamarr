using System;
using System.Collections.Generic;
using FizzWare.NBuilder;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.DecisionEngine.Specifications;
using NzbDrone.Core.DecisionEngine.Specifications.RssSync;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.History;
using NzbDrone.Core.IndexerSearch.Definitions;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.CustomFormats;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.DecisionEngineTests.RssSync
{
    [TestFixture]
    public class HistorySpecificationFixture : CoreTest<HistorySpecification>
    {
        private RemoteGame _remoteGame;
        private QualityModel _upgradableQuality;
        private QualityModel _notUpgradableQuality;
        private PlatformRelease _platformRelease;
        private List<GameHistory> _history;

        [SetUp]
        public void Setup()
        {
            Mocker.Resolve<UpgradableSpecification>();

            CustomFormatsTestHelpers.GivenCustomFormats();

            _platformRelease = Builder<PlatformRelease>.CreateNew()
                .With(c => c.Id = 1)
                .With(c => c.VariantMonitoring = VariantMonitoring.BestOnly)
                .With(c => c.QualityProfile = new QualityProfile
                {
                    UpgradeAllowed = true,
                    Cutoff = Quality.Bluray1080p.Id,
                    FormatItems = CustomFormatsTestHelpers.GetSampleFormatItems("None"),
                    MinFormatScore = 0,
                    Items = Qualities.QualityFixture.GetDefaultQualities()
                })
                .Build();

            _remoteGame = new RemoteGame
            {
                PlatformRelease = _platformRelease,
                ParsedRelease = new ParsedGameRelease { Title = "Super Mario 64" },
                Quality = new QualityModel(Quality.DVD, new Revision(version: 2)),
                CustomFormats = new List<CustomFormat>()
            };

            _upgradableQuality = new QualityModel(Quality.SDTV, new Revision(version: 1));
            _notUpgradableQuality = new QualityModel(Quality.HDTV1080p, new Revision(version: 2));

            _history = new List<GameHistory>();

            Mocker.GetMock<IConfigService>()
                  .SetupGet(s => s.EnableCompletedDownloadHandling)
                  .Returns(true);

            Mocker.GetMock<ICustomFormatCalculationService>()
                  .Setup(x => x.ParseCustomFormat(It.IsAny<GameHistory>()))
                  .Returns(new List<CustomFormat>());

            Mocker.GetMock<IGameReleaseParser>()
                  .Setup(x => x.Parse(It.IsAny<string>()))
                  .Returns(new ParsedGameRelease { Title = "Super Mario 64" });

            Mocker.GetMock<IHistoryService>()
                  .Setup(s => s.FindByPlatformReleaseId(_platformRelease.Id))
                  .Returns(_history);
        }

        private void GivenMostRecent(string downloadId, QualityModel quality, DateTime date, GameHistoryEventType eventType)
        {
            _history.Add(new GameHistory
            {
                PlatformReleaseId = _platformRelease.Id,
                SourceTitle = "Super Mario 64 (USA)",
                DownloadId = downloadId,
                Quality = quality,
                Date = date,
                EventType = eventType
            });
        }

        private void GivenCdhDisabled()
        {
            Mocker.GetMock<IConfigService>()
                  .SetupGet(s => s.EnableCompletedDownloadHandling)
                  .Returns(false);
        }

        [Test]
        public void should_return_true_if_it_is_a_search()
        {
            GivenMostRecent("test", _notUpgradableQuality, DateTime.UtcNow, GameHistoryEventType.Grabbed);

            Subject.IsSatisfiedBy(_remoteGame, new ReleaseDecisionInformation(false, new GameSearchCriteria())).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_return_true_if_there_is_no_history()
        {
            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_return_true_if_latest_history_item_is_not_grabbed()
        {
            GivenMostRecent(string.Empty, _notUpgradableQuality, DateTime.UtcNow, GameHistoryEventType.DownloadFailed);

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_return_true_if_latest_history_item_is_older_than_twelve_hours()
        {
            GivenMostRecent(string.Empty, _notUpgradableQuality, DateTime.UtcNow.AddHours(-12).AddMilliseconds(-1), GameHistoryEventType.Grabbed);

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_be_upgradable_if_recent_grab_is_upgradable()
        {
            GivenMostRecent(string.Empty, _upgradableQuality, DateTime.UtcNow, GameHistoryEventType.Grabbed);

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_not_be_upgradable_if_recent_grab_is_better()
        {
            GivenMostRecent(string.Empty, _notUpgradableQuality, DateTime.UtcNow, GameHistoryEventType.Grabbed);

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeFalse();
        }

        [Test]
        public void should_not_be_upgradable_if_recent_grab_is_of_same_quality()
        {
            GivenMostRecent(string.Empty, new QualityModel(Quality.DVD, new Revision(version: 2)), DateTime.UtcNow, GameHistoryEventType.Grabbed);

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeFalse();
        }

        [Test]
        public void should_not_be_upgradable_if_cutoff_already_met()
        {
            _platformRelease.QualityProfile.Value.Cutoff = Quality.WEBDL1080p.Id;
            _remoteGame.Quality = new QualityModel(Quality.Bluray1080p, new Revision(version: 1));

            GivenMostRecent(string.Empty, new QualityModel(Quality.WEBDL1080p, new Revision(version: 1)), DateTime.UtcNow, GameHistoryEventType.Grabbed);

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeFalse();
        }

        [Test]
        public void should_return_false_if_older_grab_is_better_and_cdh_is_disabled()
        {
            GivenCdhDisabled();
            GivenMostRecent("test", _notUpgradableQuality, DateTime.UtcNow.AddDays(-100), GameHistoryEventType.Grabbed);

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeFalse();
        }

        [Test]
        public void should_return_true_if_older_grab_is_upgradable_and_cdh_is_disabled()
        {
            GivenCdhDisabled();
            GivenMostRecent("test", _upgradableQuality, DateTime.UtcNow.AddDays(-100), GameHistoryEventType.Grabbed);

            Subject.IsSatisfiedBy(_remoteGame, new()).Accepted.Should().BeTrue();
        }
    }
}
