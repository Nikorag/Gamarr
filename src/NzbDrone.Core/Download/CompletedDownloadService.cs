using System.IO;
using System.Linq;
using NLog;
using NzbDrone.Common.EnvironmentInfo;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.Games.Import;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Download
{
    // Decides whether a finished download is ready to import, and imports it (extraction, validation,
    // multi-disc handling, checksums and organising are done by the game import service).
    public interface ICompletedDownloadService
    {
        void Check(TrackedDownload trackedDownload);
        void Import(TrackedDownload trackedDownload);
    }

    public class CompletedDownloadService : ICompletedDownloadService
    {
        private readonly IEventAggregator _eventAggregator;
        private readonly IConfigService _configService;
        private readonly IProvideImportItemService _provideImportItemService;
        private readonly IGameImportService _importService;
        private readonly IFailedDownloadService _failedDownloadService;
        private readonly Logger _logger;

        public CompletedDownloadService(IEventAggregator eventAggregator,
                                        IProvideImportItemService provideImportItemService,
                                        IGameImportService importService,
                                        IConfigService configService,
                                        IFailedDownloadService failedDownloadService,
                                        Logger logger)
        {
            _eventAggregator = eventAggregator;
            _configService = configService;
            _provideImportItemService = provideImportItemService;
            _importService = importService;
            _failedDownloadService = failedDownloadService;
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

            // Only Gamarr's own category: never another application's download, even when the client lists it.
            if (!grabbed && !trackedDownload.DownloadItem.IsInGamarrCategory)
            {
                trackedDownload.Warn("Download wasn't grabbed by Gamarr and isn't in Gamarr's download client category, skipping.");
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

        public void Import(TrackedDownload trackedDownload)
        {
            var remoteGame = trackedDownload.RemoteGame;
            var outputPath = trackedDownload.ImportItem.OutputPath.FullPath;

            trackedDownload.State = TrackedDownloadState.Importing;

            var result = _importService.Import(new ImportRequest
            {
                SourcePath = outputPath,
                PlatformRelease = remoteGame.PlatformRelease,
                Game = remoteGame.Game,
                RemoteGame = remoteGame,
                DownloadItem = trackedDownload.ImportItem,
                DownloadId = trackedDownload.DownloadItem.DownloadId,
                Transfer = ImportTransfer.Auto
            });

            // An infected download fails: it is blocklisted and, with automatic redownload on, another is searched for.
            if (result.Infected.Any())
            {
                trackedDownload.Warn(new TrackedDownloadStatusMessage(trackedDownload.DownloadItem.Title, result.Problems));

                var found = string.Join(", ", result.Infected.Select(f => $"{f.Detail} in {Path.GetFileName(f.Path)}"));

                if (!_failedDownloadService.MarkAsFailed(trackedDownload, $"Virus found: {found}"))
                {
                    SetStateToImportBlocked(trackedDownload);
                }

                return;
            }

            if (result.Imported.Empty())
            {
                trackedDownload.Warn(new TrackedDownloadStatusMessage(trackedDownload.DownloadItem.Title, result.Problems));
                SetStateToImportBlocked(trackedDownload);

                return;
            }

            // Copies that could not be imported stay visible on the queue item until it is removed.
            if (result.Problems.Any())
            {
                trackedDownload.Warn(new TrackedDownloadStatusMessage(trackedDownload.DownloadItem.Title, result.Problems));
            }

            trackedDownload.State = TrackedDownloadState.Imported;

            _eventAggregator.PublishEvent(new DownloadImportedEvent
            {
                Game = remoteGame.Game,
                PlatformRelease = remoteGame.PlatformRelease,
                ImportedFiles = result.Imported,
                DownloadClientInfo = trackedDownload.DownloadItem.DownloadClientInfo,
                DownloadId = trackedDownload.DownloadItem.DownloadId,
                SourceTitle = trackedDownload.DownloadItem.Title
            });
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
