using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace NzbDrone.Core.Games.Components
{
    // Update versions as release names write them: "v1.2.3", "1.2.3", "v196608" (Switch title versions).
    public static class UpdateVersion
    {
        private static readonly Regex NumberRegex = new(@"\d+", RegexOptions.Compiled);
        private static readonly Regex VersionRegex = new(@"(?<![a-z0-9])v(\d+(?:[._]\d+)*)(?![a-z0-9])|(?<![a-z0-9.])(\d+(?:\.\d+)+)(?![a-z0-9.])", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // The version in a file or folder name ("Game [v65536]", "Game Update 1.2.3"); null when there is none.
        public static string Find(string name)
        {
            var match = VersionRegex.Match(name ?? string.Empty);

            if (!match.Success)
            {
                return null;
            }

            return Normalize(match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value);
        }

        public static string Normalize(string version)
        {
            return (version ?? string.Empty).Trim().TrimStart('v', 'V').Replace('_', '.');
        }

        // Compares versions part by part as numbers: 1.10 is newer than 1.9.
        public static int Compare(string a, string b)
        {
            var left = NumberRegex.Matches(Normalize(a)).Select(m => m.Value.TrimStart('0')).ToArray();
            var right = NumberRegex.Matches(Normalize(b)).Select(m => m.Value.TrimStart('0')).ToArray();

            for (var i = 0; i < Math.Max(left.Length, right.Length); i++)
            {
                var l = i < left.Length ? left[i] : string.Empty;
                var r = i < right.Length ? right[i] : string.Empty;

                // Numbers of any length: a longer number (without leading zeros) is the bigger one.
                var compared = l.Length != r.Length ? l.Length.CompareTo(r.Length) : string.CompareOrdinal(l, r);

                if (compared != 0)
                {
                    return Math.Sign(compared);
                }
            }

            return 0;
        }
    }
}
