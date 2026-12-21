using NLog;
using NzbDrone.Common.EnvironmentInfo;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Download
{
    // Decides whether a finished download is ready to import. Importing the files (extraction, checksums,
    // multi-disc handling, organising) is milestone 1D; until then a ready download waits as ImportPending.
    public interface ICompletedDownloadService
    {
        void Check(TrackedDownload trackedDownload);
    }

    public class CompletedDownloadService : ICompletedDownloadService
    {
        private readonly IEventAggregator _eventAggregator;
        private readonly IConfigService _configService;
        private readonly IProvideImportItemService _provideImportItemService;
        private readonly Logger _logger;

        public CompletedDownloadService(IEventAggregator eventAggregator,
                                        IProvideImportItemService provideImportItemService,
                                        IConfigService configService,
                                        Logger logger)
        {
            _eventAggregator = eventAggregator;
            _configService = configService;
            _provideImportItemService = provideImportItemService;
            _logger = logger;
        }

        public void Check(TrackedDownload trackedDownload)
        {
            if (trackedDownload.DownloadItem.Status != DownloadItemStatus.Completed)
            {
                return;
            }

            SetImportItem(trackedDownload);

            // Only process tracked downloads that are still downloading or have been blocked for importing due to an issue with matching
            if (trackedDownload.State != TrackedDownloadState.Downloading && trackedDownload.State != TrackedDownloadState.ImportBlocked)
            {
                return;
            }

            var grabbed = trackedDownload.RemoteGame?.GameRequested == true;

            if (!grabbed && trackedDownload.DownloadItem.Category.IsNullOrWhiteSpace())
            {
                trackedDownload.Warn("Download wasn't grabbed by Gamarr and not in a category, Skipping.");
                return;
            }

            if (!ValidatePath(trackedDownload))
            {
                return;
            }

            var remoteGame = trackedDownload.RemoteGame;

            if (remoteGame?.PlatformRelease == null)
            {
                trackedDownload.Warn("This download doesn't match a game in the library; automatic import is not possible.");
                SetStateToImportBlocked(trackedDownload);

                return;
            }

            // A download Gamarr did not grab is only imported automatically when its title matches with confidence.
            if (!grabbed && (remoteGame.Match?.IsMatch != true || remoteGame.MatchConfidence < _configService.MatchConfidenceThreshold))
            {
                trackedDownload.Warn("Gamarr didn't grab this download and its title doesn't match a game with enough confidence; import it manually.");
                SetStateToImportBlocked(trackedDownload);

                return;
            }

            _logger.Debug("{0} is ready to import for {1}", trackedDownload.DownloadItem.Title, remoteGame.PlatformRelease);

            trackedDownload.ClearWarnings();
            trackedDownload.State = TrackedDownloadState.ImportPending;
        }

        private void SetStateToImportBlocked(TrackedDownload trackedDownload)
        {
            trackedDownload.State = TrackedDownloadState.ImportBlocked;

            if (!trackedDownload.HasNotifiedManualInteractionRequired)
            {
                trackedDownload.HasNotifiedManualInteractionRequired = true;

                _eventAggregator.PublishEvent(new ManualInteractionRequiredEvent(trackedDownload));
            }
        }

        private void SetImportItem(TrackedDownload trackedDownload)
        {
            trackedDownload.ImportItem = _provideImportItemService.ProvideImportItem(trackedDownload.DownloadItem, trackedDownload.ImportItem);
        }

        private bool ValidatePath(TrackedDownload trackedDownload)
        {
            var downloadItemOutputPath = trackedDownload.ImportItem.OutputPath;

            if (downloadItemOutputPath.IsEmpty)
            {
                trackedDownload.Warn("Download doesn't contain intermediate path, Skipping.");
                return false;
            }

            if ((OsInfo.IsWindows && !downloadItemOutputPath.IsWindowsPath) ||
                (OsInfo.IsNotWindows && !downloadItemOutputPath.IsUnixPath))
            {
                trackedDownload.Warn("[{0}] is not a valid local path. You may need a Remote Path Mapping. Check the download troubleshooting entry on the wiki for details.", downloadItemOutputPath);
                return false;
            }

            return true;
        }
    }
}
