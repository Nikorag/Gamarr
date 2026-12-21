using System;
using System.Collections.Generic;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Qualities;

namespace NzbDrone.Core.Games.Releases
{
    // The ROM quality of a release: how far its dump can be trusted, from the naming scheme that vouches for it.
    // Revisions ("Rev 1", "Rev A") become the quality's revision, so a later revision is an upgrade of the same quality.
    public static class RomQualityParser
    {
        // Platforms Redump catalogues (optical discs and UMDs); No-Intro covers cartridges and digital releases.
        private static readonly HashSet<string> RedumpPlatforms = new(StringComparer.OrdinalIgnoreCase)
        {
            "psx", "ps2", "ps3", "psp", "gc", "wii", "wiiu", "segacd", "saturn", "dreamcast", "pcenginecd"
        };

        public static QualityModel Parse(ParsedGameRelease release, string platformId)
        {
            return new QualityModel(ParseQuality(release, platformId), new Revision(RevisionNumber(release.Revision) + 1));
        }

        public static bool IsRedumpPlatform(string platformId) => platformId != null && RedumpPlatforms.Contains(platformId);

        private static Quality ParseQuality(ParsedGameRelease release, string platformId)
        {
            if (release.Flags.HasFlag(RomReleaseFlags.BadDump))
            {
                return Quality.BadDump;
            }

            if (release.Flags.HasFlag(RomReleaseFlags.Incomplete))
            {
                return Quality.Incomplete;
            }

            switch (release.Convention)
            {
                case DumpConvention.Redump:
                    return Quality.Redump;
                case DumpConvention.NoIntro:
                    return Quality.NoIntro;
                case DumpConvention.Tosec:
                    return Quality.Tosec;
                case DumpConvention.Scene:
                    return Quality.Scene;
                case DumpConvention.GoodTools:
                    // GoodTools only vouches for a dump it marked [!].
                    return release.Flags.HasFlag(RomReleaseFlags.Verified) ? Quality.GoodTools : Quality.Unverified;
            }

            // DAT-style name ("Title (Region)"): Redump for disc platforms, No-Intro for the rest.
            if (release.UsesDatNaming && platformId.IsNotNullOrWhiteSpace())
            {
                return IsRedumpPlatform(platformId) ? Quality.Redump : Quality.NoIntro;
            }

            return Quality.Unverified;
        }

        // "1" -> 1, "A" -> 1, "B" -> 2, "1.1" -> 1; anything else 0.
        public static int RevisionNumber(string revision)
        {
            if (revision.IsNullOrWhiteSpace())
            {
                return 0;
            }

            var major = revision.Split('.')[0];

            if (int.TryParse(major, out var number))
            {
                return Math.Clamp(number, 0, 99);
            }

            return major.Length == 1 && char.IsLetter(major[0]) ? char.ToUpperInvariant(major[0]) - 'A' + 1 : 0;
        }
    }
}
