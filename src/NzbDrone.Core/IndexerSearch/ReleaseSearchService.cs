using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Instrumentation.Extensions;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Components;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.IndexerSearch.Definitions;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Platforms;

namespace NzbDrone.Core.IndexerSearch
{
    public interface ISearchForReleases
    {
        Task<List<DownloadDecision>> PlatformReleaseSearch(int platformReleaseId, bool monitoredOnly, bool userInvokedSearch, bool interactiveSearch);
        Task<List<DownloadDecision>> PlatformReleaseSearch(PlatformRelease platformRelease, bool monitoredOnly, bool userInvokedSearch, bool interactiveSearch);

        // A DLC of the platform release.
        Task<List<DownloadDecision>> DlcSearch(GameComponent component, bool userInvokedSearch, bool interactiveSearch);

        // The platform release's updates: any version newer than the one held.
        Task<List<DownloadDecision>> UpdateSearch(PlatformRelease platformRelease, bool userInvokedSearch, bool interactiveSearch);
    }

    public class ReleaseSearchService : ISearchForReleases
    {
        private readonly IIndexerFactory _indexerFactory;
        private readonly IMakeDownloadDecision _makeDownloadDecision;
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly IGameService _gameService;
        private readonly IPlatformRegistry _platformRegistry;
        private readonly IConfigService _configService;
        private readonly Logger _logger;

        public ReleaseSearchService(IIndexerFactory indexerFactory,
                                    IMakeDownloadDecision makeDownloadDecision,
                                    IPlatformReleaseService platformReleaseService,
                                    IGameService gameService,
                                    IPlatformRegistry platformRegistry,
                                    IConfigService configService,
                                    Logger logger)
        {
            _indexerFactory = indexerFactory;
            _makeDownloadDecision = makeDownloadDecision;
            _platformReleaseService = platformReleaseService;
            _gameService = gameService;
            _platformRegistry = platformRegistry;
            _configService = configService;
            _logger = logger;
        }

        public Task<List<DownloadDecision>> PlatformReleaseSearch(int platformReleaseId, bool monitoredOnly, bool userInvokedSearch, bool interactiveSearch)
        {
            return PlatformReleaseSearch(_platformReleaseService.Get(platformReleaseId), monitoredOnly, userInvokedSearch, interactiveSearch);
        }

        public async Task<List<DownloadDecision>> PlatformReleaseSearch(PlatformRelease platformRelease, bool monitoredOnly, bool userInvokedSearch, bool interactiveSearch)
        {
            return await Search(BuildCriteria(platformRelease, monitoredOnly, userInvokedSearch, interactiveSearch));
        }

        public Task<List<DownloadDecision>> DlcSearch(GameComponent component, bool userInvokedSearch, bool interactiveSearch)
        {
            var platformRelease = _platformReleaseService.Get(component.PlatformReleaseId);
            var criteria = BuildCriteria(platformRelease, false, userInvokedSearch, interactiveSearch, game =>
            {
                // IGDB names DLC in full ("The Witcher 3: Wild Hunt - Hearts of Stone"); others get the game's title first.
                var gameTitle = platformRelease.Title.IsNotNullOrWhiteSpace() ? platformRelease.Title : game.Title;

                return GameTitleNormalizer.Clean(component.Title).StartsWith(GameTitleNormalizer.Clean(gameTitle)) ? component.Title : $"{gameTitle} {component.Title}";
            });

            criteria.ComponentType = GameComponentType.Dlc;
            criteria.Component = component;

            return Search(criteria);
        }

        public Task<List<DownloadDecision>> UpdateSearch(PlatformRelease platformRelease, bool userInvokedSearch, bool interactiveSearch)
        {
            var criteria = BuildCriteria(platformRelease, false, userInvokedSearch, interactiveSearch, game =>
                $"{(platformRelease.Title.IsNotNullOrWhiteSpace() ? platformRelease.Title : game.Title)} update");

            criteria.ComponentType = GameComponentType.Update;

            return Search(criteria);
        }

        private async Task<List<DownloadDecision>> Search(GameSearchCriteria criteria)
        {
            if (criteria.Queries.Empty())
            {
                _logger.Warn("No search queries could be built for {0}; check the search query templates", criteria);
                return new List<DownloadDecision>();
            }

            var decisions = await Dispatch(indexer => indexer.Fetch(criteria), criteria);

            return DeDupeDecisions(decisions);
        }

        private GameSearchCriteria BuildCriteria(PlatformRelease platformRelease, bool monitoredOnly, bool userInvokedSearch, bool interactiveSearch, Func<Game, string> title = null)
        {
            var game = _gameService.GetGame(platformRelease.GameId);
            var platform = _platformRegistry.Find(platformRelease.PlatformId);

            return new GameSearchCriteria
            {
                Game = game,
                PlatformRelease = platformRelease,
                Platform = platform,
                Queries = SearchQueryBuilder.Build(_configService.SearchQueryTemplates, game, platformRelease, platform, title?.Invoke(game)),
                Categories = platform?.NewznabCategories.ToList() ?? new List<int>(),
                MonitoredOnly = monitoredOnly,
                UserInvokedSearch = userInvokedSearch,
                InteractiveSearch = interactiveSearch
            };
        }

        private async Task<List<DownloadDecision>> Dispatch(Func<IIndexer, Task<IList<ReleaseInfo>>> searchAction, GameSearchCriteria criteria)
        {
            var indexers = criteria.InteractiveSearch ?
                _indexerFactory.InteractiveSearchEnabled() :
                _indexerFactory.AutomaticSearchEnabled();

            // Untagged indexers, and indexers sharing a tag with the game or platform release.
            var tags = new HashSet<int>(criteria.Game.Tags);
            tags.UnionWith(criteria.PlatformRelease.Tags);

            indexers = indexers.Where(i => i.Definition.Tags.Empty() || i.Definition.Tags.Intersect(tags).Any()).ToList();

            _logger.ProgressInfo("Searching indexers for {0}. {1} active indexers", criteria, indexers.Count);

            var batch = await Task.WhenAll(indexers.Select(indexer => DispatchIndexer(searchAction, indexer, criteria)));

            var reports = batch.SelectMany(x => x).ToList();

            _logger.ProgressDebug("Total of {0} reports were found for {1} from {2} indexers", reports.Count, criteria, indexers.Count);

            // Record the search only if at least one indexer was asked.
            if (indexers.Any())
            {
                criteria.PlatformRelease.LastSearchTime = DateTime.UtcNow;
                _platformReleaseService.UpdateLastSearchTime(criteria.PlatformRelease);
            }

            return _makeDownloadDecision.GetSearchDecision(reports, criteria).ToList();
        }

        private async Task<IList<ReleaseInfo>> DispatchIndexer(Func<IIndexer, Task<IList<ReleaseInfo>>> searchAction, IIndexer indexer, GameSearchCriteria criteria)
        {
            try
            {
                return await searchAction(indexer);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error while searching for {0}", criteria);
            }

            return Array.Empty<ReleaseInfo>();
        }

        private static List<DownloadDecision> DeDupeDecisions(List<DownloadDecision> decisions)
        {
            // De-dupe reports by guid so duplicate results aren't returned. Pick the one with the least rejections and higher indexer priority.
            return decisions.GroupBy(d => d.RemoteGame.Release.Guid)
                .Select(d => d.OrderBy(v => v.Rejections.Count()).ThenBy(v => v.RemoteGame?.Release?.IndexerPriority ?? IndexerDefinition.DefaultPriority).First())
                .ToList();
        }
    }
}
