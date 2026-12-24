using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;

namespace NzbDrone.Core.Indexers.Direct
{
    // One file on a RomsFun game page.
    public sealed class RomsFunMirror
    {
        public Uri Page { get; init; }
        public string Name { get; init; }
        public string Type { get; init; }
        public long Size { get; init; }
    }

    // A RomsFun game page (/download/<slug>-<id>) lists its files ("mirrors") in a table. The Direct indexer reads it
    // for the size of the file a download would take, and the Direct download client to choose that file.
    public static class RomsFunMirrors
    {
        // Gamarr's default when a game has no preferred regions (as for library scans).
        public static readonly IReadOnlyList<Region> DefaultRegions = new[] { Region.Usa, Region.Europe, Region.World, Region.Japan };

        // Mirrors that aren't the retail game: tried only after every clean one.
        private const RomReleaseFlags UnwantedFlags = RomReleaseFlags.Demo | RomReleaseFlags.Kiosk | RomReleaseFlags.Sample |
            RomReleaseFlags.Beta | RomReleaseFlags.Prototype | RomReleaseFlags.Hack | RomReleaseFlags.Translation | RomReleaseFlags.Pirate |
            RomReleaseFlags.Trained | RomReleaseFlags.BadDump | RomReleaseFlags.Overdump | RomReleaseFlags.Incomplete;

        private static readonly Regex UnwantedType = new("translat|hack|patch|\\bmods?\\b|demo|beta|proto", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex MirrorLink = new("href=[\\\"']([^\\\"']+/download/[^\\\"']+/\\d+)[\\\"']", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex SizeText = new("^\\s*(\\d+(?:[.,]\\d+)?)\\s*([KMGT])?(?:i?B)?\\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // One row per file: its name, a Type ("Spanish Translate" and the like, empty for the game itself) and a size
        // ("50.38 M"). Links outside the table are kept too, after it, without names.
        public static List<RomsFunMirror> Read(string html, Uri page)
        {
            static string Text(string cell) =>
                Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(Regex.Replace(cell, "<svg\\b.*?</svg>", " ", RegexOptions.Singleline | RegexOptions.IgnoreCase), "<[^>]+>", " ")), "\\s+", " ").Trim();

            Uri MirrorUri(string link) =>
                Uri.TryCreate(page, WebUtility.HtmlDecode(link), out var candidate) && IsRomsFun(candidate) ? candidate : null;

            var mirrors = new List<RomsFunMirror>();
            foreach (Match row in Regex.Matches(html, "<tr\\b[^>]*>(.*?)</tr>", RegexOptions.Singleline | RegexOptions.IgnoreCase))
            {
                var href = MirrorLink.Match(row.Groups[1].Value);
                var uri = href.Success ? MirrorUri(href.Groups[1].Value) : null;
                if (uri == null || mirrors.Any(m => m.Page == uri))
                {
                    continue;
                }

                var cells = Regex.Matches(row.Groups[1].Value, "<td\\b[^>]*>(.*?)</td>", RegexOptions.Singleline | RegexOptions.IgnoreCase).Select(c => Text(c.Groups[1].Value)).ToList();
                mirrors.Add(new RomsFunMirror
                {
                    Page = uri,
                    Name = cells.ElementAtOrDefault(0) ?? string.Empty,
                    Type = cells.ElementAtOrDefault(1) ?? string.Empty,
                    Size = ParseSize(cells.ElementAtOrDefault(2))
                });
            }

            foreach (Match link in MirrorLink.Matches(html))
            {
                var uri = MirrorUri(link.Groups[1].Value);
                if (uri != null && mirrors.All(m => m.Page != uri))
                {
                    mirrors.Add(new RomsFunMirror { Page = uri, Name = string.Empty, Type = string.Empty });
                }
            }

            return mirrors;
        }

        // Retail dumps before demos, kiosk builds, betas, hacks and translations; then the game's preferred regions,
        // earliest first; then page order. Nothing is dropped: a page may hold only hacks (a hack's own page) or demos.
        public static List<RomsFunMirror> Rank(IEnumerable<RomsFunMirror> mirrors, IReadOnlyList<Region> preferredRegions, IGameReleaseParser parser)
        {
            var preferred = (preferredRegions != null && preferredRegions.Any() ? preferredRegions : DefaultRegions).ToList();

            return mirrors
                .Select((mirror, index) =>
                {
                    var parsed = mirror.Name.IsNullOrWhiteSpace() ? null : parser?.Parse(mirror.Name);
                    var unwanted = (parsed != null && (parsed.Flags & UnwantedFlags) != 0) || UnwantedType.IsMatch(mirror.Type ?? string.Empty);
                    var regionRank = preferred.FindIndex(r => parsed?.Regions != null && parsed.Regions.Contains(r));
                    return new { mirror, index, unwanted, regionRank = regionRank < 0 ? preferred.Count : regionRank };
                })
                .OrderBy(m => m.unwanted)
                .ThenBy(m => m.regionRank)
                .ThenBy(m => m.index)
                .Select(m => m.mirror)
                .ToList();
        }

        // Sizes as the sites write them: "50.38 M" (RomsFun), "18.9 MB" (RomsGames), "1.2 GB", "700 KB". 0 if unknown.
        public static long ParseSize(string text)
        {
            var match = SizeText.Match(text ?? string.Empty);
            if (!match.Success || !double.TryParse(match.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
            {
                return 0;
            }

            var power = match.Groups[2].Value.ToUpperInvariant() switch
            {
                "K" => 1,
                "M" => 2,
                "G" => 3,
                "T" => 4,
                _ => 0
            };

            return (long)Math.Round(number * Math.Pow(1024, power));
        }

        private static bool IsRomsFun(Uri uri) =>
            (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) &&
            (uri.Host.Equals("romsfun.com", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".romsfun.com", StringComparison.OrdinalIgnoreCase));
    }
}
