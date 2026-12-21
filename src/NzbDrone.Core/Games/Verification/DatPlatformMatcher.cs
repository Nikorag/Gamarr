using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NzbDrone.Core.Platforms;

namespace NzbDrone.Core.Games.Verification
{
    // Recognises the platform from a DAT's name: "Nintendo - Super Nintendo Entertainment System (...)" (No-Intro),
    // "Sony - PlayStation - Datfile (...)" (Redump) or "Nintendo Super Nintendo Entertainment System - Games - [SFC]" (TOSEC).
    public static class DatPlatformMatcher
    {
        private static readonly Regex BracketsRegex = new(@"\([^)]*\)|\[[^\]]*\]", RegexOptions.Compiled);
        private static readonly Regex NonAlphanumericRegex = new(@"[^a-z0-9]", RegexOptions.Compiled);
        private static readonly string[] TrailingSegments = { "datfile", "games", "applications", "demos", "bios", "firmware" };

        public static string Match(string datName, IEnumerable<PlatformDefinition> platforms)
        {
            if (string.IsNullOrWhiteSpace(datName))
            {
                return null;
            }

            var segments = BracketsRegex.Replace(datName, " ")
                .Split(new[] { " - " }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .ToList();

            // TOSEC and Redump add what the DAT holds after the platform.
            while (segments.Count > 1 && TrailingSegments.Contains(Normalize(segments.Last())))
            {
                segments.RemoveAt(segments.Count - 1);
            }

            if (segments.Count == 0)
            {
                return null;
            }

            var names = BuildIndex(platforms);
            var manufacturer = segments[0];

            // Most specific first: the whole name, then the manufacturer with each later segment, then each segment.
            var candidates = new List<string> { string.Join(" ", segments) };

            for (var i = segments.Count - 1; i >= 1; i--)
            {
                candidates.Add(string.Join(" ", segments.Take(i + 1)));
            }

            candidates.AddRange(segments.Skip(1).Select(s => manufacturer + " " + s));
            candidates.AddRange(segments.Skip(1));

            foreach (var candidate in candidates)
            {
                if (names.TryGetValue(Normalize(candidate), out var ids) && ids.Count == 1)
                {
                    return ids.First();
                }
            }

            return null;
        }

        private static Dictionary<string, HashSet<string>> BuildIndex(IEnumerable<PlatformDefinition> platforms)
        {
            var index = new Dictionary<string, HashSet<string>>();

            void Add(string name, string id)
            {
                var key = Normalize(name);

                if (key.Length == 0)
                {
                    return;
                }

                if (!index.TryGetValue(key, out var ids))
                {
                    index[key] = ids = new HashSet<string>();
                }

                ids.Add(id);
            }

            foreach (var platform in platforms)
            {
                foreach (var name in new[] { platform.Name }.Concat(platform.AlternativeNames ?? new List<string>()))
                {
                    Add(name, platform.Id);

                    if (!string.IsNullOrWhiteSpace(platform.Manufacturer))
                    {
                        Add(platform.Manufacturer + " " + name, platform.Id);
                    }
                }
            }

            return index;
        }

        private static string Normalize(string value) => NonAlphanumericRegex.Replace(value.ToLowerInvariant(), string.Empty);
    }
}
