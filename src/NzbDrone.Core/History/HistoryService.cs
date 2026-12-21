using System;
using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Download;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Import;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.History
{
    public interface IHistoryService
    {
        PagingSpec<GameHistory> Paged(PagingSpec<GameHistory> pagingSpec, int[] languages, int[] qualities);
        GameHistory MostRecentForPlatformRelease(int platformReleaseId);
        List<GameHistory> FindByPlatformReleaseId(int platformReleaseId);
        GameHistory MostRecentForDownloadId(string downloadId);
        GameHistory Get(int historyId);
        List<GameHistory> GetByGame(int gameId, GameHistoryEventType? eventType);
        List<GameHistory> Find(string downloadId, GameHistoryEventType eventType);
        List<GameHistory> FindByDownloadId(string downloadId);
        GameHistory FindGrab(string downloadId, string title);
        List<GameHistory> Since(DateTime date, GameHistoryEventType? eventType);
        void Insert(GameHistory history);
    }

    public class HistoryService : IHistoryService,
                                  IHandle<GameGrabbedEvent>,
                                  IHandle<DownloadFailedEvent>,
                                  IHandle<DownloadIgnoredEvent>,
                                  IHandle<GameDeletedEvent>,
                                  IHandle<PlatformReleaseDeletedEvent>,
                                  IHandle<GameImportedEvent>,
                                  IHandle<GameFileDeletedEvent>
    {
        private readonly IHistoryRepository _historyRepository;
        private readonly Logger _logger;

        public HistoryService(IHistoryRepository historyRepository, Logger logger)
        {
            _historyRepository = historyRepository;
            _logger = logger;
        }

        public PagingSpec<GameHistory> Paged(PagingSpec<GameHistory> pagingSpec, int[] languages, int[] qualities)
        {
            return _historyRepository.GetPaged(pagingSpec, languages, qualities);
        }

        public GameHistory MostRecentForPlatformRelease(int platformReleaseId)
        {
            return _historyRepository.MostRecentForPlatformRelease(platformReleaseId);
        }

        public List<GameHistory> FindByPlatformReleaseId(int platformReleaseId)
        {
            return _historyRepository.FindByPlatformReleaseId(platformReleaseId);
        }

        public GameHistory MostRecentForDownloadId(string downloadId)
        {
            return _historyRepository.MostRecentForDownloadId(downloadId);
        }

        public GameHistory Get(int historyId)
        {
            return _historyRepository.Get(historyId);
        }

        public List<GameHistory> GetByGame(int gameId, GameHistoryEventType? eventType)
        {
            return _historyRepository.GetByGame(gameId, eventType);
        }

        public List<GameHistory> Find(string downloadId, GameHistoryEventType eventType)
        {
            return _historyRepository.FindByDownloadId(downloadId).Where(c => c.EventType == eventType).ToList();
        }

        public List<GameHistory> FindByDownloadId(string downloadId)
        {
            return _historyRepository.FindByDownloadId(downloadId);
        }

        // The grab a download came from. Clients that don't return an id when given a release (the blackhole
        // clients) are matched by the release title they were given, for grabs from the last 30 days.
        public GameHistory FindGrab(string downloadId, string title)
        {
            // A null id would match every grab stored without one (WHERE DownloadId IS NULL), whatever its title.
            var grab = downloadId.IsNullOrWhiteSpace()
                ? null
                : _historyRepository.FindByDownloadId(downloadId)
                                    .Where(h => h.EventType == GameHistoryEventType.Grabbed)
                                    .MaxBy(h => h.Date);

            if (grab != null || title.IsNullOrWhiteSpace())
            {
                return grab;
            }

            return _historyRepository.FindGrabsWithoutDownloadId(title, DateTime.UtcNow.AddDays(-30)).MaxBy(h => h.Date);
        }

        public List<GameHistory> Since(DateTime date, GameHistoryEventType? eventType)
        {
            return _historyRepository.Since(date, eventType);
        }

        public void Insert(GameHistory history)
        {
            _historyRepository.Insert(history);
        }

        public void Handle(GameGrabbedEvent message)
        {
            var remoteGame = message.RemoteGame;
            var release = remoteGame.Release;

            var history = new GameHistory
            {
                EventType = GameHistoryEventType.Grabbed,
                Date = DateTime.UtcNow,
                Quality = remoteGame.Quality,
                SourceTitle = release.Title,
                GameId = remoteGame.Game.Id,
                PlatformReleaseId = remoteGame.PlatformRelease.Id,
                DownloadId = message.DownloadId,
                Languages = remoteGame.Languages
            };

            history.Data.Add("indexer", release.Indexer);
            history.Data.Add("nzbInfoUrl", release.InfoUrl);
            history.Data.Add("releaseGroup", remoteGame.ParsedRelease?.ReleaseGroup);
            history.Data.Add("age", release.Age.ToString());
            history.Data.Add("ageHours", release.AgeHours.ToString());
            history.Data.Add("ageMinutes", release.AgeMinutes.ToString());
            history.Data.Add("publishedDate", release.PublishDate.ToUniversalTime().ToString("s") + "Z");
            history.Data.Add("downloadClient", message.DownloadClient);
            history.Data.Add("downloadClientName", message.DownloadClientName);
            history.Data.Add("size", release.Size.ToString());
            history.Data.Add("downloadUrl", release.DownloadUrl);
            history.Data.Add("guid", release.Guid);
            history.Data.Add("protocol", ((int)release.DownloadProtocol).ToString());
            history.Data.Add("customFormatScore", remoteGame.CustomFormatScore.ToString());
            history.Data.Add(GameHistory.MATCH_CONFIDENCE, remoteGame.MatchConfidence.ToString());
            history.Data.Add("matchOverridden", remoteGame.MatchOverridden.ToString());
            history.Data.Add(GameHistory.RELEASE_SOURCE, remoteGame.ReleaseSource.ToString());
            history.Data.Add("indexerFlags", release.IndexerFlags.ToString());

            if (release is TorrentInfo torrentRelease)
            {
                history.Data.Add("torrentInfoHash", torrentRelease.InfoHash);
            }

            _historyRepository.Insert(history);
        }

        public void Handle(GameImportedEvent message)
        {
            var file = message.GameFile;
            var history = new GameHistory
            {
                EventType = GameHistoryEventType.DownloadFolderImported,
                Date = DateTime.UtcNow,
                Quality = file.Quality,
                SourceTitle = file.ReleaseName,
                GameId = file.GameId,
                PlatformReleaseId = file.PlatformReleaseId,
                DownloadId = message.DownloadId,
                Languages = file.Languages
            };

            history.Data.Add("droppedPath", file.OriginalFilePath);
            history.Data.Add("importedPath", System.IO.Path.Combine(message.PlatformRelease.Path ?? string.Empty, file.RelativePath));
            history.Data.Add("downloadClient", message.DownloadClientInfo?.Type);
            history.Data.Add("downloadClientName", message.DownloadClientInfo?.Name);
            history.Data.Add("releaseGroup", file.ReleaseGroup);
            history.Data.Add("size", file.Size.ToString());
            history.Data.Add("isUpgrade", message.IsUpgrade.ToString());

            _historyRepository.Insert(history);
        }

        public void Handle(GameFileDeletedEvent message)
        {
            var file = message.GameFile;
            var history = new GameHistory
            {
                EventType = GameHistoryEventType.GameFileDeleted,
                Date = DateTime.UtcNow,
                Quality = file.Quality,
                SourceTitle = file.ReleaseName ?? file.RelativePath,
                GameId = file.GameId,
                PlatformReleaseId = file.PlatformReleaseId,
                Languages = file.Languages
            };

            history.Data.Add("reason", message.Reason.ToString());
            history.Data.Add("size", file.Size.ToString());

            _historyRepository.Insert(history);
        }

        public void Handle(DownloadFailedEvent message)
        {
            var history = new GameHistory
            {
                EventType = GameHistoryEventType.DownloadFailed,
                Date = DateTime.UtcNow,
                Quality = message.Quality,
                SourceTitle = message.SourceTitle,
                GameId = message.GameId,
                PlatformReleaseId = message.PlatformReleaseId,
                DownloadId = message.DownloadId,
                Languages = message.Languages
            };

            history.Data.Add("downloadClient", message.DownloadClient);
            history.Data.Add("downloadClientName", message.TrackedDownload?.DownloadItem.DownloadClientInfo.Name);
            history.Data.Add("message", message.Message);
            history.Data.Add("releaseGroup", message.TrackedDownload?.RemoteGame?.ParsedRelease?.ReleaseGroup ?? message.Data.GetValueOrDefault(GameHistory.RELEASE_GROUP));
            history.Data.Add("size", message.TrackedDownload?.DownloadItem.TotalSize.ToString() ?? message.Data.GetValueOrDefault(GameHistory.SIZE));
            history.Data.Add("indexer", message.TrackedDownload?.RemoteGame?.Release?.Indexer ?? message.Data.GetValueOrDefault(GameHistory.INDEXER));

            _historyRepository.Insert(history);
        }

        public void Handle(DownloadIgnoredEvent message)
        {
            var history = new GameHistory
            {
                EventType = GameHistoryEventType.DownloadIgnored,
                Date = DateTime.UtcNow,
                Quality = message.Quality,
                SourceTitle = message.SourceTitle,
                GameId = message.GameId,
                PlatformReleaseId = message.PlatformReleaseId,
                DownloadId = message.DownloadId,
                Languages = message.Languages
            };

            history.Data.Add("downloadClient", message.DownloadClientInfo.Type);
            history.Data.Add("downloadClientName", message.DownloadClientInfo.Name);
            history.Data.Add("message", message.Message);
            history.Data.Add("releaseGroup", message.TrackedDownload?.RemoteGame?.ParsedRelease?.ReleaseGroup);
            history.Data.Add("size", message.TrackedDownload?.DownloadItem.TotalSize.ToString());
            history.Data.Add("indexer", message.TrackedDownload?.RemoteGame?.Release?.Indexer);

            _historyRepository.Insert(history);
        }

        public void Handle(GameDeletedEvent message)
        {
            _logger.Debug("Removing history for {0}", message.Game);
            _historyRepository.DeleteForGames(new List<int> { message.Game.Id });
        }

        public void Handle(PlatformReleaseDeletedEvent message)
        {
            _historyRepository.DeleteForPlatformReleases(new List<int> { message.PlatformRelease.Id });
        }
    }
}
