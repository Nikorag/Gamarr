using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NLog;
using NzbDrone.Common.Instrumentation.Extensions;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.Download;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Components;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.Queue;

namespace NzbDrone.Core.IndexerSearch
{
    public class GameSearchService : IExecute<GameSearchCommand>,
                                     IExecute<MissingGameSearchCommand>,
                                     IExecute<CutoffUnmetGameSearchCommand>,
                                     IExecute<ScheduledGameSearchCommand>,
                                     IExecute<DlcSearchCommand>,
                                     IExecute<UpdateSearchCommand>
    {
        // The scheduled task searches at most this many releases per run, least recently searched first, so a
        // large library spreads its searches out instead of hitting indexer limits all at once.
        public const int ScheduledBatchSize = 25;

        private readonly ISearchForReleases _releaseSearchService;
        private readonly IProcessDownloadDecisions _processDownloadDecisions;
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly IGameComponentService _componentService;
        private readonly IWantedService _wantedService;
        private readonly IQueueService _queueService;
        private readonly IConfigService _configService;
        private readonly Logger _logger;

        public GameSearchService(ISearchForReleases releaseSearchService,
                                 IProcessDownloadDecisions processDownloadDecisions,
                                 IPlatformReleaseService platformReleaseService,
                                 IGameComponentService componentService,
                                 IWantedService wantedService,
                                 IQueueService queueService,
                                 IConfigService configService,
                                 Logger logger)
        {
            _releaseSearchService = releaseSearchService;
            _processDownloadDecisions = processDownloadDecisions;
            _platformReleaseService = platformReleaseService;
            _componentService = componentService;
            _wantedService = wantedService;
            _queueService = queueService;
            _configService = configService;
            _logger = logger;
        }

        public void Execute(GameSearchCommand message)
        {
            var releases = _platformReleaseService.Get(message.PlatformReleaseIds);

            SearchAsync(releases, false, message.Trigger == CommandTrigger.Manual).GetAwaiter().GetResult();
        }

        public void Execute(DlcSearchCommand message)
        {
            var userInvoked = message.Trigger == CommandTrigger.Manual;

            foreach (var component in _componentService.Get(message.ComponentIds).Where(c => c.Type == GameComponentType.Dlc))
            {
                Grab(() => _releaseSearchService.DlcSearch(component, userInvoked, false), component.Title);
            }
        }

        public void Execute(UpdateSearchCommand message)
        {
            var userInvoked = message.Trigger == CommandTrigger.Manual;

            foreach (var release in _platformReleaseService.Get(message.PlatformReleaseIds))
            {
                Grab(() => _releaseSearchService.UpdateSearch(release, userInvoked, false), $"updates of {release}");
            }
        }

        private void Grab(Func<Task<List<DownloadDecision>>> search, string what)
        {
            try
            {
                var processed = _processDownloadDecisions.ProcessDecisions(search().GetAwaiter().GetResult()).GetAwaiter().GetResult();

                _logger.ProgressInfo("Completed search for {0}. {1} reports downloaded.", what, processed.Grabbed.Count);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Unable to search for {0}", what);
            }
        }

        public void Execute(MissingGameSearchCommand message)
        {
            SearchAsync(NotQueued(_wantedService.Missing()), true, message.Trigger == CommandTrigger.Manual).GetAwaiter().GetResult();
        }

        public void Execute(CutoffUnmetGameSearchCommand message)
        {
            SearchAsync(NotQueued(_wantedService.CutoffUnmet()), true, message.Trigger == CommandTrigger.Manual).GetAwaiter().GetResult();
        }

        public void Execute(ScheduledGameSearchCommand message)
        {
            var interval = _configService.ScheduledSearchInterval;

            if (interval <= 0)
            {
                _logger.Debug("Scheduled searches are turned off");
                return;
            }

            var searchedBefore = DateTime.UtcNow.AddHours(-interval);

            var due = NotQueued(_wantedService.Missing().Concat(_wantedService.CutoffUnmet()).ToList())
                .Where(r => !r.LastSearchTime.HasValue || r.LastSearchTime.Value < searchedBefore)
                .OrderBy(r => r.LastSearchTime ?? DateTime.MinValue)
                .Take(ScheduledBatchSize)
                .ToList();

            SearchAsync(due, true, false).GetAwaiter().GetResult();
        }

        private List<PlatformRelease> NotQueued(List<PlatformRelease> releases)
        {
            var queued = _queueService.GetQueue().Where(q => q.PlatformRelease != null).Select(q => q.PlatformRelease.Id).ToHashSet();

            return releases.Where(r => !queued.Contains(r.Id)).ToList();
        }

        private async Task SearchAsync(List<PlatformRelease> releases, bool monitoredOnly, bool userInvokedSearch)
        {
            _logger.ProgressInfo("Performing search for {0} platform releases", releases.Count);

            var downloadedCount = 0;

            foreach (var release in releases.OrderBy(r => r.LastSearchTime ?? DateTime.MinValue))
            {
                try
                {
                    var decisions = await _releaseSearchService.PlatformReleaseSearch(release, monitoredOnly, userInvokedSearch, false);
                    var processed = await _processDownloadDecisions.ProcessDecisions(decisions);

                    downloadedCount += processed.Grabbed.Count;
                }
                catch (Exception ex)
                {
                    _logger.Error(ex, "Unable to search for {0}", release);
                }
            }

            _logger.ProgressInfo("Completed search for {0} platform releases. {1} reports downloaded.", releases.Count, downloadedCount);
        }
    }
}
