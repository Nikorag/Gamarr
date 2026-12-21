using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FizzWare.NBuilder;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.Download;
using NzbDrone.Core.Download.Clients;
using NzbDrone.Core.Download.Pending;
using NzbDrone.Core.Exceptions;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.Download.DownloadApprovedReportsTests
{
    [TestFixture]
    public class DownloadApprovedFixture : CoreTest<ProcessDownloadDecisions>
    {
        [SetUp]
        public void SetUp()
        {
            Mocker.GetMock<IPrioritizeDownloadDecision>()
                .Setup(v => v.PrioritizeDecisions(It.IsAny<List<DownloadDecision>>()))
                .Returns<List<DownloadDecision>>(v => v);
        }

        private PlatformRelease GetPlatformRelease(int id)
        {
            return Builder<PlatformRelease>.CreateNew()
                            .With(e => e.Id = id)
                            .With(e => e.GameId = id)
                            .With(e => e.VariantMonitoring = VariantMonitoring.BestOnly)
                            .With(e => e.QualityProfile = new QualityProfile { Items = Qualities.QualityFixture.GetDefaultQualities() })
                            .Build();
        }

        private RemoteGame GetRemoteGame(List<PlatformRelease> platformReleases, QualityModel quality, DownloadProtocol downloadProtocol = DownloadProtocol.Usenet)
        {
            var remoteGame = new RemoteGame();
            remoteGame.ParsedRelease = new ParsedGameRelease { Title = "Super Mario 64" };
            remoteGame.Quality = quality;

            remoteGame.Release = new ReleaseInfo();
            remoteGame.Release.DownloadProtocol = downloadProtocol;
            remoteGame.Release.PublishDate = DateTime.UtcNow;

            remoteGame.PlatformRelease = platformReleases.First();
            remoteGame.Game = new Game { Id = remoteGame.PlatformRelease.GameId };

            return remoteGame;
        }

        [Test]
        public async Task should_download_report_if_platform_release_was_not_already_downloaded()
        {
            var platformReleases = new List<PlatformRelease> { GetPlatformRelease(1) };
            var remoteGame = GetRemoteGame(platformReleases, new QualityModel(Quality.HDTV720p));

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame));

            await Subject.ProcessDecisions(decisions);
            Mocker.GetMock<IDownloadService>().Verify(v => v.DownloadReport(It.IsAny<RemoteGame>(), null), Times.Once());
        }

        [Test]
        public async Task should_only_download_platform_release_once()
        {
            var platformReleases = new List<PlatformRelease> { GetPlatformRelease(1) };
            var remoteGame = GetRemoteGame(platformReleases, new QualityModel(Quality.HDTV720p));

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame));
            decisions.Add(new DownloadDecision(remoteGame));

            await Subject.ProcessDecisions(decisions);
            Mocker.GetMock<IDownloadService>().Verify(v => v.DownloadReport(It.IsAny<RemoteGame>(), null), Times.Once());
        }

        [Test]
        public async Task should_not_download_if_any_platform_release_was_already_downloaded()
        {
            var remoteGame1 = GetRemoteGame(
                                                    new List<PlatformRelease> { GetPlatformRelease(1) },
                                                    new QualityModel(Quality.HDTV720p));

            var remoteGame2 = GetRemoteGame(
                                                    new List<PlatformRelease> { GetPlatformRelease(1), GetPlatformRelease(2) },
                                                    new QualityModel(Quality.HDTV720p));

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            await Subject.ProcessDecisions(decisions);
            Mocker.GetMock<IDownloadService>().Verify(v => v.DownloadReport(It.IsAny<RemoteGame>(), null), Times.Once());
        }

        [Test]
        public async Task should_return_downloaded_reports()
        {
            var platformReleases = new List<PlatformRelease> { GetPlatformRelease(1) };
            var remoteGame = GetRemoteGame(platformReleases, new QualityModel(Quality.HDTV720p));

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame));

            var result = await Subject.ProcessDecisions(decisions);

            result.Grabbed.Should().HaveCount(1);
        }

        [Test]
        public async Task should_return_all_downloaded_reports()
        {
            var remoteGame1 = GetRemoteGame(
                                                    new List<PlatformRelease> { GetPlatformRelease(1) },
                                                    new QualityModel(Quality.HDTV720p));

            var remoteGame2 = GetRemoteGame(
                                                    new List<PlatformRelease> { GetPlatformRelease(2) },
                                                    new QualityModel(Quality.HDTV720p));

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));

            var result = await Subject.ProcessDecisions(decisions);

            result.Grabbed.Should().HaveCount(2);
        }

        [Test]
        public async Task should_only_return_downloaded_reports()
        {
            var remoteGame1 = GetRemoteGame(
                                                    new List<PlatformRelease> { GetPlatformRelease(1) },
                                                    new QualityModel(Quality.HDTV720p));

            var remoteGame2 = GetRemoteGame(
                                                    new List<PlatformRelease> { GetPlatformRelease(2) },
                                                    new QualityModel(Quality.HDTV720p));

            var remoteGame3 = GetRemoteGame(
                                                    new List<PlatformRelease> { GetPlatformRelease(2) },
                                                    new QualityModel(Quality.HDTV720p));

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame1));
            decisions.Add(new DownloadDecision(remoteGame2));
            decisions.Add(new DownloadDecision(remoteGame3));

            var result = await Subject.ProcessDecisions(decisions);

            result.Grabbed.Should().HaveCount(2);
        }

        [Test]
        public async Task should_not_add_to_downloaded_list_when_download_fails()
        {
            var platformReleases = new List<PlatformRelease> { GetPlatformRelease(1) };
            var remoteGame = GetRemoteGame(platformReleases, new QualityModel(Quality.HDTV720p));

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame));

            Mocker.GetMock<IDownloadService>().Setup(s => s.DownloadReport(It.IsAny<RemoteGame>(), null)).Throws(new Exception());

            var result = await Subject.ProcessDecisions(decisions);

            result.Grabbed.Should().BeEmpty();

            ExceptionVerification.ExpectedWarns(1);
        }

        [Test]
        public void should_return_an_empty_list_when_none_are_approved()
        {
            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(null, new DownloadRejection(DownloadRejectionReason.Unknown, "Failure!")));
            decisions.Add(new DownloadDecision(null, new DownloadRejection(DownloadRejectionReason.Unknown, "Failure!")));

            Subject.GetQualifiedReports(decisions).Should().BeEmpty();
        }

        [Test]
        public async Task should_not_grab_if_pending()
        {
            var platformReleases = new List<PlatformRelease> { GetPlatformRelease(1) };
            var remoteGame = GetRemoteGame(platformReleases, new QualityModel(Quality.HDTV720p));

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame, new DownloadRejection(DownloadRejectionReason.Unknown, "Failure!", RejectionType.Temporary)));

            await Subject.ProcessDecisions(decisions);
            Mocker.GetMock<IDownloadService>().Verify(v => v.DownloadReport(It.IsAny<RemoteGame>(), null), Times.Never());
        }

        [Test]
        public async Task should_not_add_to_pending_if_platform_release_was_grabbed()
        {
            var platformReleases = new List<PlatformRelease> { GetPlatformRelease(1) };
            var remoteGame = GetRemoteGame(platformReleases, new QualityModel(Quality.HDTV720p));

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame));
            decisions.Add(new DownloadDecision(remoteGame, new DownloadRejection(DownloadRejectionReason.Unknown, "Failure!", RejectionType.Temporary)));

            await Subject.ProcessDecisions(decisions);
            Mocker.GetMock<IPendingReleaseService>().Verify(v => v.AddMany(It.IsAny<List<Tuple<DownloadDecision, PendingReleaseReason>>>()), Times.Never());
        }

        [Test]
        public async Task should_add_to_pending_even_if_already_added_to_pending()
        {
            var platformReleases = new List<PlatformRelease> { GetPlatformRelease(1) };
            var remoteGame = GetRemoteGame(platformReleases, new QualityModel(Quality.HDTV720p));

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame, new DownloadRejection(DownloadRejectionReason.Unknown, "Failure!", RejectionType.Temporary)));
            decisions.Add(new DownloadDecision(remoteGame, new DownloadRejection(DownloadRejectionReason.Unknown, "Failure!", RejectionType.Temporary)));

            await Subject.ProcessDecisions(decisions);
            Mocker.GetMock<IPendingReleaseService>().Verify(v => v.AddMany(It.IsAny<List<Tuple<DownloadDecision, PendingReleaseReason>>>()), Times.Once());
        }

        [Test]
        public async Task should_add_to_failed_if_already_failed_for_that_protocol()
        {
            var platformReleases = new List<PlatformRelease> { GetPlatformRelease(1) };
            var remoteGame = GetRemoteGame(platformReleases, new QualityModel(Quality.HDTV720p));

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame));
            decisions.Add(new DownloadDecision(remoteGame));

            Mocker.GetMock<IDownloadService>().Setup(s => s.DownloadReport(It.IsAny<RemoteGame>(), null))
                  .Throws(new DownloadClientUnavailableException("Download client failed"));

            await Subject.ProcessDecisions(decisions);
            Mocker.GetMock<IDownloadService>().Verify(v => v.DownloadReport(It.IsAny<RemoteGame>(), null), Times.Once());
        }

        [Test]
        public async Task should_not_add_to_failed_if_failed_for_a_different_protocol()
        {
            var platformReleases = new List<PlatformRelease> { GetPlatformRelease(1) };
            var remoteGame = GetRemoteGame(platformReleases, new QualityModel(Quality.HDTV720p), DownloadProtocol.Usenet);
            var remoteGame2 = GetRemoteGame(platformReleases, new QualityModel(Quality.HDTV720p), DownloadProtocol.Torrent);

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame));
            decisions.Add(new DownloadDecision(remoteGame2));

            Mocker.GetMock<IDownloadService>().Setup(s => s.DownloadReport(It.Is<RemoteGame>(r => r.Release.DownloadProtocol == DownloadProtocol.Usenet), null))
                  .Throws(new DownloadClientUnavailableException("Download client failed"));

            await Subject.ProcessDecisions(decisions);
            Mocker.GetMock<IDownloadService>().Verify(v => v.DownloadReport(It.Is<RemoteGame>(r => r.Release.DownloadProtocol == DownloadProtocol.Usenet), null), Times.Once());
            Mocker.GetMock<IDownloadService>().Verify(v => v.DownloadReport(It.Is<RemoteGame>(r => r.Release.DownloadProtocol == DownloadProtocol.Torrent), null), Times.Once());
        }

        [Test]
        public async Task should_add_to_rejected_if_release_unavailable_on_indexer()
        {
            var platformReleases = new List<PlatformRelease> { GetPlatformRelease(1) };
            var remoteGame = GetRemoteGame(platformReleases, new QualityModel(Quality.HDTV720p));

            var decisions = new List<DownloadDecision>();
            decisions.Add(new DownloadDecision(remoteGame));

            Mocker.GetMock<IDownloadService>()
                  .Setup(s => s.DownloadReport(It.IsAny<RemoteGame>(), null))
                  .Throws(new ReleaseUnavailableException(remoteGame.Release, "That 404 Error is not just a Quirk"));

            var result = await Subject.ProcessDecisions(decisions);

            result.Grabbed.Should().BeEmpty();
            result.Rejected.Should().NotBeEmpty();

            ExceptionVerification.ExpectedWarns(1);
        }
    }
}
