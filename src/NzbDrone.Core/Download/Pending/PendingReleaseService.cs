using System;
using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Common.Crypto;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Jobs;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Profiles.Delay;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Queue;

namespace NzbDrone.Core.Download.Pending
{
    public interface IPendingReleaseService
    {
        void Add(DownloadDecision decision, PendingReleaseReason reason);
        void AddMany(List<Tuple<DownloadDecision, PendingReleaseReason>> decisions);
        List<ReleaseInfo> GetPending();
        List<RemoteGame> GetPendingRemoteGames(int platformReleaseId);
        List<Queue.Queue> GetPendingQueue();
        Queue.Queue FindPendingQueueItem(int queueId);
        void RemovePendingQueueItems(int queueId);
        RemoteGame OldestPendingRelease(int platformReleaseId);
    }

    public class PendingReleaseService : IPendingReleaseService,
                                         IHandle<GameDeletedEvent>,
                                         IHandle<PlatformReleaseDeletedEvent>,
                                         IHandle<GameGrabbedEvent>,
                                         IHandle<RssSyncCompleteEvent>
    {
        private readonly IIndexerStatusService _indexerStatusService;
        private readonly IPendingReleaseRepository _repository;
        private readonly IGameService _gameService;
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly IRemoteGameBuilder _remoteGameBuilder;
        private readonly IDelayProfileService _delayProfileService;
        private readonly ITaskManager _taskManager;
        private readonly IConfigService _configService;
        private readonly IDownloadClientFactory _downloadClientFactory;
        private readonly IIndexerFactory _indexerFactory;
        private readonly IEventAggregator _eventAggregator;
        private readonly Logger _logger;

        public PendingReleaseService(IIndexerStatusService indexerStatusService,
                                     IPendingReleaseRepository repository,
                                     IGameService gameService,
                                     IPlatformReleaseService platformReleaseService,
                                     IRemoteGameBuilder remoteGameBuilder,
                                     IDelayProfileService delayProfileService,
                                     ITaskManager taskManager,
                                     IConfigService configService,
                                     IDownloadClientFactory downloadClientFactory,
                                     IIndexerFactory indexerFactory,
                                     IEventAggregator eventAggregator,
                                     Logger logger)
        {
            _indexerStatusService = indexerStatusService;
            _repository = repository;
            _gameService = gameService;
            _platformReleaseService = platformReleaseService;
            _remoteGameBuilder = remoteGameBuilder;
            _delayProfileService = delayProfileService;
            _taskManager = taskManager;
            _configService = configService;
            _downloadClientFactory = downloadClientFactory;
            _indexerFactory = indexerFactory;
            _eventAggregator = eventAggregator;
            _logger = logger;
        }

        public void Add(DownloadDecision decision, PendingReleaseReason reason)
        {
            AddMany(new List<Tuple<DownloadDecision, PendingReleaseReason>> { Tuple.Create(decision, reason) });
        }

        public void AddMany(List<Tuple<DownloadDecision, PendingReleaseReason>> decisions)
        {
            foreach (var platformReleaseDecisions in decisions.GroupBy(v => v.Item1.RemoteGame.PlatformRelease.Id))
            {
                var alreadyPending = _repository.AllByPlatformReleaseId(platformReleaseDecisions.Key);

                foreach (var (decision, reason) in platformReleaseDecisions)
                {
                    var matchingReports = alreadyPending.Where(MatchingReleasePredicate(decision.RemoteGame.Release)).ToList();

                    if (matchingReports.Any())
                    {
                        var matchingReport = matchingReports.First();

                        if (matchingReport.Reason != reason)
                        {
                            if (matchingReport.Reason == PendingReleaseReason.DownloadClientUnavailable)
                            {
                                _logger.Debug("The release {0} is already pending with reason {1}, not changing reason", decision.RemoteGame, matchingReport.Reason);
                            }
                            else
                            {
                                _logger.Debug("The release {0} is already pending with reason {1}, changing to {2}", decision.RemoteGame, matchingReport.Reason, reason);
                                matchingReport.Reason = reason;
                                _repository.Update(matchingReport);
                            }
                        }
                        else
                        {
                            _logger.Debug("The release {0} is already pending with reason {1}, not adding again", decision.RemoteGame, reason);
                        }

                        foreach (var duplicate in matchingReports.Skip(1))
                        {
                            _logger.Debug("Removing duplicate pending release {0}", decision.RemoteGame);
                            _repository.Delete(duplicate.Id);
                            alreadyPending.Remove(duplicate);
                        }

                        continue;
                    }

                    _logger.Debug("Adding release {0} to pending releases with reason {1}", decision.RemoteGame, reason);
                    alreadyPending.Add(Insert(decision, reason));
                }
            }
        }

        public List<ReleaseInfo> GetPending()
        {
            var releases = _repository.All().Select(p =>
            {
                var release = p.Release;

                release.PendingReleaseReason = p.Reason;

                return release;
            }).ToList();

            if (releases.Any())
            {
                releases = FilterBlockedIndexers(releases);
            }

            return releases;
        }

        public List<RemoteGame> GetPendingRemoteGames(int platformReleaseId)
        {
            return IncludeRemoteGames(_repository.AllByPlatformReleaseId(platformReleaseId)).Select(v => v.RemoteGame).ToList();
        }

        public List<Queue.Queue> GetPendingQueue()
        {
            var nextRssSync = new Lazy<DateTime>(() => _taskManager.GetNextExecution(typeof(RssSyncCommand)));

            var queued = IncludeRemoteGames(_repository.WithoutFallback())
                .Select(p => GetQueueItem(p, nextRssSync))
                .ToList();

            // Only the best pending release for each copy of a platform release is shown.
            return queued.GroupBy(q => (q.PlatformRelease.Id, GameVariants.SlotFor(q.PlatformRelease, q.RemoteGame.ParsedRelease)))
                         .Select(g => g.OrderByDescending(q => q.Quality, new QualityModelComparer(g.First().PlatformRelease.QualityProfile.Value))
                                       .ThenBy(q => PrioritizeDownloadProtocol(q.RemoteGame, q.Protocol))
                                       .First())
                         .ToList();
        }

        public Queue.Queue FindPendingQueueItem(int queueId)
        {
            return GetPendingQueue().SingleOrDefault(p => p.Id == queueId);
        }

        public void RemovePendingQueueItems(int queueId)
        {
            var targetItem = FindPendingRelease(queueId);
            var slot = GameVariants.SlotFor(targetItem.RemoteGame.PlatformRelease, targetItem.RemoteGame.ParsedRelease);

            var releasesToRemove = GetPendingReleases(targetItem.PlatformReleaseId)
                .Where(p => GameVariants.SlotFor(p.RemoteGame.PlatformRelease, p.RemoteGame.ParsedRelease) == slot);

            _repository.DeleteMany(releasesToRemove.Select(c => c.Id));
        }

        public RemoteGame OldestPendingRelease(int platformReleaseId)
        {
            return GetPendingReleases(platformReleaseId).Select(r => r.RemoteGame).MaxBy(p => p.Release.AgeHours);
        }

        private List<ReleaseInfo> FilterBlockedIndexers(List<ReleaseInfo> releases)
        {
            var blockedIndexers = new HashSet<int>(_indexerStatusService.GetBlockedProviders().Select(v => v.ProviderId));

            return releases.Where(release => !blockedIndexers.Contains(release.IndexerId)).ToList();
        }

        private List<PendingRelease> GetPendingReleases()
        {
            return IncludeRemoteGames(_repository.All().ToList());
        }

        private List<PendingRelease> GetPendingReleases(int platformReleaseId)
        {
            return IncludeRemoteGames(_repository.AllByPlatformReleaseId(platformReleaseId));
        }

        private List<PendingRelease> IncludeRemoteGames(List<PendingRelease> releases)
        {
            var platformReleases = _platformReleaseService.Get(releases.Select(r => r.PlatformReleaseId).Distinct()).ToDictionary(r => r.Id);
            var games = _gameService.GetGames(platformReleases.Values.Select(r => r.GameId).Distinct()).ToDictionary(g => g.Id);
            var result = new List<PendingRelease>();

            foreach (var release in releases)
            {
                var platformRelease = platformReleases.GetValueOrDefault(release.PlatformReleaseId);
                var game = platformRelease == null ? null : games.GetValueOrDefault(platformRelease.GameId);

                if (platformRelease == null || game == null)
                {
                    continue;
                }

                release.RemoteGame = _remoteGameBuilder.Build(release.Release,
                    platformRelease,
                    game,
                    release.AdditionalInfo?.ReleaseSource ?? ReleaseSourceType.Unknown,
                    release.AdditionalInfo?.MatchOverridden ?? false);

                result.Add(release);
            }

            return result;
        }

        private Queue.Queue GetQueueItem(PendingRelease pendingRelease, Lazy<DateTime> nextRssSync)
        {
            var ect = pendingRelease.Release.PublishDate.AddMinutes(GetDelay(pendingRelease.RemoteGame));

            if (ect < nextRssSync.Value)
            {
                ect = nextRssSync.Value;
            }
            else
            {
                ect = ect.AddMinutes(_configService.RssSyncInterval);
            }

            var timeLeft = ect.Subtract(DateTime.UtcNow);

            if (timeLeft.TotalSeconds < 0)
            {
                timeLeft = TimeSpan.Zero;
            }

            string downloadClientName = null;
            var indexer = _indexerFactory.Find(pendingRelease.Release.IndexerId);

            if (indexer is { DownloadClientId: > 0 })
            {
                downloadClientName = _downloadClientFactory.Find(indexer.DownloadClientId)?.Name;
            }

            return new Queue.Queue
            {
                Id = GetQueueId(pendingRelease),
                Game = pendingRelease.RemoteGame.Game,
                PlatformRelease = pendingRelease.RemoteGame.PlatformRelease,
                Languages = pendingRelease.RemoteGame.Languages,
                Quality = pendingRelease.RemoteGame.Quality,
                Title = pendingRelease.Title,
                Size = pendingRelease.RemoteGame.Release.Size,
                SizeLeft = pendingRelease.RemoteGame.Release.Size,
                RemoteGame = pendingRelease.RemoteGame,
                TimeLeft = timeLeft,
                EstimatedCompletionTime = ect,
                Added = pendingRelease.Added,
                Status = Enum.TryParse(pendingRelease.Reason.ToString(), out QueueStatus outValue) ? outValue : QueueStatus.Unknown,
                Protocol = pendingRelease.RemoteGame.Release.DownloadProtocol,
                Indexer = pendingRelease.RemoteGame.Release.Indexer,
                DownloadClient = downloadClientName
            };
        }

        private PendingRelease Insert(DownloadDecision decision, PendingReleaseReason reason)
        {
            var pendingRelease = _repository.Insert(new PendingRelease
            {
                GameId = decision.RemoteGame.Game.Id,
                PlatformReleaseId = decision.RemoteGame.PlatformRelease.Id,
                Release = decision.RemoteGame.Release,
                Title = decision.RemoteGame.Release.Title,
                Added = DateTime.UtcNow,
                Reason = reason,
                AdditionalInfo = new PendingReleaseAdditionalInfo
                {
                    ReleaseSource = decision.RemoteGame.ReleaseSource,
                    MatchOverridden = decision.RemoteGame.MatchOverridden
                }
            });

            _eventAggregator.PublishEvent(new PendingReleasesUpdatedEvent());

            return pendingRelease;
        }

        private void Delete(PendingRelease pendingRelease)
        {
            _repository.Delete(pendingRelease);
            _eventAggregator.PublishEvent(new PendingReleasesUpdatedEvent());
        }

        private int GetDelay(RemoteGame remoteGame)
        {
            var delayProfile = _delayProfileService.AllForTags(remoteGame.Tags).OrderBy(d => d.Order).First();
            var delay = delayProfile.GetProtocolDelay(remoteGame.Release.DownloadProtocol);
            var minimumAge = _configService.MinimumAge;

            return new[] { delay, minimumAge }.Max();
        }

        private void RemoveGrabbed(RemoteGame remoteGame)
        {
            var existingReports = GetPendingReleases(remoteGame.PlatformRelease.Id)
                .Where(r => GameVariants.Competes(remoteGame, r.RemoteGame))
                .ToList();

            if (existingReports.Empty())
            {
                return;
            }

            var comparer = new QualityModelComparer(remoteGame.PlatformRelease.QualityProfile.Value);

            foreach (var existingReport in existingReports)
            {
                // Only remove lower/equal quality pending releases. It is safer to retry these releases on the
                // next round than remove it and try to re-add it (if it's still in the feed).
                if (comparer.Compare(remoteGame.Quality, existingReport.RemoteGame.Quality) >= 0)
                {
                    _logger.Debug("Removing previously pending release, as it was grabbed.");
                    Delete(existingReport);
                }
            }
        }

        private void RemoveRejected(List<DownloadDecision> rejected)
        {
            _logger.Debug("Removing failed releases from pending");
            var pending = _repository.All().ToList();

            foreach (var rejectedRelease in rejected)
            {
                foreach (var pendingRelease in pending.Where(MatchingReleasePredicate(rejectedRelease.RemoteGame.Release)))
                {
                    _logger.Debug("Removing previously pending release, as it has now been rejected.");
                    Delete(pendingRelease);
                }
            }
        }

        private PendingRelease FindPendingRelease(int queueId)
        {
            return GetPendingReleases().First(p => queueId == GetQueueId(p));
        }

        private static int GetQueueId(PendingRelease pendingRelease)
        {
            return HashConverter.GetHashInt31($"pending-{pendingRelease.Id}");
        }

        private int PrioritizeDownloadProtocol(RemoteGame remoteGame, DownloadProtocol downloadProtocol)
        {
            var delayProfile = _delayProfileService.BestForTags(remoteGame.Tags);

            return downloadProtocol == delayProfile.PreferredProtocol ? 0 : 1;
        }

        public void Handle(GameDeletedEvent message)
        {
            _repository.DeleteByGameIds(new List<int> { message.Game.Id });
        }

        public void Handle(PlatformReleaseDeletedEvent message)
        {
            _repository.DeleteByPlatformReleaseIds(new List<int> { message.PlatformRelease.Id });
        }

        public void Handle(GameGrabbedEvent message)
        {
            RemoveGrabbed(message.RemoteGame);
        }

        public void Handle(RssSyncCompleteEvent message)
        {
            RemoveRejected(message.ProcessedDecisions.Rejected);
        }

        private static Func<PendingRelease, bool> MatchingReleasePredicate(ReleaseInfo release)
        {
            return p => p.Title == release.Title &&
                        p.Release.PublishDate == release.PublishDate &&
                        p.Release.Indexer == release.Indexer;
        }
    }
}
