using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.Download;
using NzbDrone.Core.Download.Pending;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Test.GamesTests.Components;

namespace NzbDrone.Core.Test.Download.Pending.PendingReleaseServiceTests
{
    [TestFixture]
    public class PendingReleaseServiceFixture : CoreTest<PendingReleaseService>
    {
        private Game _game;
        private PlatformRelease _platformRelease;
        private List<PendingRelease> _pending;
        private ReleaseInfo _release;
        private DateTime _publishDate;

        [SetUp]
        public void Setup()
        {
            Mocker.UseInMemoryComponents();
            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());
            Mocker.SetConstant<IGameReleaseParser>(new GameReleaseParser(Mocker.Resolve<PlatformRegistry>()));

            Mocker.GetMock<ICustomFormatCalculationService>()
                  .Setup(s => s.ParseCustomFormat(It.IsAny<RemoteGame>(), It.IsAny<long>()))
                  .Returns(new List<CustomFormat>());

            Mocker.SetConstant<IRemoteGameBuilder>(Mocker.Resolve<RemoteGameBuilder>());

            _game = new Game { Id = 1, Title = "Super Mario 64" };
            _platformRelease = new PlatformRelease
            {
                Id = 10,
                GameId = 1,
                PlatformId = "n64",
                VariantMonitoring = VariantMonitoring.BestOnly,
                QualityProfile = new LazyLoaded<QualityProfile>(new QualityProfile
                {
                    Items = Qualities.QualityFixture.GetDefaultQualities(Quality.Unverified, Quality.Scene, Quality.NoIntro)
                })
            };

            _publishDate = DateTime.UtcNow.AddHours(-1);
            _release = new ReleaseInfo
            {
                Title = "Super Mario 64 (USA) [N64]",
                Indexer = "Test Indexer",
                PublishDate = _publishDate,
                DownloadProtocol = DownloadProtocol.Usenet
            };

            _pending = new List<PendingRelease>();

            Mocker.GetMock<IPendingReleaseRepository>()
                  .Setup(s => s.AllByPlatformReleaseId(_platformRelease.Id))
                  .Returns(() => _pending.ToList());

            Mocker.GetMock<IPendingReleaseRepository>()
                  .Setup(s => s.All())
                  .Returns(() => _pending);

            Mocker.GetMock<IPendingReleaseRepository>()
                  .Setup(s => s.Insert(It.IsAny<PendingRelease>()))
                  .Returns<PendingRelease>(p =>
                  {
                      p.Id = _pending.Count + 1;
                      _pending.Add(p);
                      return p;
                  });

            Mocker.GetMock<IPlatformReleaseService>()
                  .Setup(s => s.Get(It.IsAny<IEnumerable<int>>()))
                  .Returns(new List<PlatformRelease> { _platformRelease });

            Mocker.GetMock<IGameService>()
                  .Setup(s => s.GetGames(It.IsAny<IEnumerable<int>>()))
                  .Returns(new List<Game> { _game });
        }

        private DownloadDecision GivenDecision(ReleaseInfo release, Quality quality, bool matchOverridden = false)
        {
            var remoteGame = new RemoteGame
            {
                Game = _game,
                PlatformRelease = _platformRelease,
                Release = release,
                ParsedRelease = new ParsedGameRelease { Title = "Super Mario 64" },
                Quality = new QualityModel(quality),
                ReleaseSource = ReleaseSourceType.Rss,
                MatchOverridden = matchOverridden
            };

            return new DownloadDecision(remoteGame);
        }

        private void GivenPending(ReleaseInfo release, PendingReleaseReason reason = PendingReleaseReason.Delay)
        {
            _pending.Add(new PendingRelease
            {
                Id = _pending.Count + 1,
                GameId = _game.Id,
                PlatformReleaseId = _platformRelease.Id,
                Title = release.Title,
                Release = release,
                Added = DateTime.UtcNow,
                Reason = reason,
                AdditionalInfo = new PendingReleaseAdditionalInfo { ReleaseSource = ReleaseSourceType.Rss }
            });
        }

        private ReleaseInfo CopyOfRelease()
        {
            return new ReleaseInfo
            {
                Title = _release.Title,
                Indexer = _release.Indexer,
                PublishDate = _release.PublishDate,
                DownloadProtocol = _release.DownloadProtocol
            };
        }

        [Test]
        public void should_add_new_pending_release()
        {
            Subject.Add(GivenDecision(_release, Quality.NoIntro, true), PendingReleaseReason.Delay);

            Mocker.GetMock<IPendingReleaseRepository>()
                  .Verify(v => v.Insert(It.Is<PendingRelease>(p =>
                      p.GameId == _game.Id &&
                      p.PlatformReleaseId == _platformRelease.Id &&
                      p.Title == _release.Title &&
                      p.Reason == PendingReleaseReason.Delay &&
                      p.AdditionalInfo.MatchOverridden &&
                      p.AdditionalInfo.ReleaseSource == ReleaseSourceType.Rss)),
                Times.Once());
        }

        [Test]
        public void should_not_add_release_that_is_already_pending()
        {
            GivenPending(CopyOfRelease());

            Subject.Add(GivenDecision(_release, Quality.NoIntro), PendingReleaseReason.Delay);

            Mocker.GetMock<IPendingReleaseRepository>()
                  .Verify(v => v.Insert(It.IsAny<PendingRelease>()), Times.Never());
        }

        [Test]
        public void should_change_reason_of_release_that_is_already_pending()
        {
            GivenPending(CopyOfRelease(), PendingReleaseReason.Delay);

            Subject.Add(GivenDecision(_release, Quality.NoIntro), PendingReleaseReason.DownloadClientUnavailable);

            Mocker.GetMock<IPendingReleaseRepository>()
                  .Verify(v => v.Insert(It.IsAny<PendingRelease>()), Times.Never());

            Mocker.GetMock<IPendingReleaseRepository>()
                  .Verify(v => v.Update(It.Is<PendingRelease>(p => p.Reason == PendingReleaseReason.DownloadClientUnavailable)), Times.Once());
        }

        [Test]
        public void should_not_change_reason_of_release_pending_because_download_client_was_unavailable()
        {
            GivenPending(CopyOfRelease(), PendingReleaseReason.DownloadClientUnavailable);

            Subject.Add(GivenDecision(_release, Quality.NoIntro), PendingReleaseReason.Delay);

            Mocker.GetMock<IPendingReleaseRepository>()
                  .Verify(v => v.Update(It.IsAny<PendingRelease>()), Times.Never());
        }

        [Test]
        public void should_add_release_from_another_indexer()
        {
            GivenPending(CopyOfRelease());

            var release = CopyOfRelease();
            release.Indexer = "Other Indexer";

            Subject.Add(GivenDecision(release, Quality.NoIntro), PendingReleaseReason.Delay);

            Mocker.GetMock<IPendingReleaseRepository>()
                  .Verify(v => v.Insert(It.IsAny<PendingRelease>()), Times.Once());
        }

        [Test]
        public void should_remove_pending_release_of_same_or_lower_quality_when_grabbed()
        {
            GivenPending(CopyOfRelease());

            Subject.Handle(new GameGrabbedEvent(GivenDecision(_release, Quality.NoIntro).RemoteGame));

            Mocker.GetMock<IPendingReleaseRepository>()
                  .Verify(v => v.Delete(It.Is<PendingRelease>(p => p.Id == 1)), Times.Once());
        }

        [Test]
        public void should_not_remove_pending_release_of_higher_quality_when_grabbed()
        {
            GivenPending(CopyOfRelease());

            // The pending release is parsed as No-Intro (no flags, DAT naming); the grabbed one is lower.
            var grabbedRelease = new ReleaseInfo { Title = "Super.Mario.64.N64-GROUP", Indexer = "Test Indexer", PublishDate = _publishDate };

            Subject.Handle(new GameGrabbedEvent(GivenDecision(grabbedRelease, Quality.Unverified).RemoteGame));

            Mocker.GetMock<IPendingReleaseRepository>()
                  .Verify(v => v.Delete(It.IsAny<PendingRelease>()), Times.Never());
        }

        [Test]
        public void should_remove_pending_release_when_it_is_rejected_in_rss_sync()
        {
            GivenPending(CopyOfRelease());

            var rejected = new DownloadDecision(GivenDecision(_release, Quality.NoIntro).RemoteGame, new DownloadRejection(DownloadRejectionReason.Unknown, "Rejected"));

            Subject.Handle(new RssSyncCompleteEvent(new ProcessedDecisions(new List<DownloadDecision>(), new List<DownloadDecision>(), new List<DownloadDecision> { rejected })));

            Mocker.GetMock<IPendingReleaseRepository>()
                  .Verify(v => v.Delete(It.Is<PendingRelease>(p => p.Id == 1)), Times.Once());
        }

        [Test]
        public void should_get_pending_remote_games_for_platform_release()
        {
            GivenPending(CopyOfRelease());

            var remoteGames = Subject.GetPendingRemoteGames(_platformRelease.Id);

            remoteGames.Should().HaveCount(1);
            remoteGames.First().PlatformRelease.Should().Be(_platformRelease);
            remoteGames.First().Game.Should().Be(_game);
        }

        [Test]
        public void should_delete_pending_releases_when_platform_release_is_deleted()
        {
            Subject.Handle(new PlatformReleaseDeletedEvent(_platformRelease, false));

            Mocker.GetMock<IPendingReleaseRepository>()
                  .Verify(v => v.DeleteByPlatformReleaseIds(It.Is<List<int>>(l => l.Single() == _platformRelease.Id)), Times.Once());
        }
    }
}
