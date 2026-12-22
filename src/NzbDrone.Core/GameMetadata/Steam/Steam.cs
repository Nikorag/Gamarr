using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentValidation.Results;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Http;
using NzbDrone.Core.Games;
using NzbDrone.Core.MediaCover;
using NzbDrone.Core.Platforms;

namespace NzbDrone.Core.GameMetadata.Steam
{
    // The Steam store's public storefront API (store.steampowered.com/api). It needs no key but is rate limited
    // (about 200 app lookups in 5 minutes), and only knows PC games: Windows, macOS and Linux.
    public class Steam : GameMetadataSourceBase<SteamSettings>
    {
        private const string ImageBase = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps";

        private static readonly string[] ReleaseDateFormats = { "MMM d, yyyy", "d MMM, yyyy", "d MMM yyyy", "MMMM d, yyyy", "MMM yyyy", "MMMM yyyy" };
        private static readonly Regex TagRegex = new Regex("<[^>]+>", RegexOptions.Compiled);

        private readonly IPlatformRegistry _platformRegistry;

        public Steam(IHttpClient httpClient,
                     IGameMetadataSourceStatusService statusService,
                     IPlatformRegistry platformRegistry,
                     Logger logger)
            : base(httpClient, statusService, logger)
        {
            _platformRegistry = platformRegistry;
        }

        public override string Name => "Steam";
        public override string SourceKey => ExternalIdSources.Steam;
        protected override TimeSpan RateLimit => TimeSpan.FromMilliseconds(1500);

        public override List<GameMetadataResult> Search(GameSearchRequest request)
        {
            // Steam only has PC games: a search for another platform finds nothing here.
            var steamPlatforms = ProviderPlatformIds(request.PlatformId);

            if (request.PlatformId.IsNotNullOrWhiteSpace() && steamPlatforms.Empty())
            {
                return new List<GameMetadataResult>();
            }

            var response = Execute(Builder("/api/storesearch/").AddQueryParam("term", request.Term).Build());

            if (response.HasHttpError || response.Content.IsNullOrWhiteSpace())
            {
                return new List<GameMetadataResult>();
            }

            using var document = JsonDocument.Parse(response.Content);

            return document.RootElement.Prop("items").Items()
                .Where(i => i.Str("type") == "app" && i.Str("id") != null)
                .Select(i =>
                {
                    var result = NewResult(i.Str("id"), i.Str("name"));
                    AddPlatforms(result, i.Prop("platforms"), null);

                    return result;
                })
                .Where(r => steamPlatforms.Empty() || r.Platforms.Any(p => steamPlatforms.Contains(p.SourcePlatformId)))
                .Take(request.Limit)
                .ToList();
        }

        public override GameMetadataResult GetGame(string sourceId)
        {
            var response = Execute(Builder("/api/appdetails").AddQueryParam("appids", sourceId).Build());

            if (response.HasHttpError || response.Content.IsNullOrWhiteSpace())
            {
                return null;
            }

            using var document = JsonDocument.Parse(response.Content);
            var app = document.RootElement.Prop(sourceId);

            if (app.Str("success") != "true")
            {
                return null;
            }

            return Parse(app.Prop("data"), sourceId);
        }

        protected override IEnumerable<ValidationFailure> TestConnection()
        {
            var validation = Settings.Validate();

            if (!validation.IsValid)
            {
                return validation.Errors;
            }

            var response = Execute(Builder("/api/storesearch/").AddQueryParam("term", "portal").Build());

            if (response.HasHttpError)
            {
                return new[] { new ValidationFailure("StoreUrl", $"The Steam store returned HTTP {(int)response.StatusCode}") };
            }

            return Enumerable.Empty<ValidationFailure>();
        }

        internal GameMetadataResult Parse(JsonElement? data, string sourceId)
        {
            var id = data.Str("steam_appid") ?? sourceId;
            var result = NewResult(id, data.Str("name"));

            result.GameType = data.Str("type") switch
            {
                "game" => GameType.MainGame,
                "dlc" => GameType.Dlc,
                "mod" => GameType.Mod,
                _ => GameType.Unknown
            };
            result.Overview = CleanText(data.Str("short_description"));
            result.FirstReleaseDate = ParseReleaseDate(data.Prop("release_date").Str("date"));
            result.Developers = Names(data.Prop("developers"));
            result.Publishers = Names(data.Prop("publishers"));
            result.Genres = data.Prop("genres").Items().Select(g => g.Str("description")).Where(g => g.IsNotNullOrWhiteSpace()).Distinct().ToList();
            result.GameModes = data.Prop("categories").Items()
                .Select(c => c.Str("description"))
                .Where(c => c is "Single-player" or "Multi-player" or "Co-op" or "Online Co-op" or "Shared/Split Screen" or "MMO")
                .ToList();

            AddPlatforms(result, data.Prop("platforms"), result.FirstReleaseDate);

            var header = data.Str("header_image");
            var background = data.Str("background_raw") ?? data.Str("background");

            if (header != null)
            {
                result.Images.Add(new MediaCover.MediaCover(MediaCoverTypes.Banner, header));
            }

            if (background != null)
            {
                result.Images.Add(new MediaCover.MediaCover(MediaCoverTypes.Fanart, background));
            }

            result.Images.AddRange(data.Prop("screenshots").Items()
                .Select(s => s.Str("path_full"))
                .Where(s => s != null)
                .Take(10)
                .Select(s => new MediaCover.MediaCover(MediaCoverTypes.Screenshot, s)));

            return result;
        }

        private GameMetadataResult NewResult(string id, string title)
        {
            var url = $"https://store.steampowered.com/app/{id}";
            var result = new GameMetadataResult
            {
                Source = SourceKey,
                SourceId = id,
                Url = url,
                Title = CleanText(title),
                GameType = GameType.MainGame
            };

            // Steam's portrait library capsule, the closest it has to box art.
            result.Images.Add(new MediaCover.MediaCover(MediaCoverTypes.Poster, $"{ImageBase}/{id}/library_600x900.jpg"));
            result.ExternalIds.Add(new GameExternalId { Source = SourceKey, ExternalId = id, Url = url });

            return result;
        }

        private static void AddPlatforms(GameMetadataResult result, JsonElement? platforms, DateTime? releaseDate)
        {
            foreach (var platform in new[] { "windows", "mac", "linux" })
            {
                if (platforms.Str(platform) == "true")
                {
                    result.Platforms.Add(new GameMetadataPlatform { SourcePlatformId = platform, FirstReleaseDate = releaseDate });
                }
            }
        }

        private HttpRequestBuilder Builder(string resource)
        {
            return new HttpRequestBuilder(Settings.StoreUrl.TrimEnd('/') + resource)
                .AddQueryParam("l", "english")
                .AddQueryParam("cc", Settings.CountryCode);
        }

        private List<string> ProviderPlatformIds(string platformId)
        {
            var platform = platformId.IsNullOrWhiteSpace() ? null : _platformRegistry.Find(platformId);

            return platform != null && platform.ProviderIds.TryGetValue(SourceKey, out var ids) ? ids : new List<string>();
        }

        private static List<string> Names(JsonElement? values)
        {
            return values.Items().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() : null).Where(v => v.IsNotNullOrWhiteSpace()).Distinct().ToList();
        }

        private static string CleanText(string value)
        {
            return value == null ? null : WebUtility.HtmlDecode(TagRegex.Replace(value, string.Empty)).Trim();
        }

        // Dates are written in English for l=english ("18 Apr, 2011", "Apr 18, 2011"); "Coming soon" and quarters
        // like "Q3 2026" are not dates.
        internal static DateTime? ParseReleaseDate(string value)
        {
            if (value.IsNullOrWhiteSpace())
            {
                return null;
            }

            return DateTime.TryParseExact(value.Trim(), ReleaseDateFormats, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var date) ? date : null;
        }
    }
}
