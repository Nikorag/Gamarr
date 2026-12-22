using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Download;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Import;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.VirusScanning;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.Download.CompletedDownloadServiceTests
{
    [TestFixture]
    public class ImportFixture : CoreTest<CompletedDownloadService>
    {
        private TrackedDownload _trackedDownload;
        private ImportResult _result;

        [SetUp]
        public void Setup()
        {
            var item = new DownloadClientItem
            {
                Status = DownloadItemStatus.Completed,
                OutputPath = new OsPath(@"C:\DropFolder\MyDownload".AsOsAgnostic()),
                Title = "Super Mario 64 (USA) [N64]",
                DownloadId = "abc",
                DownloadClientInfo = new DownloadClientItemClientInfo { Id = 1, Name = "qBittorrent" }
            };

            _trackedDownload = new TrackedDownload
            {
                State = TrackedDownloadState.ImportPending,
                DownloadItem = item,
                ImportItem = item,
                RemoteGame = new RemoteGame
                {
                    Game = new Game { Id = 1 },
                    PlatformRelease = new PlatformRelease { Id = 10, GameId = 1, PlatformId = "n64" },
                    GameRequested = true
                }
            };

            _result = new ImportResult();

            Mocker.GetMock<IGameImportService>()
                  .Setup(s => s.Import(It.IsAny<ImportRequest>()))
                  .Returns(() => _result);
        }

        private void GivenInfected()
        {
            _result.Infected.Add(new VirusScanFinding { Path = "/downloads/MyDownload/Super Mario 64 (USA).z64", Detail = "Win.Test.EICAR_HDB-1" });
            _result.Problems.Add("Super Mario 64 (USA).z64: virus found (Win.Test.EICAR_HDB-1)");
        }

        [Test]
        public void should_fail_an_infected_download_with_the_threat_as_the_reason()
        {
            GivenInfected();
            Mocker.GetMock<IFailedDownloadService>().Setup(s => s.MarkAsFailed(_trackedDownload, It.IsAny<string>())).Returns(true);

            Subject.Import(_trackedDownload);

            Mocker.GetMock<IFailedDownloadService>()
                  .Verify(s => s.MarkAsFailed(_trackedDownload, "Virus found: Win.Test.EICAR_HDB-1 in Super Mario 64 (USA).z64"), Times.Once());
            _trackedDownload.StatusMessages.Should().ContainSingle();
            Mocker.GetMock<IEventAggregator>().Verify(s => s.PublishEvent(It.IsAny<DownloadImportedEvent>()), Times.Never());
        }

        [Test]
        public void should_block_an_infected_download_gamarr_did_not_grab()
        {
            GivenInfected();
            Mocker.GetMock<IFailedDownloadService>().Setup(s => s.MarkAsFailed(_trackedDownload, It.IsAny<string>())).Returns(false);

            Subject.Import(_trackedDownload);

            _trackedDownload.State.Should().Be(TrackedDownloadState.ImportBlocked);
        }

        [Test]
        public void should_block_and_retry_a_download_that_could_not_be_scanned()
        {
            _result.Problems.Add("Super Mario 64 (USA).z64: couldn't be scanned for viruses (clamd unreachable)");

            Subject.Import(_trackedDownload);

            _trackedDownload.State.Should().Be(TrackedDownloadState.ImportBlocked);
            Mocker.GetMock<IFailedDownloadService>().Verify(s => s.MarkAsFailed(It.IsAny<TrackedDownload>(), It.IsAny<string>()), Times.Never());
        }
    }
}
