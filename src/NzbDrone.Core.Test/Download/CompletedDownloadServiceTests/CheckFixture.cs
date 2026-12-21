using FizzWare.NBuilder;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Download;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.Download.CompletedDownloadServiceTests
{
    [TestFixture]
    public class CheckFixture : CoreTest<CompletedDownloadService>
    {
        private TrackedDownload _trackedDownload;

        [SetUp]
        public void Setup()
        {
            var completed = Builder<DownloadClientItem>.CreateNew()
                                                    .With(h => h.Status = DownloadItemStatus.Completed)
                                                    .With(h => h.OutputPath = new OsPath(@"C:\DropFolder\MyDownload".AsOsAgnostic()))
                                                    .With(h => h.Title = "Super Mario 64 (USA) [N64]")
                                                    .With(h => h.Category = "gamarr")
                                                    .With(h => h.DownloadClientInfo = new DownloadClientItemClientInfo { Id = 1, Name = "qBittorrent", Category = "gamarr" })
                                                    .Build();

            _trackedDownload = Builder<TrackedDownload>.CreateNew()
                    .With(c => c.State = TrackedDownloadState.Downloading)
                    .With(c => c.HasNotifiedManualInteractionRequired = false)
                    .With(c => c.DownloadItem = completed)
                    .With(c => c.RemoteGame = new RemoteGame
                    {
                        Game = new Game { Id = 1 },
                        PlatformRelease = new PlatformRelease { Id = 10, GameId = 1, PlatformId = "n64" },
                        GameRequested = true
                    })
                    .Build();

            Mocker.GetMock<IProvideImportItemService>()
                  .Setup(c => c.ProvideImportItem(It.IsAny<DownloadClientItem>(), It.IsAny<DownloadClientItem>()))
                  .Returns((DownloadClientItem item, DownloadClientItem previous) => item);

            Mocker.GetMock<IConfigService>()
                  .SetupGet(c => c.MatchConfidenceThreshold)
                  .Returns(80);
        }

        private void GivenNotGrabbed(int confidence)
        {
            _trackedDownload.RemoteGame.GameRequested = false;
            _trackedDownload.RemoteGame.Match = new GameReleaseMatch
            {
                PlatformRelease = _trackedDownload.RemoteGame.PlatformRelease,
                Game = _trackedDownload.RemoteGame.Game,
                Confidence = confidence
            };
        }

        private void AssertNotReadyToImport()
        {
            _trackedDownload.State.Should().NotBe(TrackedDownloadState.ImportPending);
        }

        [TestCase(DownloadItemStatus.Downloading)]
        [TestCase(DownloadItemStatus.Failed)]
        [TestCase(DownloadItemStatus.Queued)]
        [TestCase(DownloadItemStatus.Paused)]
        [TestCase(DownloadItemStatus.Warning)]
        public void should_not_process_if_download_status_isnt_completed(DownloadItemStatus status)
        {
            _trackedDownload.DownloadItem.Status = status;

            Subject.Check(_trackedDownload);

            _trackedDownload.State.Should().Be(TrackedDownloadState.Downloading);
        }

        [Test]
        public void should_be_import_pending_when_grabbed()
        {
            Subject.Check(_trackedDownload);

            _trackedDownload.State.Should().Be(TrackedDownloadState.ImportPending);
            _trackedDownload.Status.Should().Be(TrackedDownloadStatus.Ok);
        }

        [Test]
        public void should_be_import_pending_when_grabbed_even_without_category()
        {
            _trackedDownload.DownloadItem.Category = null;

            Subject.Check(_trackedDownload);

            _trackedDownload.State.Should().Be(TrackedDownloadState.ImportPending);
        }

        [Test]
        public void should_skip_a_download_in_another_applications_category()
        {
            // Gamarr's category left empty: the client lists every download, including Sonarr's.
            GivenNotGrabbed(100);
            _trackedDownload.DownloadItem.DownloadClientInfo.Category = null;
            _trackedDownload.DownloadItem.Category = "tv-sonarr";

            Subject.Check(_trackedDownload);

            AssertNotReadyToImport();
            _trackedDownload.State.Should().Be(TrackedDownloadState.Downloading);
            _trackedDownload.Status.Should().Be(TrackedDownloadStatus.Warning);
        }

        [Test]
        public void should_skip_a_download_whose_category_differs_from_gamarrs()
        {
            GivenNotGrabbed(100);
            _trackedDownload.DownloadItem.Category = "radarr";

            Subject.Check(_trackedDownload);

            AssertNotReadyToImport();
            _trackedDownload.Status.Should().Be(TrackedDownloadStatus.Warning);
        }

        [Test]
        public void should_warn_if_not_grabbed_and_no_category()
        {
            GivenNotGrabbed(100);
            _trackedDownload.DownloadItem.Category = null;

            Subject.Check(_trackedDownload);

            AssertNotReadyToImport();
            _trackedDownload.State.Should().Be(TrackedDownloadState.Downloading);
            _trackedDownload.Status.Should().Be(TrackedDownloadStatus.Warning);
        }

        [Test]
        public void should_warn_if_path_is_not_valid()
        {
            _trackedDownload.DownloadItem.OutputPath = new OsPath(@"Droned S01E01");

            Subject.Check(_trackedDownload);

            AssertNotReadyToImport();
            _trackedDownload.Status.Should().Be(TrackedDownloadStatus.Warning);
        }

        [Test]
        public void should_warn_if_output_path_is_empty()
        {
            _trackedDownload.DownloadItem.OutputPath = default(OsPath);

            Subject.Check(_trackedDownload);

            AssertNotReadyToImport();
            _trackedDownload.Status.Should().Be(TrackedDownloadStatus.Warning);
        }

        [Test]
        public void should_block_import_when_there_is_no_platform_release()
        {
            _trackedDownload.RemoteGame = null;

            Subject.Check(_trackedDownload);

            _trackedDownload.State.Should().Be(TrackedDownloadState.ImportBlocked);
            _trackedDownload.Status.Should().Be(TrackedDownloadStatus.Warning);
            _trackedDownload.HasNotifiedManualInteractionRequired.Should().BeTrue();

            Mocker.GetMock<IEventAggregator>()
                  .Verify(v => v.PublishEvent(It.IsAny<ManualInteractionRequiredEvent>()), Times.Once());
        }

        [Test]
        public void should_only_notify_manual_interaction_required_once()
        {
            _trackedDownload.RemoteGame = null;

            Subject.Check(_trackedDownload);
            Subject.Check(_trackedDownload);

            Mocker.GetMock<IEventAggregator>()
                  .Verify(v => v.PublishEvent(It.IsAny<ManualInteractionRequiredEvent>()), Times.Once());
        }

        [Test]
        public void should_block_import_when_not_grabbed_and_match_is_below_threshold()
        {
            GivenNotGrabbed(70);

            Subject.Check(_trackedDownload);

            _trackedDownload.State.Should().Be(TrackedDownloadState.ImportBlocked);
            _trackedDownload.Status.Should().Be(TrackedDownloadStatus.Warning);
        }

        [Test]
        public void should_block_import_when_not_grabbed_and_there_is_no_match()
        {
            _trackedDownload.RemoteGame.GameRequested = false;
            _trackedDownload.RemoteGame.Match = null;

            Subject.Check(_trackedDownload);

            _trackedDownload.State.Should().Be(TrackedDownloadState.ImportBlocked);
        }

        [Test]
        public void should_be_import_pending_when_not_grabbed_but_matched_with_confidence()
        {
            GivenNotGrabbed(90);

            Subject.Check(_trackedDownload);

            _trackedDownload.State.Should().Be(TrackedDownloadState.ImportPending);
        }

        [Test]
        public void should_recheck_import_blocked_download()
        {
            _trackedDownload.State = TrackedDownloadState.ImportBlocked;

            Subject.Check(_trackedDownload);

            _trackedDownload.State.Should().Be(TrackedDownloadState.ImportPending);
        }

        [TestCase(TrackedDownloadState.Imported)]
        [TestCase(TrackedDownloadState.Failed)]
        [TestCase(TrackedDownloadState.Ignored)]
        public void should_not_process_download_in_final_state(TrackedDownloadState state)
        {
            _trackedDownload.State = state;

            Subject.Check(_trackedDownload);

            _trackedDownload.State.Should().Be(state);
        }
    }
}
