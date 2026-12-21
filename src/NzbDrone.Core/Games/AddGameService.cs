using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Net;
using System.Text.RegularExpressions;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Exceptions;
using NzbDrone.Core.GameMetadata;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Platforms;

namespace NzbDrone.Core.Games
{
    public class AddPlatformReleaseOptions
    {
        public string PlatformId { get; set; }
        public string Edition { get; set; }
    }

    public class AddGameOptions
    {
        public AddGameOptions()
        {
            Platforms = new List<AddPlatformReleaseOptions>();
            PreferredRegions = new List<Region>();
            PreferredLanguages = new List<Language>();
            Tags = new HashSet<int>();
            Monitored = true;
        }

        public string Source { get; set; }
        public string SourceId { get; set; }
        public List<AddPlatformReleaseOptions> Platforms { get; set; }
        public bool Monitored { get; set; }
        public int QualityProfileId { get; set; }
        public string RootFolderPath { get; set; }
        public VariantMonitoring VariantMonitoring { get; set; }
        public List<Region> PreferredRegions { get; set; }
        public List<Language> PreferredLanguages { get; set; }
        public HashSet<int> Tags { get; set; }
        public bool SearchOnAdd { get; set; }
    }

    public class AddGameResult
    {
        public Game Game { get; set; }
        public bool GameCreated { get; set; }
        public List<PlatformRelease> PlatformReleases { get; set; }
    }

    public interface IAddGameService
    {
        AddGameResult AddGame(AddGameOptions options);
    }

    // Adds a game from a metadata source, or new platforms to a game already in the library.
    // A game is matched to the library by its metadata id or any external id it shares, so adding the
    // same title from IGDB and later from ScreenScraper does not create a duplicate.
    public class AddGameService : IAddGameService
    {
        private static readonly Regex SlugInvalid = new(@"[^a-z0-9]+", RegexOptions.Compiled);

        private readonly IGameService _gameService;
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly IGameExternalIdRepository _externalIdRepository;
        private readonly IGameLookupService _lookupService;
        private readonly IPlatformRegistry _platformRegistry;
        private readonly IEventAggregator _eventAggregator;
        private readonly Logger _logger;

        public AddGameService(IGameService gameService,
                              IPlatformReleaseService platformReleaseService,
                              IGameExternalIdRepository externalIdRepository,
                              IGameLookupService lookupService,
                              IPlatformRegistry platformRegistry,
                              IEventAggregator eventAggregator,
                              Logger logger)
        {
            _gameService = gameService;
            _platformReleaseService = platformReleaseService;
            _externalIdRepository = externalIdRepository;
            _lookupService = lookupService;
            _platformRegistry = platformRegistry;
            _eventAggregator = eventAggregator;
            _logger = logger;
        }

        public AddGameResult AddGame(AddGameOptions options)
        {
            if (options.Source.IsNullOrWhiteSpace() || options.SourceId.IsNullOrWhiteSpace())
            {
                throw new NzbDroneClientException(HttpStatusCode.BadRequest, "A metadata source and id are required");
            }

            var requested = options.Platforms
                .Select(p => new AddPlatformReleaseOptions { PlatformId = p.PlatformId, Edition = p.Edition.IsNullOrWhiteSpace() ? null : p.Edition.Trim() })
                .DistinctBy(p => (p.PlatformId, p.Edition))
                .ToList();

            if (requested.Empty())
            {
                throw new NzbDroneClientException(HttpStatusCode.BadRequest, "Choose at least one platform");
            }

            var unknown = requested.Where(p => _platformRegistry.Find(p.PlatformId) == null).Select(p => p.PlatformId).ToList();

            if (unknown.Any())
            {
                throw new NzbDroneClientException(HttpStatusCode.BadRequest, "Unknown platform: {0}", string.Join(", ", unknown));
            }

            var metadata = _lookupService.GetGame(options.Source, options.SourceId);

            if (metadata == null)
            {
                throw new NzbDroneClientException(HttpStatusCode.NotFound, "{0} has no game with id {1}", options.Source, options.SourceId);
            }

            var game = FindExisting(metadata);
            var created = game == null;

            if (game != null)
            {
                var duplicates = requested.Where(p => _platformReleaseService.Find(game.Id, p.PlatformId, p.Edition) != null).ToList();

                if (duplicates.Any())
                {
                    throw new NzbDroneClientException(HttpStatusCode.Conflict,
                        "{0} is already in the library on {1}",
                        game.Title,
                        string.Join(", ", duplicates.Select(d => _platformRegistry.Get(d.PlatformId).Name + (d.Edition == null ? string.Empty : $" ({d.Edition})"))));
                }
            }
            else
            {
                game = CreateGame(metadata, options);
            }

            var releases = requested.Select(p => CreateRelease(game, metadata, p, options)).ToList();

            if (created)
            {
                _eventAggregator.PublishEvent(new GameAddedEvent(game));
            }

            foreach (var release in releases)
            {
                _logger.Info("Added {0} on {1}", game.Title, release.PlatformId);
                _eventAggregator.PublishEvent(new PlatformReleaseAddedEvent(release, options.SearchOnAdd));
            }

            return new AddGameResult { Game = game, GameCreated = created, PlatformReleases = releases };
        }

        private Game FindExisting(GameMetadataResult metadata)
        {
            return _gameService.FindByMetadataId(metadata.Source, metadata.SourceId)
                ?? metadata.ExternalIds.Select(e => _gameService.FindByExternalId(e.Source, e.ExternalId)).FirstOrDefault(g => g != null);
        }

        private Game CreateGame(GameMetadataResult metadata, AddGameOptions options)
        {
            var game = new Game
            {
                MetadataSource = metadata.Source,
                MetadataId = metadata.SourceId,
                Monitored = options.Monitored,
                Tags = options.Tags,
                Added = DateTime.UtcNow
            };

            GameMetadataApplier.Apply(game, metadata);
            game.TitleSlug = UniqueSlug(metadata.Slug.IsNullOrWhiteSpace() ? game.Title : metadata.Slug, game.Year);

            _gameService.InsertGame(game);

            var externalIds = metadata.ExternalIds
                .Append(new GameExternalId { Source = metadata.Source, ExternalId = metadata.SourceId, Url = metadata.Url })
                .DistinctBy(e => (e.Source, e.ExternalId))
                .Where(e => _externalIdRepository.Find(e.Source, e.ExternalId) == null)
                .Select(e => new GameExternalId { GameId = game.Id, Source = e.Source, ExternalId = e.ExternalId, Url = e.Url })
                .ToList();

            _externalIdRepository.InsertMany(externalIds);

            return game;
        }

        private PlatformRelease CreateRelease(Game game, GameMetadataResult metadata, AddPlatformReleaseOptions requested, AddGameOptions options)
        {
            var platformMetadata = metadata.Platforms.FirstOrDefault(p => p.PlatformId == requested.PlatformId);

            if (platformMetadata == null)
            {
                _logger.Debug("{0} does not list {1} for {2}; adding it as requested", metadata.Source, requested.PlatformId, game.Title);
            }

            var release = new PlatformRelease
            {
                GameId = game.Id,
                PlatformId = requested.PlatformId,
                Edition = requested.Edition,
                ReleaseDate = platformMetadata?.FirstReleaseDate,
                RegionalReleases = platformMetadata?.RegionalReleases ?? new List<RegionalRelease>(),
                Monitored = options.Monitored,
                VariantMonitoring = options.VariantMonitoring,
                PreferredRegions = options.PreferredRegions,
                PreferredLanguages = options.PreferredLanguages,
                QualityProfileId = options.QualityProfileId,
                RootFolderPath = options.RootFolderPath,
                Status = GameStatus.Missing,
                Tags = options.Tags,
                Added = DateTime.UtcNow
            };

            return _platformReleaseService.Insert(release);
        }

        private string UniqueSlug(string source, int year)
        {
            var slug = SlugInvalid.Replace(source.RemoveAccent().ToLowerInvariant(), "-").Trim('-');

            if (slug.IsNullOrWhiteSpace())
            {
                slug = "game";
            }

            if (!_gameService.TitleSlugInUse(slug))
            {
                return slug;
            }

            if (year > 0 && !_gameService.TitleSlugInUse($"{slug}-{year}"))
            {
                return $"{slug}-{year}";
            }

            for (var i = 2; ; i++)
            {
                if (!_gameService.TitleSlugInUse($"{slug}-{i}"))
                {
                    return $"{slug}-{i}";
                }
            }
        }
    }

    // Copies source metadata onto a game; shared by add and refresh.
    public static class GameMetadataApplier
    {
        // The columns Apply sets. Refresh writes only these, so it never overwrites the user's settings.
        public static readonly Expression<Func<Game, object>>[] Fields =
        {
            g => g.Title,
            g => g.CleanTitle,
            g => g.SortTitle,
            g => g.Overview,
            g => g.GameType,
            g => g.FirstReleaseDate,
            g => g.Year,
            g => g.AlternativeTitles,
            g => g.Developers,
            g => g.Publishers,
            g => g.Genres,
            g => g.GameModes,
            g => g.Franchises,
            g => g.Images,
            g => g.LastInfoSync
        };

        public static void Apply(Game game, GameMetadataResult metadata)
        {
            game.Title = metadata.Title;
            game.CleanTitle = GameTitleNormalizer.Clean(metadata.Title);
            game.SortTitle = GameTitleNormalizer.SortTitle(metadata.Title);
            game.Overview = metadata.Overview;
            game.GameType = metadata.GameType;
            game.FirstReleaseDate = metadata.FirstReleaseDate;
            game.Year = metadata.Year;
            game.AlternativeTitles = metadata.AlternativeTitles;
            game.Developers = metadata.Developers;
            game.Publishers = metadata.Publishers;
            game.Genres = metadata.Genres;
            game.GameModes = metadata.GameModes;
            game.Franchises = metadata.Franchises;
            game.Images = metadata.Images;
            game.LastInfoSync = DateTime.UtcNow;
        }
    }
}
