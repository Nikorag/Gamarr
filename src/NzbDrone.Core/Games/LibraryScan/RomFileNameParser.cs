using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace NzbDrone.Core.Games.LibraryScan
{
    public class ParsedRomFileName
    {
        public ParsedRomFileName()
        {
            Regions = new List<Region>();
        }

        // The game title with every tag removed and a trailing article moved back to the front.
        public string Title { get; set; }

        // The name with only the disc and track tags removed: the files of one set share it, other variants do not.
        public string SetName { get; set; }
        public List<Region> Regions { get; set; }
        public int DiscNumber { get; set; }
        public string Revision { get; set; }
        public RomReleaseFlags Flags { get; set; }
    }

    // Reads the tags that No-Intro, Redump, TOSEC and GoodTools put in file names:
    // "Legend of Zelda, The - A Link to the Past (USA) (Rev 1).sfc", "Final Fantasy VII (Europe) (Disc 2).cue",
    // "Sonic the Hedgehog (W) (REV01) [!].gen". Unknown tags are ignored rather than guessed at.
    public static class RomFileNameParser
    {
        private static readonly Regex TagRegex = new(@"\(([^()]*)\)|\[([^\[\]]*)\]", RegexOptions.Compiled);
        private static readonly Regex DiscRegex = new(@"^(?:disc|disk|cd)\s*(\d{1,2})(?:\s*of\s*\d{1,2})?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex TrackRegex = new(@"^track\s*\d{1,2}$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RevisionRegex = new(@"^(?:rev\s*([0-9a-z.]+)|(v\d+(?:\.\d+)*))$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex TrailingArticleRegex = new(@"^(?<title>.+?),\s*(?<article>The|A|An)(?<rest>\s+-\s+.*|:.*)?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex UnbracketedDiscRegex = new(@"\s*[-_ ]\s*(?:disc|disk|cd)\s*(\d{1,2})$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex WhitespaceRegex = new(@"\s{2,}", RegexOptions.Compiled);

        private static readonly Dictionary<string, Region[]> RegionTags = new(StringComparer.OrdinalIgnoreCase)
        {
            { "World", new[] { Region.World } },
            { "USA", new[] { Region.Usa } },
            { "US", new[] { Region.Usa } },
            { "Europe", new[] { Region.Europe } },
            { "Japan", new[] { Region.Japan } },
            { "Asia", new[] { Region.Asia } },
            { "Australia", new[] { Region.Australia } },
            { "Brazil", new[] { Region.Brazil } },
            { "Canada", new[] { Region.Canada } },
            { "China", new[] { Region.China } },
            { "France", new[] { Region.France } },
            { "Germany", new[] { Region.Germany } },
            { "Hong Kong", new[] { Region.HongKong } },
            { "Italy", new[] { Region.Italy } },
            { "Korea", new[] { Region.Korea } },
            { "Netherlands", new[] { Region.Netherlands } },
            { "Spain", new[] { Region.Spain } },
            { "Sweden", new[] { Region.Sweden } },
            { "Taiwan", new[] { Region.Taiwan } },
            { "UK", new[] { Region.UnitedKingdom } },
            { "United Kingdom", new[] { Region.UnitedKingdom } },
            { "Russia", new[] { Region.Russia } },
            { "Scandinavia", new[] { Region.Scandinavia } },
            { "Portugal", new[] { Region.Portugal } },
            { "Poland", new[] { Region.Poland } },
            { "Greece", new[] { Region.Greece } },
            { "Denmark", new[] { Region.Denmark } },
            { "Finland", new[] { Region.Finland } },
            { "Norway", new[] { Region.Norway } },
            { "Mexico", new[] { Region.Mexico } },
            { "Latin America", new[] { Region.LatinAmerica } },
            { "India", new[] { Region.India } },
            { "New Zealand", new[] { Region.NewZealand } },

            // GoodTools country codes.
            { "W", new[] { Region.World } },
            { "U", new[] { Region.Usa } },
            { "E", new[] { Region.Europe } },
            { "J", new[] { Region.Japan } },
            { "UE", new[] { Region.Usa, Region.Europe } },
            { "JU", new[] { Region.Japan, Region.Usa } },
            { "JUE", new[] { Region.Japan, Region.Usa, Region.Europe } },
            { "A", new[] { Region.Australia } },
            { "B", new[] { Region.Brazil } },
            { "K", new[] { Region.Korea } },
            { "F", new[] { Region.France } },
            { "G", new[] { Region.Germany } }
        };

        private static readonly Dictionary<string, RomReleaseFlags> FlagTags = new(StringComparer.OrdinalIgnoreCase)
        {
            { "Proto", RomReleaseFlags.Prototype },
            { "Prototype", RomReleaseFlags.Prototype },
            { "Beta", RomReleaseFlags.Beta },
            { "Demo", RomReleaseFlags.Demo },
            { "Sample", RomReleaseFlags.Sample },
            { "Kiosk", RomReleaseFlags.Kiosk },
            { "Unl", RomReleaseFlags.Unlicensed },
            { "Pirate", RomReleaseFlags.Pirate },
            { "Hack", RomReleaseFlags.Hack },
            { "Homebrew", RomReleaseFlags.Homebrew },
            { "Aftermarket", RomReleaseFlags.Aftermarket },
            { "Virtual Console", RomReleaseFlags.VirtualConsole }
        };

        public static ParsedRomFileName Parse(string fileNameWithoutExtension)
        {
            var name = (fileNameWithoutExtension ?? string.Empty).Replace('_', ' ').Trim();
            var result = new ParsedRomFileName();
            var firstTag = name.Length;
            var partTags = new List<string>();

            foreach (Match tag in TagRegex.Matches(name))
            {
                firstTag = Math.Min(firstTag, tag.Index);

                if (tag.Groups[1].Success)
                {
                    if (ParseParenthesisTag(tag.Groups[1].Value.Trim(), result))
                    {
                        partTags.Add(tag.Value);
                    }
                }
                else
                {
                    ParseBracketTag(tag.Groups[2].Value.Trim(), result);
                }
            }

            var title = name.Substring(0, firstTag).Trim();

            // "Game - Disc 1" without brackets.
            var unbracketedDisc = UnbracketedDiscRegex.Match(title);

            if (unbracketedDisc.Success && result.DiscNumber == 0)
            {
                result.DiscNumber = int.Parse(unbracketedDisc.Groups[1].Value);
                partTags.Add(unbracketedDisc.Value);
                title = title.Substring(0, unbracketedDisc.Index).Trim();
            }

            var article = TrailingArticleRegex.Match(title);

            if (article.Success)
            {
                title = $"{article.Groups["article"].Value} {article.Groups["title"].Value}{article.Groups["rest"].Value}";
            }

            result.Title = WhitespaceRegex.Replace(title, " ");
            result.SetName = WhitespaceRegex.Replace(partTags.Aggregate(name, (current, tag) => current.Replace(tag, " ")), " ").Trim();
            result.Regions = result.Regions.Distinct().ToList();

            return result;
        }

        // Returns true when the tag numbers a disc or track of a set.
        private static bool ParseParenthesisTag(string tag, ParsedRomFileName result)
        {
            if (TrackRegex.IsMatch(tag))
            {
                return true;
            }

            var disc = DiscRegex.Match(tag);

            if (disc.Success)
            {
                result.DiscNumber = int.Parse(disc.Groups[1].Value);
                return true;
            }

            var revision = RevisionRegex.Match(tag);

            if (revision.Success)
            {
                var value = revision.Groups[1].Success ? revision.Groups[1].Value : revision.Groups[2].Value;

                // GoodTools writes "REV01" for No-Intro's "Rev 1".
                result.Revision = value.All(char.IsDigit) ? value.TrimStart('0').PadLeft(1, '0') : value;
                return false;
            }

            // "USA, Europe" lists several regions; a tag mixing regions with anything else is not a region tag.
            var parts = tag.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length > 0 && parts.All(RegionTags.ContainsKey))
            {
                result.Regions.AddRange(parts.SelectMany(p => RegionTags[p]));
                return false;
            }

            foreach (var part in parts)
            {
                if (FlagTags.TryGetValue(part, out var flag))
                {
                    result.Flags |= flag;
                }
                else if (part.StartsWith("Beta", StringComparison.OrdinalIgnoreCase))
                {
                    result.Flags |= RomReleaseFlags.Beta;
                }
                else if (part.StartsWith("Proto", StringComparison.OrdinalIgnoreCase))
                {
                    result.Flags |= RomReleaseFlags.Prototype;
                }
            }

            return false;
        }

        private static void ParseBracketTag(string tag, ParsedRomFileName result)
        {
            if (tag.Length == 0)
            {
                return;
            }

            if (tag == "!")
            {
                result.Flags |= RomReleaseFlags.Verified;
                return;
            }

            if (tag.StartsWith("T+", StringComparison.Ordinal) || tag.StartsWith("T-", StringComparison.Ordinal))
            {
                result.Flags |= RomReleaseFlags.Translation;
                return;
            }

            // GoodTools: [b1] bad, [o] overdump, [a2] alternate, [h1C] hack, [t1] trainer, [f1] fixed, [p1] pirate.
            // A code is one letter optionally followed by a number or short suffix; anything longer is not a code.
            if (!Regex.IsMatch(tag, @"^[a-z]\d*[a-zA-Z]{0,2}$"))
            {
                return;
            }

            result.Flags |= tag[0] switch
            {
                'b' => RomReleaseFlags.BadDump,
                'o' => RomReleaseFlags.Overdump,
                'a' => RomReleaseFlags.Alternate,
                'h' => RomReleaseFlags.Hack,
                't' => RomReleaseFlags.Trained,
                'f' => RomReleaseFlags.Fixed,
                'p' => RomReleaseFlags.Pirate,
                _ => RomReleaseFlags.None
            };
        }
    }
}
