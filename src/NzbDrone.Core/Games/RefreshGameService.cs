using System;
using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Instrumentation.Extensions;
using NzbDrone.Core.GameMetadata;
using NzbDrone.Core.Games.Commands;
using NzbDrone.Core.Games.Components;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Games
{
    public class RefreshGameService : IExecute<RefreshGameCommand>
    {
        // The scheduled refresh skips games refreshed recently, except those released (or due) within a year,
        // whose release dates and artwork still change often.
        private static readonly TimeSpan StaleAfter = TimeSpan.FromDays(7);

        private readonly IGameService _gameService;
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly IGameExternalIdRepository _externalIdRepository;
        private readonly IGameLookupService _lookupService;
        private readonly IGameComponentService _componentService;
        private readonly IEventAggregator _eventAggregator;
        private readonly Logger _logger;

        public RefreshGameService(IGameService gameService,
                                  IPlatformReleaseService platformReleaseService,
                                  IGameExternalIdRepository externalIdRepository,
                                  IGameLookupService lookupService,
                                  IGameComponentService componentService,
                                  IEventAggregator eventAggregator,
                                  Logger logger)
        {
            _gameService = gameService;
            _platformReleaseService = platformReleaseService;
            _externalIdRepository = externalIdRepository;
            _lookupService = lookupService;
            _componentService = componentService;
            _eventAggregator = eventAggregator;
            _logger = logger;
        }

        public void Execute(RefreshGameCommand message)
        {
            var manual = message.GameIds.Any();
            var games = manual ? _gameService.GetGames(message.GameIds) : _gameService.GetAllGames().Where(ShouldRefresh).OrderBy(g => g.SortTitle).ToList();

            foreach (var game in games)
            {
                try
                {
                    RefreshGame(game);
                }
                catch (GameMetadataException ex)
                {
                    _logger.Error(ex, "Couldn't refresh {0}", game);

                    if (manual && games.Count == 1)
                    {
                        throw;
                    }
                }
            }
        }

        public static bool ShouldRefresh(Game game)
        {
            if (game.LastInfoSync == null || game.LastInfoSync < DateTime.UtcNow - StaleAfter)
            {
                return true;
            }

            var recent = game.FirstReleaseDate == null || Math.Abs((DateTime.UtcNow - game.FirstReleaseDate.Value).TotalDays) < 365;

            return recent && game.LastInfoSync < DateTime.UtcNow.AddHours(-12);
        }

        private void RefreshGame(Game game)
        {
            _logger.ProgressInfo("Updating info for {0}", game.Title);

            var metadata = _lookupService.GetGame(game.MetadataSource, game.MetadataId, bypassCache: true);

            if (metadata == null)
            {
                _logger.Warn("{0} no longer has {1} (id {2}); keeping existing information", game.MetadataSource, game.Title, game.MetadataId);
                return;
            }

            GameMetadataApplier.Apply(game, metadata);

            var releases = _platformReleaseService.GetByGameId(game.Id);

            foreach (var release in releases)
            {
                var platform = metadata.Platforms.FirstOrDefault(p => p.PlatformId == release.PlatformId);

                if (platform != null)
                {
                    release.ReleaseDate = platform.FirstReleaseDate;
                    release.RegionalReleases = platform.RegionalReleases;
                }
            }

            // Only metadata columns are written: the refresh can take a while, and the user may have changed the
            // game's or a release's monitoring, profile or tags meanwhile (adding a game queues a refresh at once).
            _platformReleaseService.UpdateReleaseDates(releases);

            AddExternalIds(game, metadata);
            SyncDlc(game, metadata, releases);

            var updated = _gameService.UpdateGameMetadata(game);
            _eventAggregator.PublishEvent(new GameRefreshedEvent(updated, new List<PlatformRelease>()));
        }

        // DLC comes from IGDB. A game described by another source is looked up on IGDB by its IGDB id, when it
        // has one and IGDB is set up.
        private void SyncDlc(Game game, GameMetadataResult metadata, List<PlatformRelease> releases)
        {
            var source = metadata.Source ?? game.MetadataSource;
            var dlcs = metadata.Dlcs;

            if (dlcs.Empty() && !ExternalIdSources.Igdb.Equals(source, StringComparison.OrdinalIgnoreCase))
            {
                var igdbId = _externalIdRepository.GetByGameId(game.Id).FirstOrDefault(e => e.Source == ExternalIdSources.Igdb)?.ExternalId;

                if (igdbId != null)
                {
                    try
                    {
                        dlcs = _lookupService.GetGame(ExternalIdSources.Igdb, igdbId, bypassCache: true)?.Dlcs ?? dlcs;
                        source = ExternalIdSources.Igdb;
                    }
                    catch (GameMetadataException ex)
                    {
                        _logger.Debug(ex, "Not looking up DLC for {0} on IGDB", game.Title);
                    }
                }
            }

            foreach (var release in releases)
            {
                _componentService.SyncDlc(release, dlcs, source);
            }
        }

        private void AddExternalIds(Game game, GameMetadataResult metadata)
        {
            var newIds = metadata.ExternalIds
                .Where(e => e.Source.IsNotNullOrWhiteSpace() && e.ExternalId.IsNotNullOrWhiteSpace())
                .DistinctBy(e => (e.Source, e.ExternalId))
                .Where(e => _externalIdRepository.Find(e.Source, e.ExternalId) == null)
                .Select(e => new GameExternalId { GameId = game.Id, Source = e.Source, ExternalId = e.ExternalId, Url = e.Url })
                .ToList();

            _externalIdRepository.InsertMany(newIds);
        }
    }
}
