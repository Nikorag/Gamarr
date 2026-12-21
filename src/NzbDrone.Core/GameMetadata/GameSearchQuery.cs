using System;
using System.Linq;
using System.Text.RegularExpressions;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Platforms;

namespace NzbDrone.Core.GameMetadata
{
    // What the user typed in Add Game, interpreted.
    public class GameSearchQuery
    {
        private static readonly Regex SourceIdRegex = new Regex(@"^\s*(?<source>[a-z]+)\s*:\s*(?<id>\S+)\s*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly char[] Separators = { ' ', '\t' };

        public string RawTerm { get; private set; }

        // Set for "igdb:1074"-style lookups.
        public string Source { get; private set; }
        public string SourceId { get; private set; }

        // Set when the term starts or ends with a platform name ("mario kart n64", "psx final fantasy").
        public string PlatformId { get; private set; }
        public string TermWithoutPlatform { get; private set; }

        public bool IsIdLookup => SourceId.IsNotNullOrWhiteSpace();

        // A title already known to belong to a platform (e.g. read from a platform folder on disk).
        public static GameSearchQuery ForPlatform(string title, string platformId)
        {
            var trimmed = title?.Trim() ?? string.Empty;

            return new GameSearchQuery { RawTerm = trimmed, TermWithoutPlatform = trimmed, PlatformId = platformId };
        }

        public bool IsPlatformOnly => PlatformId != null && RawTerm == TermWithoutPlatform;

        public static GameSearchQuery Parse(string term, IPlatformRegistry platformRegistry)
        {
            var query = new GameSearchQuery { RawTerm = term?.Trim() ?? string.Empty };

            var idMatch = SourceIdRegex.Match(query.RawTerm);

            if (idMatch.Success)
            {
                query.Source = idMatch.Groups["source"].Value.ToLowerInvariant();
                query.SourceId = idMatch.Groups["id"].Value;

                return query;
            }

            var words = query.RawTerm.Split(Separators, StringSplitOptions.RemoveEmptyEntries);

            // Longest platform name first, at the end then the start of the term; never consume every word.
            for (var length = Math.Min(3, words.Length - 1); length >= 1; length--)
            {
                if (TryPlatform(platformRegistry, words.Skip(words.Length - length), words.Take(words.Length - length), query) ||
                    TryPlatform(platformRegistry, words.Take(length), words.Skip(length), query))
                {
                    break;
                }
            }

            return query;
        }

        private static bool TryPlatform(IPlatformRegistry platformRegistry, System.Collections.Generic.IEnumerable<string> candidate, System.Collections.Generic.IEnumerable<string> rest, GameSearchQuery query)
        {
            var platform = platformRegistry.FindByName(string.Join(" ", candidate));

            if (platform == null)
            {
                return false;
            }

            query.PlatformId = platform.Id;
            query.TermWithoutPlatform = string.Join(" ", rest);

            return true;
        }
    }
}
