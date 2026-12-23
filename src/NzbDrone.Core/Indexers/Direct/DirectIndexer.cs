using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FluentValidation.Results;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Http;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Http.FlareSolverr;
using NzbDrone.Core.IndexerSearch.Definitions;
using NzbDrone.Core.Localization;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.Indexers.Direct
{
    public class DirectIndexer : IndexerBase<DirectIndexerSettings>
    {
        private static readonly System.Net.Http.HttpClient DefaultClient = new(new HttpClientHandler
        {
            AllowAutoRedirect = true,
            CheckCertificateRevocationList = true
        });

        private static readonly Dictionary<string, (string Provider, string[] Slugs)> Platforms = new(StringComparer.OrdinalIgnoreCase)
        {
            ["switch"] = ("dlarchive", new[] { "switch" }),
            ["switchports"] = ("dlarchive", new[] { "switch" }),
            ["nds"] = ("dlarchive", new[] { "nds" }),
            ["gba"] = ("dlarchive", new[] { "gba" }),
            ["snes"] = ("dlarchive", new[] { "snes" }),
            ["pc"] = ("dlarchive", new[] { "pc" }),
            ["win"] = ("dlarchive", new[] { "pc" }),
            ["nes"] = ("romsgames", new[] { "nintendo" }),
            ["gb"] = ("romsgames", new[] { "gameboy" }),
            ["gbc"] = ("romsgames", new[] { "gameboy-color" }),
            ["n64"] = ("romsgames", new[] { "nintendo-64" }),
            ["3ds"] = ("romsgames", new[] { "nintendo-3ds" }),
            ["gc"] = ("romsgames", new[] { "gamecube" }),
            ["wii"] = ("romsgames", new[] { "nintendo-wii" }),
            ["ps1"] = ("romsgames", new[] { "playstation" }),
            ["psx"] = ("romsgames", new[] { "playstation" }),
            ["ps2"] = ("romsgames", new[] { "playstation-2" }),
            ["psp"] = ("romsgames", new[] { "playstation-portable" }),
            ["ps3"] = ("nps", new[] { "ps3" }),
            ["psv"] = ("nps", new[] { "psv" }),
            ["psvita"] = ("nps", new[] { "psv" }),
            ["ps4"] = ("dlpsgame", new[] { "ps4" }),
            ["ps5"] = ("dlpsgame", new[] { "ps5" }),
            ["genesis"] = ("romsgames", new[] { "sega-genesis" }),
            ["mastersystem"] = ("romsgames", new[] { "sega-master-system" }),
            ["sms"] = ("romsgames", new[] { "sega-master-system" }),
            ["dreamcast"] = ("romsgames", new[] { "sega-dreamcast" }),
            ["saturn"] = ("romsgames", new[] { "sega-saturn" }),
            ["arcade"] = ("romsgames", new[] { "mame", "snk-neo-geo" }),
            ["mame"] = ("romsgames", new[] { "mame" }),
            ["neogeo"] = ("romsgames", new[] { "snk-neo-geo" })
        };

        private static readonly (string Provider, string[] Slugs)[] DefaultProviders =
        {
            ("romsgames", Array.Empty<string>()),
            ("dlarchive", Array.Empty<string>()),
            ("nps", new[] { "ps3" }),
            ("nps", new[] { "psv" }),
            ("dlpsgame", Array.Empty<string>()),
            ("romsfun", Array.Empty<string>())
        };

        // RomsFun is searched as a fallback after each platform's existing preferred provider.
        private static readonly Dictionary<string, string> RomsFunPlatforms = new(StringComparer.OrdinalIgnoreCase)
        {
            ["nds"] = "nintendo-ds",
            ["3ds"] = "nintendo-3ds",
            ["ps1"] = "playstation",
            ["psx"] = "playstation",
            ["ps2"] = "playstation-2",
            ["psp"] = "psp",
            ["genesis"] = "sega-genesis",
            ["mastersystem"] = "sega-master-system",
            ["sms"] = "sega-master-system",
            ["dreamcast"] = "dreamcast",
            ["saturn"] = "sega-saturn",
            ["wii"] = "wii",
            ["arcade"] = "arcade",
            ["mame"] = "arcade",
            ["neogeo"] = "neo-geo"
        };

        internal System.Net.Http.HttpClient HttpClient { get; set; } = DefaultClient;

        public DirectIndexer(IIndexerStatusService indexerStatusService, IConfigService configService, Logger logger, ILocalizationService localizationService)
            : base(indexerStatusService, configService, logger, localizationService)
        {
        }

        public override string Name => "Direct";
        public override DownloadProtocol Protocol => DownloadProtocol.Direct;
        public override bool SupportsRss => false;
        public override bool SupportsSearch => true;

        public override Task<IList<ReleaseInfo>> FetchRecent() => Task.FromResult(CleanupReleases(new List<ReleaseInfo>()));

        public override async Task<IList<ReleaseInfo>> Fetch(GameSearchCriteria searchCriteria)
        {
            var results = new List<ReleaseInfo>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var platform = searchCriteria.PlatformRelease?.PlatformId?.ToLowerInvariant();
            (string Provider, string[] Slugs)[] providers;
            if (string.IsNullOrWhiteSpace(platform))
            {
                providers = DefaultProviders;
            }
            else if (Platforms.TryGetValue(platform, out var configured))
            {
                providers = RomsFunPlatforms.ContainsKey(platform)
                    ? new[] { configured, ("romsfun", new[] { RomsFunPlatforms[platform] }) }
                    : new[] { configured };
            }
            else if (RomsFunPlatforms.TryGetValue(platform, out var romsFunSlug))
            {
                providers = new[] { ("romsfun", new[] { romsFunSlug }) };
            }
            else
            {
                return CleanupReleases(results);
            }

            var queries = (searchCriteria.Queries ?? new List<string>())
                .Where(q => !string.IsNullOrWhiteSpace(q))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var query in queries)
            {
                foreach (var (provider, slugs) in providers)
                {
                    try
                    {
                        foreach (var item in await SearchProvider(provider, slugs, query).ConfigureAwait(false))
                        {
                            var key = item.DownloadUrl + "|" + item.Title;
                            if (seen.Add(key))
                            {
                                results.Add(item);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.Warn(ex, "Direct provider {0} failed for query {1}", provider, query);
                    }
                }

                if (results.Count >= 120)
                {
                    break;
                }
            }

            return CleanupReleases(results);
        }

        private async Task<IEnumerable<ReleaseInfo>> SearchProvider(string kind, string[] platforms, string query)
        {
            var platform = platforms.FirstOrDefault() ?? string.Empty;
            var encoded = Uri.EscapeDataString(query);
            var output = new List<ReleaseInfo>();

            if (kind == "dlarchive")
            {
                var url = "https://uptobox.dlarchive.my.id/files_api.php?action=list&limit=200&offset=0";
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                using var doc = JsonDocument.Parse(await GetText(request).ConfigureAwait(false));
                if (doc.RootElement.TryGetProperty("items", out var items))
                {
                    foreach (var item in items.EnumerateArray())
                    {
                        var filename = GetString(item, "filename");
                        if (!ContainsTerms(filename, query))
                        {
                            continue;
                        }

                        var id = GetString(item, "id");
                        output.Add(Create(filename, $"https://uptobox.dlarchive.my.id/files_api.php?action=file-url&id={Uri.EscapeDataString(id)}", GetLong(item, "size"), "dlarchive"));
                    }
                }
            }
            else if (kind == "romsgames")
            {
                var url = "https://www.romsgames.net/search/hint/?q=" + encoded;
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Add("X-Requested-With", "XMLHttpRequest");
                using var doc = JsonDocument.Parse(await GetText(request).ConfigureAwait(false));
                foreach (var item in doc.RootElement.EnumerateArray())
                {
                    var href = GetString(item, "url");
                    var title = GetString(item, "name");
                    if (platforms.Length > 0 && !platforms.Any(p => href.Contains("/" + p + "-rom-", StringComparison.OrdinalIgnoreCase)))
                    {
                        continue;
                    }

                    if (!string.IsNullOrWhiteSpace(title))
                    {
                        output.Add(Create(title, new Uri(new Uri("https://www.romsgames.net"), href).ToString(), 0, "romsgames"));
                    }
                }
            }
            else if (kind == "nps")
            {
                var catalog = platform == "psv" ? "https://nopaystation.com/tsv/PSV_GAMES.tsv" : "https://nopaystation.com/tsv/PS3_GAMES.tsv";
                var text = await HttpClient.GetStringAsync(catalog).ConfigureAwait(false);
                foreach (var line in text.Split('\n').Skip(1))
                {
                    var columns = line.TrimEnd('\r').Split('\t');
                    if (columns.Length < 4 || !ContainsTerms(columns[0], query))
                    {
                        continue;
                    }

                    if (Uri.TryCreate(columns[3], UriKind.Absolute, out _))
                    {
                        output.Add(Create(columns[0], columns[3], columns.Length > 4 && long.TryParse(columns[4], out var size) ? size : 0, "nopaystation"));
                    }
                }
            }
            else if (kind == "dlpsgame")
            {
                var url = $"https://dlpsgame.com/wp-json/wp/v2/search?search={encoded}&per_page=20";
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                using var doc = JsonDocument.Parse(await GetText(request).ConfigureAwait(false));
                foreach (var item in doc.RootElement.EnumerateArray())
                {
                    var href = GetString(item, "url");
                    var title = GetString(item, "title");
                    if (!string.IsNullOrEmpty(platform) && !href.Contains(platform, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (!string.IsNullOrWhiteSpace(href))
                    {
                        output.Add(Create(title, href, 0, "dlpsgame"));
                    }
                }
            }
            else if (kind == "romsfun")
            {
                var url = $"https://romsfun.com/wp-json/wp/v2/rom?search={encoded}&per_page=10";
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
                using var doc = JsonDocument.Parse(await GetText(request).ConfigureAwait(false));
                foreach (var item in doc.RootElement.EnumerateArray())
                {
                    var title = GetString(item, "title");
                    if (item.TryGetProperty("title", out var titleElement) && titleElement.ValueKind == JsonValueKind.Object)
                    {
                        title = GetString(titleElement, "rendered");
                    }

                    var gameUrl = GetString(item, "link");
                    if (string.IsNullOrWhiteSpace(title) || !Uri.TryCreate(gameUrl, UriKind.Absolute, out var gameUri) ||
                        (platforms.Length > 0 && !gameUri.AbsolutePath.Contains("/roms/" + platform + "/", StringComparison.OrdinalIgnoreCase)))
                    {
                        continue;
                    }

                    var slug = GetString(item, "slug");
                    var id = GetString(item, "id");
                    if (!string.IsNullOrWhiteSpace(slug) && !string.IsNullOrWhiteSpace(id))
                    {
                        output.Add(Create(title, $"https://romsfun.com/download/{slug}-{id}", 0, "romsfun"));
                    }
                }
            }

            return output;
        }

        // Sends a search request; if Cloudflare challenges it and a FlareSolverr URL is set, fetches it through FlareSolverr instead.
        private async Task<string> GetText(HttpRequestMessage request)
        {
            using var response = await HttpClient.SendAsync(request).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                return body;
            }

            if (Settings.FlareSolverrUrl.IsNotNullOrWhiteSpace() && FlareSolverrClient.IsChallenge(response, body))
            {
                _logger.Debug("Cloudflare challenged {0}; retrying through FlareSolverr", request.RequestUri);
                var solution = await new FlareSolverrClient(HttpClient, Settings.FlareSolverrUrl).Get(request.RequestUri, null, CancellationToken.None).ConfigureAwait(false);
                if (solution.Status >= 400)
                {
                    throw new HttpRequestException($"{request.RequestUri.Host} returned {solution.Status} through FlareSolverr.", null, (System.Net.HttpStatusCode)solution.Status);
                }

                return solution.Body;
            }

            response.EnsureSuccessStatusCode();
            return body;
        }

        private static ReleaseInfo Create(string title, string url, long size, string source)
        {
            title = System.Net.WebUtility.HtmlDecode(title ?? string.Empty).Trim();
            return new ReleaseInfo
            {
                Guid = source + ":" + url,
                Title = title,
                DownloadUrl = url,
                Size = size,
                PublishDate = DateTime.UtcNow
            };
        }

        private static bool ContainsTerms(string title, string query) => query.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(t => title.Contains(t, StringComparison.OrdinalIgnoreCase));
        private static string GetString(JsonElement item, string name) => item.TryGetProperty(name, out var value) ? value.ToString() : string.Empty;
        private static long GetLong(JsonElement item, string name) => item.TryGetProperty(name, out var value) && value.TryGetInt64(out var number) ? number : 0;

        public override HttpRequest GetDownloadRequest(string link) => new(link);

        protected override Task Test(List<ValidationFailure> failures)
        {
            return Task.CompletedTask;
        }
    }
}
