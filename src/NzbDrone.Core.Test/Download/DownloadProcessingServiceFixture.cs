using System.Collections.Generic;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Download;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.Download
{
    [TestFixture]
    public class DownloadProcessingServiceFixture : CoreTest<DownloadProcessingService>
    {
        private TrackedDownload GivenImported(bool grabbedByGamarr)
        {
            return new TrackedDownload
            {
                State = TrackedDownloadState.Imported,
                DownloadItem = new DownloadClientItem
                {
                    Title = "Super Mario 64 (USA)",
                    CanBeRemoved = true,
                    Category = "gamarr",
                    DownloadClientInfo = new DownloadClientItemClientInfo { Id = 1, Category = "gamarr", RemoveCompletedDownloads = true }
                },
                RemoteGame = new RemoteGame { GameRequested = grabbedByGamarr }
            };
        }

        private void GivenTrackedDownloads(params TrackedDownload[] downloads)
        {
            Mocker.GetMock<ITrackedDownloadService>().Setup(s => s.GetTrackedDownloads()).Returns(new List<TrackedDownload>(downloads));
        }

        [Test]
        public void should_offer_to_remove_an_imported_download_gamarr_grabbed()
        {
            var download = GivenImported(true);
            GivenTrackedDownloads(download);

            Subject.Execute(new ProcessMonitoredDownloadsCommand());

            Mocker.GetMock<IEventAggregator>().Verify(s => s.PublishEvent(It.Is<DownloadCanBeRemovedEvent>(e => e.TrackedDownload == download)), Times.Once());
        }

        [Test]
        public void should_never_remove_a_download_gamarr_did_not_grab()
        {
            // Imported automatically from Gamarr's category, but someone else put it there.
            GivenTrackedDownloads(GivenImported(false));

            Subject.Execute(new ProcessMonitoredDownloadsCommand());

            Mocker.GetMock<IEventAggregator>().Verify(s => s.PublishEvent(It.IsAny<DownloadCanBeRemovedEvent>()), Times.Never());
        }
    }
}
