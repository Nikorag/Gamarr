using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentValidation.Results;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Http;
using NzbDrone.Core.Games;
using NzbDrone.Core.MediaCover;
using NzbDrone.Core.Platforms;

namespace NzbDrone.Core.GameMetadata.Rawg
{
    // RAWG (api.rawg.io). Needs a free API key with a monthly request allowance. RAWG's terms ask for a link back
    // to rawg.io wherever its data is shown: every RAWG game keeps its rawg.io page as an external link.
    public class Rawg : GameMetadataSourceBase<RawgSettings>
    {
        private static readonly Regex SteamAppRegex = new Regex(@"store\.steampowered\.com/app/(?<id>\d+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private readonly IPlatformRegistry _platformRegistry;

        public Rawg(IHttpClient httpClient,
                    IGameMetadataSourceStatusService statusService,
                    IPlatformRegistry platformRegistry,
                    Logger logger)
            : base(httpClient, statusService, logger)
        {
            _platformRegistry = platformRegistry;
        }

        public override string Name => "RAWG";
        public override string SourceKey => ExternalIdSources.Rawg;
        protected override TimeSpan RateLimit => TimeSpan.FromMilliseconds(500);

        public override List<GameMetadataResult> Search(GameSearchRequest request)
        {
            var builder = Builder("/games")
                .AddQueryParam("search", request.Term)
                .AddQueryParam("search_precise", "true")
                .AddQueryParam("page_size", request.Limit);

            if (request.PlatformId.IsNotNullOrWhiteSpace())
            {
                var platformIds = ProviderPlatformIds(request.PlatformId);

                // A platform RAWG doesn't list (arcade, MSX...) can't be searched here.
                if (platformIds.Empty())
                {
                    return new List<GameMetadataResult>();
                }

                builder.AddQueryParam("platforms", string.Join(",", platformIds));
            }

            var response = Execute(builder.Build());

            if (response.HasHttpError || response.Content.IsNullOrWhiteSpace())
            {
                return new List<GameMetadataResult>();
            }

            using var document = JsonDocument.Parse(response.Content);

            return document.RootElement.Prop("results").Items()
                .Select(g => Parse(g))
                .Where(g => g.SourceId != null)
                .Take(request.Limit)
                .ToList();
        }

        public override GameMetadataResult GetGame(string sourceId)
        {
            var response = Execute(Builder($"/games/{Uri.EscapeDataString(sourceId)}").Build());

            if (response.HasHttpError || response.Content.IsNullOrWhiteSpace())
            {
                return null;
            }

            using var document = JsonDocument.Parse(response.Content);

            // An unknown id comes back as {"detail": "Not found."}.
            if (document.RootElement.Str("id") == null)
            {
                return null;
            }

            var result = Parse(document.RootElement);
            result.Dlcs = GetAdditions(result.SourceId);

            return result;
        }

        protected override IEnumerable<ValidationFailure> TestConnection()
        {
            var validation = Settings.Validate();

            if (!validation.IsValid)
            {
                return validation.Errors;
            }

            var response = Execute(Builder("/genres").AddQueryParam("page_size", 1).Build());

            if (response.HasHttpError)
            {
                return new[] { new ValidationFailure("ApiKey", $"RAWG returned HTTP {(int)response.StatusCode}") };
            }

            return Enumerable.Empty<ValidationFailure>();
        }

        // Search results and game details share one shape; details add the description, companies and stores.
        internal GameMetadataResult Parse(JsonElement game)
        {
            var id = game.Str("id");
            var slug = game.Str("slug");
            var url = slug != null ? $"https://rawg.io/games/{slug}" : $"https://rawg.io/games/{id}";
            var released = game.Str("tba") == "true" ? null : ParseDate(game.Str("released"));

            var result = new GameMetadataResult
            {
                Source = SourceKey,
                SourceId = id,
                Url = url,
                Slug = slug,
                Title = game.Str("name"),
                Overview = game.Str("description_raw")?.Trim(),
                GameType = GameType.MainGame,
                FirstReleaseDate = released,
                Developers = Names(game.Prop("developers")),
                Publishers = Names(game.Prop("publishers")),
                Genres = Names(game.Prop("genres"))
            };

            result.AlternativeTitles = game.Prop("alternative_names").Items()
                .Select(a => a.ValueKind == JsonValueKind.String ? a.GetString() : null)
                .Where(a => a.IsNotNullOrWhiteSpace() && a != result.Title)
                .Select(a => new GameAlternativeTitle { Title = a, CleanTitle = GameTitleNormalizer.Clean(a) })
                .DistinctBy(a => a.CleanTitle)
                .ToList();

            result.Platforms = game.Prop("platforms").Items()
                .Where(p => p.Prop("platform").Str("id") != null)
                .Select(p => new GameMetadataPlatform
                {
                    SourcePlatformId = p.Prop("platform").Str("id"),
                    SourcePlatformName = p.Prop("platform").Str("name"),
                    FirstReleaseDate = ParseDate(p.Str("released_at")) ?? released
                })
                .ToList();

            // RAWG has no box art: its background image is landscape key art.
            var background = game.Str("background_image");

            if (background != null)
            {
                result.Images.Add(new MediaCover.MediaCover(MediaCoverTypes.Fanart, background));
            }

            result.Images.AddRange(game.Prop("short_screenshots").Items()
                .Select(s => s.Str("image"))
                .Where(s => s != null && s != background)
                .Take(10)
                .Select(s => new MediaCover.MediaCover(MediaCoverTypes.Screenshot, s)));

            if (id != null)
            {
                result.ExternalIds.Add(new GameExternalId { Source = SourceKey, ExternalId = id, Url = url });
            }

            var steamUrl = game.Prop("stores").Items().Select(s => s.Str("url")).FirstOrDefault(u => u != null && SteamAppRegex.IsMatch(u));

            if (steamUrl != null)
            {
                var steamId = SteamAppRegex.Match(steamUrl).Groups["id"].Value;
                result.ExternalIds.Add(new GameExternalId { Source = ExternalIdSources.Steam, ExternalId = steamId, Url = $"https://store.steampowered.com/app/{steamId}" });
            }

            return result;
        }

        // DLC and expansions are RAWG "additions". A failure here leaves the game without DLC, not unfound.
        private List<GameMetadataDlc> GetAdditions(string id)
        {
            try
            {
                var response = Execute(Builder($"/games/{id}/additions").AddQueryParam("page_size", 40).Build());

                if (response.HasHttpError || response.Content.IsNullOrWhiteSpace())
                {
                    return new List<GameMetadataDlc>();
                }

                using var document = JsonDocument.Parse(response.Content);

                return document.RootElement.Prop("results").Items()
                    .Where(a => a.Str("id") != null && a.Str("name") != null)
                    .Select(a => new GameMetadataDlc
                    {
                        SourceId = a.Str("id"),
                        Title = a.Str("name"),
                        ReleaseDate = ParseDate(a.Str("released")),
                        SourcePlatformIds = a.Prop("platforms").Items().Select(p => p.Prop("platform").Str("id")).Where(p => p != null).ToList()
                    })
                    .ToList();
            }
            catch (Exception ex) when (ex is GameMetadataException or HttpException or JsonException)
            {
                _logger.Debug(ex, "Unable to load RAWG additions for {0}", id);
                return new List<GameMetadataDlc>();
            }
        }

        private HttpRequestBuilder Builder(string resource)
        {
            return new HttpRequestBuilder(Settings.ApiUrl.TrimEnd('/') + resource)
                .AddQueryParam("key", Settings.ApiKey);
        }

        private List<string> ProviderPlatformIds(string platformId)
        {
            var platform = _platformRegistry.Find(platformId);

            return platform != null && platform.ProviderIds.TryGetValue(SourceKey, out var ids) ? ids : new List<string>();
        }

        private static List<string> Names(JsonElement? values)
        {
            return values.Items().Select(v => v.Str("name")).Where(v => v.IsNotNullOrWhiteSpace()).Distinct().ToList();
        }

        private static DateTime? ParseDate(string value)
        {
            return DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var date) ? date : null;
        }
    }
}
