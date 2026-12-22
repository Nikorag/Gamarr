using System;
using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Common.Cache;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Games;
using NzbDrone.Core.Platforms;

namespace NzbDrone.Core.GameMetadata
{
    public interface IGameLookupService
    {
        List<GameMetadataResult> Search(string term);
        List<GameMetadataResult> Search(string title, string platformId);
        GameMetadataResult GetGame(string source, string sourceId, bool bypassCache = false);
    }

    // Searches the configured metadata sources in priority order, failing over when one is
    // unavailable, and normalises source platform ids through the platform registry.
    public class GameLookupService : IGameLookupService
    {
        private static readonly TimeSpan SearchCacheLifetime = TimeSpan.FromMinutes(30);
        private static readonly TimeSpan GameCacheLifetime = TimeSpan.FromHours(6);

        private readonly IGameMetadataSourceFactory _sourceFactory;
        private readonly IPlatformRegistry _platformRegistry;
        private readonly ICached<List<GameMetadataResult>> _searchCache;
        private readonly ICached<GameMetadataResult> _gameCache;
        private readonly Logger _logger;

        public GameLookupService(IGameMetadataSourceFactory sourceFactory, IPlatformRegistry platformRegistry, ICacheManager cacheManager, Logger logger)
        {
            _sourceFactory = sourceFactory;
            _platformRegistry = platformRegistry;
            _searchCache = cacheManager.GetCache<List<GameMetadataResult>>(GetType(), "search");
            _gameCache = cacheManager.GetCache<GameMetadataResult>(GetType(), "game");
            _logger = logger;
        }

        public List<GameMetadataResult> Search(string term)
        {
            return Search(GameSearchQuery.Parse(term, _platformRegistry));
        }

        public List<GameMetadataResult> Search(string title, string platformId)
        {
            return Search(GameSearchQuery.ForPlatform(title, platformId));
        }

        private List<GameMetadataResult> Search(GameSearchQuery query)
        {
            if (query.IsIdLookup)
            {
                var game = GetGame(query.Source, query.SourceId);

                return game == null ? new List<GameMetadataResult>() : new List<GameMetadataResult> { game };
            }

            if (query.RawTerm.IsNullOrWhiteSpace())
            {
                return new List<GameMetadataResult>();
            }

            var sources = _sourceFactory.SearchEnabled();

            if (sources.Empty())
            {
                throw new GameMetadataException("No metadata source is enabled for search. Add one under Settings > Metadata Sources.");
            }

            var failures = new List<Exception>();

            foreach (var source in sources)
            {
                try
                {
                    var results = _searchCache.Get($"{source.Definition.Id}:{query.PlatformId}:{query.IsPlatformOnly}:{query.RawTerm.ToLowerInvariant()}", () => SearchSource(source, query), SearchCacheLifetime);

                    return Rank(results, query);
                }
                catch (GameMetadataSourceUnavailableException ex)
                {
                    _logger.Warn(ex, "Metadata source {0} failed, trying the next one", source.Definition.Name);
                    failures.Add(ex);
                }
            }

            throw new GameMetadataException("All metadata sources failed: " + string.Join("; ", failures.Select(f => f.Message)), failures.Last());
        }

        public GameMetadataResult GetGame(string source, string sourceId, bool bypassCache = false)
        {
            var provider = _sourceFactory.RefreshEnabled().Concat(_sourceFactory.SearchEnabled())
                .FirstOrDefault(s => s.SourceKey.Equals(source, StringComparison.OrdinalIgnoreCase));

            if (provider == null)
            {
                throw new GameMetadataException($"No enabled metadata source for '{source}'");
            }

            var key = $"{provider.SourceKey}:{sourceId}";

            if (bypassCache)
            {
                _gameCache.Remove(key);
            }

            return _gameCache.Get(key, () => Normalise(provider, provider.GetGame(sourceId)), GameCacheLifetime);
        }

        private List<GameMetadataResult> SearchSource(IGameMetadataSource source, GameSearchQuery query)
        {
            var results = query.IsPlatformOnly
                ? new List<GameMetadataResult>()
                : source.Search(new GameSearchRequest { Term = query.RawTerm }).Select(r => Normalise(source, r)).ToList();

            // "mario kart n64" rarely matches as typed: also search the title alone, restricted to the platform.
            if (query.PlatformId != null)
            {
                var platformResults = source.Search(new GameSearchRequest { Term = query.TermWithoutPlatform, PlatformId = query.PlatformId })
                                            .Select(r => Normalise(source, r))
                                            .Where(r => r.Platforms.Any(p => p.PlatformId == query.PlatformId));

                results = results.Concat(platformResults).ToList();
            }

            return results.DistinctBy(r => r.SourceId).ToList();
        }

        private GameMetadataResult Normalise(IGameMetadataSource source, GameMetadataResult result)
        {
            if (result == null)
            {
                return null;
            }

            result.Source = source.SourceKey;

            foreach (var platform in result.Platforms.Where(p => p.PlatformId == null))
            {
                platform.PlatformId = _platformRegistry.FindByProviderId(source.SourceKey, platform.SourcePlatformId)?.Id;
            }

            foreach (var dlc in result.Dlcs)
            {
                dlc.PlatformIds = dlc.SourcePlatformIds
                    .Select(p => _platformRegistry.FindByProviderId(source.SourceKey, p)?.Id)
                    .Where(p => p != null)
                    .Distinct()
                    .ToList();
            }

            foreach (var title in result.AlternativeTitles)
            {
                title.CleanTitle ??= GameTitleNormalizer.Clean(title.Title);
            }

            return result;
        }

        // Exact title matches (on the whole term or the term without its platform) first, then the source's own order.
        private static List<GameMetadataResult> Rank(List<GameMetadataResult> results, GameSearchQuery query)
        {
            var cleanTerm = GameTitleNormalizer.Clean(query.RawTerm);
            var cleanTitleOnly = GameTitleNormalizer.Clean(query.TermWithoutPlatform);

            return results.Select((r, i) => (Result: r, Index: i))
                          .OrderByDescending(x => Score(x.Result, cleanTerm, cleanTitleOnly, query.PlatformId))
                          .ThenBy(x => x.Index)
                          .Select(x => x.Result)
                          .ToList();
        }

        private static int Score(GameMetadataResult result, string cleanTerm, string cleanTitleOnly, string platformId)
        {
            var titles = result.AlternativeTitles.Select(t => t.CleanTitle).Append(GameTitleNormalizer.Clean(result.Title)).ToList();

            if (titles.Contains(cleanTerm))
            {
                return 2;
            }

            if (platformId != null && titles.Contains(cleanTitleOnly) && result.Platforms.Any(p => p.PlatformId == platformId))
            {
                return 2;
            }

            return 0;
        }
    }
}
