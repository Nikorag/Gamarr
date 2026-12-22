using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Games;
using NzbDrone.Core.Platforms;

namespace NzbDrone.Core.IndexerSearch
{
    // Turns the configured query templates into the search terms sent to indexers for a platform release.
    public static class SearchQueryBuilder
    {
        // {Title}: the game's title on this platform. {Platform}: the platform name ("Nintendo 64").
        // {PlatformShort}: its short name ("N64"). {Region}: the first preferred region ("USA").
        // {Year}: the release year. A template whose tokens have no value for a release is skipped.
        public const string DefaultTemplates = "{Title}\n{Title} {PlatformShort}";

        public static readonly string[] Tokens = { "{Title}", "{Platform}", "{PlatformShort}", "{Region}", "{Year}" };

        private static readonly Regex TokenRegex = new(@"\{(?<token>[a-z]+)\}", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex Punctuation = new(@"[^\p{L}\p{N}'\s-]", RegexOptions.Compiled);
        private static readonly Regex Spaces = new(@"\s{2,}", RegexOptions.Compiled);

        public static List<string> Build(string templates, Game game, PlatformRelease platformRelease, PlatformDefinition platform)
        {
            return Build(templates, game, platformRelease, platform, null);
        }

        // titleOverride: what {Title} stands for in a DLC or update search ("The Witcher 3 Hearts of Stone",
        // "Mario Kart 8 Deluxe update").
        public static List<string> Build(string templates, Game game, PlatformRelease platformRelease, PlatformDefinition platform, string titleOverride)
        {
            var title = titleOverride ?? (platformRelease.Title.IsNotNullOrWhiteSpace() ? platformRelease.Title : game.Title);
            var year = platformRelease.ReleaseDate?.Year ?? game.Year;

            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Title", title },
                { "Platform", platform?.Name },
                { "PlatformShort", platform?.ShortName.IsNotNullOrWhiteSpace() == true ? platform.ShortName : platform?.Name },
                { "Region", platformRelease.PreferredRegions.Where(r => r != Region.Unknown && r != Region.World).Select(RegionName).FirstOrDefault() },
                { "Year", year > 0 ? year.ToString() : null }
            };

            var queries = new List<string>();

            foreach (var template in Split(templates.IsNullOrWhiteSpace() ? DefaultTemplates : templates))
            {
                var missing = false;

                var query = TokenRegex.Replace(template, m =>
                {
                    var value = values.GetValueOrDefault(m.Groups["token"].Value);

                    if (value.IsNullOrWhiteSpace())
                    {
                        missing = true;
                        return string.Empty;
                    }

                    return value;
                });

                query = Clean(query);

                if (!missing && query.IsNotNullOrWhiteSpace() && !queries.Contains(query, StringComparer.OrdinalIgnoreCase))
                {
                    queries.Add(query);
                }
            }

            return queries;
        }

        // Returns the tokens a template uses that aren't known, for validating the setting.
        public static List<string> UnknownTokens(string templates)
        {
            return Split(templates)
                .SelectMany(t => TokenRegex.Matches(t).Select(m => m.Value))
                .Where(t => !Tokens.Contains(t, StringComparer.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static string RegionName(Region region)
        {
            return region switch
            {
                Region.Usa => "USA",
                Region.UnitedKingdom => "UK",
                Region.HongKong => "Hong Kong",
                Region.LatinAmerica => "Latin America",
                Region.NewZealand => "New Zealand",
                _ => region.ToString()
            };
        }

        private static IEnumerable<string> Split(string templates)
        {
            return (templates ?? string.Empty).Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                                              .Select(t => t.Trim())
                                              .Where(t => t.Length > 0);
        }

        // Indexers match words, so punctuation such as ":" or "&" only narrows results; "&" becomes "and".
        private static string Clean(string query)
        {
            query = query.Replace("&", " and ");
            query = Punctuation.Replace(query, " ");

            return Spaces.Replace(query, " ").Trim();
        }
    }
}
