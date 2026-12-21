using System;
using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Common.Cache;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Download.History;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.History;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.Download.TrackedDownloads
{
    public interface ITrackedDownloadService
    {
        TrackedDownload Find(string downloadId);
        void StopTracking(string downloadId);
        void StopTracking(List<string> downloadIds);
        TrackedDownload TrackDownload(DownloadClientDefinition downloadClient, DownloadClientItem downloadItem);
        List<TrackedDownload> GetTrackedDownloads();
        void UpdateTrackable(List<TrackedDownload> trackedDownloads);
    }

    // Follows the downloads in Gamarr's download client category. A download Gamarr grabbed is tied to its
    // platform release through the grab history. One it did not grab (added to the category by hand) is matched
    // from its title for display only, and is never treated as something Gamarr asked for.
    public class TrackedDownloadService : ITrackedDownloadService,
                                          IHandle<GameAddedEvent>,
                                          IHandle<PlatformReleaseAddedEvent>,
                                          IHandle<GameDeletedEvent>,
                                          IHandle<PlatformReleaseDeletedEvent>
    {
        private readonly IHistoryService _historyService;
        private readonly IEventAggregator _eventAggregator;
        private readonly IDownloadHistoryService _downloadHistoryService;
        private readonly IGameService _gameService;
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly IGameReleaseParser _releaseParser;
        private readonly IGameReleaseMatcher _matcher;
        private readonly IRemoteGameBuilder _remoteGameBuilder;
        private readonly Logger _logger;
        private readonly ICached<TrackedDownload> _cache;

        public TrackedDownloadService(ICacheManager cacheManager,
                                      IHistoryService historyService,
                                      IEventAggregator eventAggregator,
                                      IDownloadHistoryService downloadHistoryService,
                                      IGameService gameService,
                                      IPlatformReleaseService platformReleaseService,
                                      IGameReleaseParser releaseParser,
                                      IGameReleaseMatcher matcher,
                                      IRemoteGameBuilder remoteGameBuilder,
                                      Logger logger)
        {
            _historyService = historyService;
            _eventAggregator = eventAggregator;
            _downloadHistoryService = downloadHistoryService;
            _gameService = gameService;
            _platformReleaseService = platformReleaseService;
            _releaseParser = releaseParser;
            _matcher = matcher;
            _remoteGameBuilder = remoteGameBuilder;
            _cache = cacheManager.GetCache<TrackedDownload>(GetType());
            _logger = logger;
        }

        public TrackedDownload Find(string downloadId)
        {
            return _cache.Find(downloadId);
        }

        public void StopTracking(string downloadId)
        {
            var trackedDownload = _cache.Find(downloadId);

            _cache.Remove(downloadId);
            _eventAggregator.PublishEvent(new TrackedDownloadsRemovedEvent(new List<TrackedDownload> { trackedDownload }));
        }

        public void StopTracking(List<string> downloadIds)
        {
            var trackedDownloads = new List<TrackedDownload>();

            foreach (var downloadId in downloadIds)
            {
                var trackedDownload = _cache.Find(downloadId);
                _cache.Remove(downloadId);
                trackedDownloads.Add(trackedDownload);
            }

            _eventAggregator.PublishEvent(new TrackedDownloadsRemovedEvent(trackedDownloads));
        }

        public TrackedDownload TrackDownload(DownloadClientDefinition downloadClient, DownloadClientItem downloadItem)
        {
            var existingItem = Find(downloadItem.DownloadId);

            if (existingItem != null && existingItem.State != TrackedDownloadState.Downloading)
            {
                LogItemChange(existingItem, existingItem.DownloadItem, downloadItem);

                existingItem.DownloadItem = downloadItem;
                existingItem.IsTrackable = true;

                return existingItem;
            }

            var trackedDownload = new TrackedDownload
            {
                DownloadClient = downloadClient.Id,
                DownloadItem = downloadItem,
                Protocol = downloadClient.Protocol,
                IsTrackable = true,
                HasNotifiedManualInteractionRequired = existingItem?.HasNotifiedManualInteractionRequired ?? false
            };

            try
            {
                var downloadHistory = _downloadHistoryService.GetLatestDownloadHistoryItem(downloadItem.DownloadId);

                if (downloadHistory != null)
                {
                    trackedDownload.State = GetStateFromHistory(downloadHistory.EventType);
                }

                MapRemoteGame(trackedDownload);

                if (trackedDownload.RemoteGame == null)
                {
                    _logger.Trace("No game found for download '{0}'", trackedDownload.DownloadItem.Title);
                }
            }
            catch (Exception e)
            {
                _logger.Debug(e, "Failed to find the game for " + downloadItem.Title);

                trackedDownload.Warn("Unable to work out which game this download is");
            }

            LogItemChange(trackedDownload, existingItem?.DownloadItem, trackedDownload.DownloadItem);

            _cache.Set(trackedDownload.DownloadItem.DownloadId, trackedDownload);
            return trackedDownload;
        }

        public List<TrackedDownload> GetTrackedDownloads()
        {
            return _cache.Values.ToList();
        }

        public void UpdateTrackable(List<TrackedDownload> trackedDownloads)
        {
            var untrackable = GetTrackedDownloads().ExceptBy(t => t.DownloadItem.DownloadId, trackedDownloads, t => t.DownloadItem.DownloadId, StringComparer.CurrentCulture).ToList();

            foreach (var trackedDownload in untrackable)
            {
                trackedDownload.IsTrackable = false;
            }
        }

        private void MapRemoteGame(TrackedDownload trackedDownload)
        {
            var downloadItem = trackedDownload.DownloadItem;

            var grabbedEvent = _historyService.FindGrab(downloadItem.DownloadId, downloadItem.Title);

            trackedDownload.RemoteGame = null;

            if (grabbedEvent != null)
            {
                trackedDownload.Indexer = grabbedEvent.Data.GetValueOrDefault("indexer");
                trackedDownload.Added = grabbedEvent.Date;
                trackedDownload.RemoteGame = FromGrabHistory(grabbedEvent, downloadItem);

                return;
            }

            trackedDownload.RemoteGame = FromTitle(downloadItem);
        }

        private RemoteGame FromGrabHistory(GameHistory grabbedEvent, DownloadClientItem downloadItem)
        {
            var platformRelease = _platformReleaseService.Get(new[] { grabbedEvent.PlatformReleaseId }).FirstOrDefault();

            if (platformRelease == null)
            {
                return null;
            }

            var release = new ReleaseInfo
            {
                Title = grabbedEvent.SourceTitle,
                Indexer = grabbedEvent.Data.GetValueOrDefault("indexer"),
                Size = downloadItem.TotalSize,
                DownloadProtocol = Enum.TryParse(grabbedEvent.Data.GetValueOrDefault("protocol"), out DownloadProtocol protocol) ? protocol : DownloadProtocol.Unknown
            };

            if (Enum.TryParse(grabbedEvent.Data.GetValueOrDefault("indexerFlags"), true, out IndexerFlags flags))
            {
                release.IndexerFlags = flags;
            }

            var downloadHistory = _downloadHistoryService.GetLatestGrab(downloadItem.DownloadId);

            if (downloadHistory != null)
            {
                release.IndexerId = downloadHistory.IndexerId;
            }

            var matchOverridden = bool.TryParse(grabbedEvent.Data.GetValueOrDefault("matchOverridden"), out var overridden) && overridden;
            var source = Enum.TryParse(grabbedEvent.Data.GetValueOrDefault(GameHistory.RELEASE_SOURCE), out ReleaseSourceType releaseSource) ? releaseSource : ReleaseSourceType.Unknown;

            var remoteGame = _remoteGameBuilder.Build(release, platformRelease, null, source, matchOverridden);

            // The quality recorded at grab time wins: it may have been decided from the indexer's category.
            remoteGame.Quality = grabbedEvent.Quality ?? remoteGame.Quality;
            remoteGame.GameRequested = true;

            return remoteGame;
        }

        private RemoteGame FromTitle(DownloadClientItem downloadItem)
        {
            var parsed = _releaseParser.Parse(downloadItem.Title);

            if (parsed == null || parsed.Title.IsNullOrWhiteSpace())
            {
                return null;
            }

            var match = _matcher.Match(parsed, _gameService.GetAllGames(), _platformReleaseService.GetAll());

            if (!match.IsMatch)
            {
                return null;
            }

            var release = new ReleaseInfo { Title = downloadItem.Title, Size = downloadItem.TotalSize };
            var remoteGame = _remoteGameBuilder.Build(release, match.PlatformRelease, match.Game, ReleaseSourceType.Unknown, false);

            remoteGame.Match = match;
            remoteGame.GameRequested = false;

            return remoteGame;
        }

        private void LogItemChange(TrackedDownload trackedDownload, DownloadClientItem existingItem, DownloadClientItem downloadItem)
        {
            if (existingItem == null ||
                existingItem.Status != downloadItem.Status ||
                existingItem.CanBeRemoved != downloadItem.CanBeRemoved ||
                existingItem.CanMoveFiles != downloadItem.CanMoveFiles)
            {
                _logger.Debug("Tracking '{0}:{1}': ClientState={2}{3} GamarrStage={4} Game='{5}' OutputPath={6}.",
                    downloadItem.DownloadClientInfo.Name,
                    downloadItem.Title,
                    downloadItem.Status,
                    downloadItem.CanBeRemoved ? "" : downloadItem.CanMoveFiles ? " (busy)" : " (readonly)",
                    trackedDownload.State,
                    trackedDownload.RemoteGame?.PlatformRelease?.ToString(),
                    downloadItem.OutputPath);
            }
        }

        private void RefreshItems(Func<TrackedDownload, bool> predicate)
        {
            var cachedItems = _cache.Values.Where(predicate).ToList();

            if (cachedItems.Empty())
            {
                return;
            }

            foreach (var trackedDownload in cachedItems)
            {
                try
                {
                    MapRemoteGame(trackedDownload);
                }
                catch (Exception e)
                {
                    _logger.Debug(e, "Failed to refresh the game for " + trackedDownload.DownloadItem.Title);
                }
            }

            _eventAggregator.PublishEvent(new TrackedDownloadRefreshedEvent(GetTrackedDownloads()));
        }

        private static TrackedDownloadState GetStateFromHistory(DownloadHistoryEventType eventType)
        {
            switch (eventType)
            {
                case DownloadHistoryEventType.DownloadImported:
                    return TrackedDownloadState.Imported;
                case DownloadHistoryEventType.DownloadFailed:
                    return TrackedDownloadState.Failed;
                case DownloadHistoryEventType.DownloadIgnored:
                    return TrackedDownloadState.Ignored;
                default:
                    return TrackedDownloadState.Downloading;
            }
        }

        public void Handle(GameAddedEvent message)
        {
            RefreshItems(t => t.RemoteGame == null);
        }

        public void Handle(PlatformReleaseAddedEvent message)
        {
            RefreshItems(t => t.RemoteGame == null);
        }

        public void Handle(GameDeletedEvent message)
        {
            RefreshItems(t => t.RemoteGame?.Game?.Id == message.Game.Id);
        }

        public void Handle(PlatformReleaseDeletedEvent message)
        {
            RefreshItems(t => t.RemoteGame?.PlatformRelease?.Id == message.PlatformRelease.Id);
        }
    }
}
