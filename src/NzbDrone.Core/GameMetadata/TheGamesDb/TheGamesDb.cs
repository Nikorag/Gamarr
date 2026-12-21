using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using FluentValidation.Results;
using NLog;
using NzbDrone.Common.Cache;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Http;
using NzbDrone.Core.Games;
using NzbDrone.Core.MediaCover;
using NzbDrone.Core.Platforms;

namespace NzbDrone.Core.GameMetadata.TheGamesDb
{
    // TheGamesDB (api.thegamesdb.net). Each TheGamesDB "game" is one title on one platform.
    // Keys carry a monthly request allowance, so genre/company lookups are cached for a day.
    public class TheGamesDb : GameMetadataSourceBase<TheGamesDbSettings>
    {
        private const string GameFields = "players,publishers,genres,overview,platform,alternates";

        private readonly IPlatformRegistry _platformRegistry;
        private readonly ICached<Dictionary<string, string>> _lookupCache;

        public TheGamesDb(IHttpClient httpClient,
                          IGameMetadataSourceStatusService statusService,
                          IPlatformRegistry platformRegistry,
                          ICacheManager cacheManager,
                          Logger logger)
            : base(httpClient, statusService, logger)
        {
            _platformRegistry = platformRegistry;
            _lookupCache = cacheManager.GetCache<Dictionary<string, string>>(GetType(), "lookups");
        }

        public override string Name => "TheGamesDB";
        public override string SourceKey => ExternalIdSources.TheGamesDb;
        protected override TimeSpan RateLimit => TimeSpan.FromMilliseconds(500);

        public override List<GameMetadataResult> Search(GameSearchRequest request)
        {
            var builder = Builder("/v1.1/Games/ByGameName")
                .AddQueryParam("name", request.Term)
                .AddQueryParam("fields", GameFields)
                .AddQueryParam("include", "boxart");

            var platformIds = ProviderPlatformIds(request.PlatformId);

            if (platformIds.Any())
            {
                builder.AddQueryParam("filter[platform]", string.Join(",", platformIds));
            }

            return Parse(Execute(builder.Build())).Take(request.Limit).ToList();
        }

        public override GameMetadataResult GetGame(string sourceId)
        {
            var request = Builder("/v1/Games/ByGameID")
                .AddQueryParam("id", sourceId)
                .AddQueryParam("fields", GameFields)
                .AddQueryParam("include", "boxart")
                .Build();

            return Parse(Execute(request)).FirstOrDefault();
        }

        protected override IEnumerable<ValidationFailure> TestConnection()
        {
            var validation = Settings.Validate();

            if (!validation.IsValid)
            {
                return validation.Errors;
            }

            var response = Execute(Builder("/v1/Platforms/ByPlatformID").AddQueryParam("id", "3").Build());

            if (response.HasHttpError)
            {
                return new[] { new ValidationFailure("ApiKey", $"TheGamesDB returned HTTP {(int)response.StatusCode}") };
            }

            return Enumerable.Empty<ValidationFailure>();
        }

        internal List<GameMetadataResult> Parse(HttpResponse response)
        {
            if (response.HasHttpError || response.Content.IsNullOrWhiteSpace())
            {
                return new List<GameMetadataResult>();
            }

            using var document = JsonDocument.Parse(response.Content);
            var root = document.RootElement;

            var boxart = root.Prop("include").Prop("boxart");
            var imageBase = boxart.Prop("base_url").Prop("large").Str() ?? boxart.Prop("base_url").Prop("original").Str();
            var boxartData = boxart.Prop("data");

            return root.Prop("data").Prop("games").Items().Select(game =>
            {
                var id = game.Str("id");
                var platformId = game.Str("platform");
                var releaseDate = ParseDate(game.Str("release_date"));

                var result = new GameMetadataResult
                {
                    Source = SourceKey,
                    SourceId = id,
                    Url = $"https://thegamesdb.net/game.php?id={id}",
                    Title = game.Str("game_title"),
                    Overview = game.Str("overview"),
                    GameType = GameType.MainGame,
                    FirstReleaseDate = releaseDate,
                    Developers = Lookup("Developers", "developers", game.Prop("developers")),
                    Publishers = Lookup("Publishers", "publishers", game.Prop("publishers")),
                    Genres = Lookup("Genres", "genres", game.Prop("genres"))
                };

                result.AlternativeTitles = game.Prop("alternates").Items()
                    .Select(a => a.ValueKind == JsonValueKind.String ? a.GetString() : null)
                    .Where(a => a.IsNotNullOrWhiteSpace() && a != result.Title)
                    .Select(a => new GameAlternativeTitle { Title = a, CleanTitle = GameTitleNormalizer.Clean(a) })
                    .DistinctBy(a => a.CleanTitle)
                    .ToList();

                if (platformId != null)
                {
                    result.Platforms.Add(new GameMetadataPlatform { SourcePlatformId = platformId, FirstReleaseDate = releaseDate });
                }

                var front = boxartData.Prop(id).Items().FirstOrDefault(b => b.Str("side") == "front");

                if (imageBase != null && front.ValueKind == JsonValueKind.Object)
                {
                    result.Images.Add(new MediaCover.MediaCover(MediaCoverTypes.Poster, imageBase + front.Str("filename")));
                }

                result.ExternalIds.Add(new GameExternalId { Source = SourceKey, ExternalId = id, Url = result.Url });

                return result;
            }).ToList();
        }

        // Developers, publishers and genres come back as ids; resolve them through cached lookup tables.
        private List<string> Lookup(string resource, string key, JsonElement? ids)
        {
            var values = ids.Items().Select(i => i.ValueKind == JsonValueKind.Number ? i.GetRawText() : i.ValueKind == JsonValueKind.String ? i.GetString() : null).Where(i => i != null).ToList();

            if (values.Empty())
            {
                return new List<string>();
            }

            Dictionary<string, string> table;

            try
            {
                table = _lookupCache.Get(resource, () => FetchLookup(resource, key), TimeSpan.FromDays(1));
            }
            catch (Exception ex) when (ex is GameMetadataException or HttpException)
            {
                _logger.Debug(ex, "Unable to load TheGamesDB {0}", resource);
                return new List<string>();
            }

            return values.Select(v => table.GetValueOrDefault(v)).Where(v => v != null).Distinct().ToList();
        }

        private Dictionary<string, string> FetchLookup(string resource, string key)
        {
            var response = Execute(Builder($"/v1/{resource}").Build());

            if (response.HasHttpError)
            {
                return new Dictionary<string, string>();
            }

            using var document = JsonDocument.Parse(response.Content);

            return document.RootElement.Prop("data").Prop(key).Items()
                .Where(i => i.Str("id") != null)
                .GroupBy(i => i.Str("id"))
                .ToDictionary(g => g.Key, g => g.First().Str("name"));
        }

        private HttpRequestBuilder Builder(string resource)
        {
            return new HttpRequestBuilder(Settings.ApiUrl.TrimEnd('/') + resource)
                .AddQueryParam("apikey", Settings.ApiKey);
        }

        private List<string> ProviderPlatformIds(string platformId)
        {
            var platform = _platformRegistry.Find(platformId);

            return platform != null && platform.ProviderIds.TryGetValue(SourceKey, out var ids) ? ids : new List<string>();
        }

        private static DateTime? ParseDate(string value)
        {
            return DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var date) ? date : null;
        }
    }
}
