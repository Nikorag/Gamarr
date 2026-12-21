using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.Json;
using FluentValidation.Results;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Http;
using NzbDrone.Core.Games;
using NzbDrone.Core.MediaCover;
using NzbDrone.Core.Platforms;

namespace NzbDrone.Core.GameMetadata.ScreenScraper
{
    // ScreenScraper (api.screenscraper.fr/api2). Strong on retro platforms, regional titles and box art.
    // One ScreenScraper game is one title on one system.
    public class ScreenScraper : GameMetadataSourceBase<ScreenScraperSettings>
    {
        // Preferred order when a field is given per region.
        private static readonly string[] RegionPreference = { "wor", "us", "eu", "uk", "ss", "jp" };

        private readonly IPlatformRegistry _platformRegistry;

        public ScreenScraper(IHttpClient httpClient, IGameMetadataSourceStatusService statusService, IPlatformRegistry platformRegistry, Logger logger)
            : base(httpClient, statusService, logger)
        {
            _platformRegistry = platformRegistry;
        }

        public override string Name => "ScreenScraper";
        public override string SourceKey => ExternalIdSources.ScreenScraper;

        // Anonymous/basic accounts get one request thread; stay well inside it.
        protected override TimeSpan RateLimit => TimeSpan.FromSeconds(1.2);

        public override List<GameMetadataResult> Search(GameSearchRequest request)
        {
            var builder = Builder("jeuRecherche.php").AddQueryParam("recherche", request.Term);
            var systemId = ProviderPlatformIds(request.PlatformId).FirstOrDefault();

            if (systemId != null)
            {
                builder.AddQueryParam("systemeid", systemId);
            }

            using var document = Fetch(builder.Build());

            if (document == null)
            {
                return new List<GameMetadataResult>();
            }

            return document.RootElement.Prop("response").Prop("jeux").Items()
                           .Select(Map)
                           .Where(r => r != null)
                           .Take(request.Limit)
                           .ToList();
        }

        public override GameMetadataResult GetGame(string sourceId)
        {
            using var document = Fetch(Builder("jeuInfos.php").AddQueryParam("gameid", sourceId).Build());

            var game = document?.RootElement.Prop("response").Prop("jeu");

            return game == null ? null : Map(game.Value);
        }

        protected override IEnumerable<ValidationFailure> TestConnection()
        {
            var validation = Settings.Validate();

            if (!validation.IsValid)
            {
                return validation.Errors;
            }

            using var document = Fetch(Builder(Settings.Username.IsNotNullOrWhiteSpace() ? "ssuserInfos.php" : "systemesListe.php").Build());

            if (document == null)
            {
                return new[] { new ValidationFailure(string.Empty, "ScreenScraper returned no data") };
            }

            return Enumerable.Empty<ValidationFailure>();
        }

        internal GameMetadataResult Map(JsonElement game)
        {
            var id = game.Str("id");

            if (id.IsNullOrWhiteSpace() || id == "0")
            {
                return null;
            }

            var names = game.Prop("noms").Items().Select(n => (Region: n.Str("region"), Text: n.Str("text"))).Where(n => n.Text.IsNotNullOrWhiteSpace()).ToList();
            var title = Preferred(names) ?? game.Prop("nom").Str();

            if (title.IsNullOrWhiteSpace())
            {
                return null;
            }

            var dates = game.Prop("dates").Items().Select(d => (Region: d.Str("region"), Date: ParseDate(d.Str("text")))).Where(d => d.Date.HasValue).ToList();
            var systemId = game.Prop("systeme").Str("id");

            var result = new GameMetadataResult
            {
                Source = SourceKey,
                SourceId = id,
                Url = $"https://www.screenscraper.fr/gameinfos.php?gameid={id}",
                Title = title,
                Overview = Localised(game.Prop("synopsis")),
                GameType = GameType.MainGame,
                FirstReleaseDate = dates.Select(d => d.Date).Min(),
                Developers = Text(game.Prop("developpeur")),
                Publishers = Text(game.Prop("editeur")),
                Genres = game.Prop("genres").Items().Select(g => Localised(g.Prop("noms"))).Where(g => g != null).Distinct().ToList()
            };

            result.AlternativeTitles = names
                .Where(n => n.Text != title)
                .Select(n => new GameAlternativeTitle { Title = n.Text, CleanTitle = GameTitleNormalizer.Clean(n.Text), Region = MapRegion(n.Region) })
                .DistinctBy(t => t.CleanTitle)
                .ToList();

            if (systemId != null)
            {
                result.Platforms.Add(new GameMetadataPlatform
                {
                    SourcePlatformId = systemId,
                    SourcePlatformName = game.Prop("systeme").Str("text"),
                    FirstReleaseDate = result.FirstReleaseDate,
                    RegionalReleases = dates.GroupBy(d => MapRegion(d.Region))
                                            .Select(g => new RegionalRelease { Region = g.Key, ReleaseDate = g.Min(d => d.Date) })
                                            .ToList()
                });
            }

            var medias = game.Prop("medias").Items().ToList();
            AddMedia(result, medias, "box-2D", MediaCoverTypes.Poster);
            AddMedia(result, medias, "fanart", MediaCoverTypes.Fanart);
            AddMedia(result, medias, "ss", MediaCoverTypes.Screenshot);
            AddMedia(result, medias, "wheel", MediaCoverTypes.Clearlogo);

            result.ExternalIds.Add(new GameExternalId { Source = SourceKey, ExternalId = id, Url = result.Url });

            return result;
        }

        private JsonDocument Fetch(HttpRequest request)
        {
            HttpResponse response;

            try
            {
                response = Execute(request);
            }
            catch (HttpException ex) when ((int)ex.Response.StatusCode is 423 or 426 or 430 or 431)
            {
                // 423 API closed, 426 software blocked, 430/431 quota exhausted.
                throw new GameMetadataSourceUnavailableException(Name, $"HTTP {(int)ex.Response.StatusCode}: {ex.Response.Content?.Trim()}", ex);
            }

            if (response.StatusCode == HttpStatusCode.NotFound || response.Content.IsNullOrWhiteSpace())
            {
                return null;
            }

            try
            {
                return JsonDocument.Parse(response.Content);
            }
            catch (JsonException ex)
            {
                // ScreenScraper answers some errors with plain text and a 200 status.
                throw new GameMetadataException($"ScreenScraper returned an unexpected response: {Shorten(response.Content)}", ex);
            }
        }

        private static string Shorten(string text)
        {
            text = text.Trim();

            return text.Length > 200 ? text.Substring(0, 200) : text;
        }

        private HttpRequestBuilder Builder(string endpoint)
        {
            var builder = new HttpRequestBuilder($"{Settings.ApiUrl.TrimEnd('/')}/{endpoint}")
                .AddQueryParam("devid", Settings.DevId)
                .AddQueryParam("devpassword", Settings.DevPassword)
                .AddQueryParam("softname", Settings.SoftName)
                .AddQueryParam("output", "json");

            if (Settings.Username.IsNotNullOrWhiteSpace())
            {
                builder.AddQueryParam("ssid", Settings.Username).AddQueryParam("sspassword", Settings.Password);
            }

            return builder;
        }

        private void AddMedia(GameMetadataResult result, List<JsonElement> medias, string type, MediaCoverTypes coverType)
        {
            var candidates = medias.Where(m => m.Str("type") == type && m.Str("url").IsNotNullOrWhiteSpace())
                                   .Select(m => (Region: m.Str("region"), Url: m.Str("url")))
                                   .ToList();

            var url = Preferred(candidates.Select(c => (c.Region, c.Url)).ToList());

            if (url != null)
            {
                result.Images.Add(new MediaCover.MediaCover(coverType, url));
            }
        }

        private static string Preferred(List<(string Region, string Text)> values)
        {
            foreach (var region in RegionPreference)
            {
                var match = values.FirstOrDefault(v => v.Region == region);

                if (match.Text != null)
                {
                    return match.Text;
                }
            }

            return values.FirstOrDefault().Text;
        }

        private string Localised(JsonElement? values)
        {
            var items = values.Items().Select(v => (Language: v.Str("langue"), Text: v.Str("text"))).Where(v => v.Text.IsNotNullOrWhiteSpace()).ToList();

            return items.FirstOrDefault(i => i.Language == Settings.Language).Text
                ?? items.FirstOrDefault(i => i.Language == "en").Text
                ?? items.FirstOrDefault().Text;
        }

        private static List<string> Text(JsonElement? value)
        {
            var text = value.Prop("text").Str();

            return text.IsNullOrWhiteSpace() ? new List<string>() : new List<string> { text };
        }

        private List<string> ProviderPlatformIds(string platformId)
        {
            var platform = _platformRegistry.Find(platformId);

            return platform != null && platform.ProviderIds.TryGetValue(SourceKey, out var ids) ? ids : new List<string>();
        }

        public static Region MapRegion(string region)
        {
            switch (region)
            {
                case "wor": return Region.World;
                case "us": return Region.Usa;
                case "eu": return Region.Europe;
                case "jp": return Region.Japan;
                case "uk": return Region.UnitedKingdom;
                case "fr": return Region.France;
                case "de": return Region.Germany;
                case "sp": return Region.Spain;
                case "it": return Region.Italy;
                case "au": return Region.Australia;
                case "br": return Region.Brazil;
                case "kr": return Region.Korea;
                case "cn": return Region.China;
                case "tw": return Region.Taiwan;
                case "asi": return Region.Asia;
                case "nl": return Region.Netherlands;
                case "se": return Region.Sweden;
                case "ru": return Region.Russia;
                case "ca": return Region.Canada;
                default: return Region.Unknown;
            }
        }

        // Dates arrive as "1996", "1996-06" or "1996-06-23".
        private static DateTime? ParseDate(string value)
        {
            var formats = new[] { "yyyy-MM-dd", "yyyy-MM", "yyyy" };

            return DateTime.TryParseExact(value, formats, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var date) ? date : null;
        }
    }
}
