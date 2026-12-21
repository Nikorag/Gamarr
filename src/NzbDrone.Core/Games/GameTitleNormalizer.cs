using System.Text.RegularExpressions;
using NzbDrone.Common.Extensions;

namespace NzbDrone.Core.Games
{
    public static class GameTitleNormalizer
    {
        private static readonly Regex AmpersandRegex = new Regex(@"\s*&\s*", RegexOptions.Compiled);
        private static readonly Regex NonAlphanumericRegex = new Regex(@"[^a-z0-9]+", RegexOptions.Compiled);
        private static readonly Regex LeadingArticleRegex = new Regex(@"^(the|a|an)\s+", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // Lower-cased, accent-free, punctuation-free form used for matching and duplicate detection.
        // "Pokémon: Red & Blue" -> "pokemonredandblue". Digits are kept so "Super Mario 64" never equals "Super Mario".
        public static string Clean(string title)
        {
            if (title.IsNullOrWhiteSpace())
            {
                return string.Empty;
            }

            var cleaned = title.RemoveAccent().ToLowerInvariant();
            cleaned = AmpersandRegex.Replace(cleaned, " and ");

            return NonAlphanumericRegex.Replace(cleaned, string.Empty);
        }

        public static string SortTitle(string title)
        {
            if (title.IsNullOrWhiteSpace())
            {
                return string.Empty;
            }

            return LeadingArticleRegex.Replace(title.Trim(), string.Empty).ToLowerInvariant();
        }
    }
}
