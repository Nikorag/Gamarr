using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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

        // Computers whose games come as installers, disc images or portable folders rather than dumps.
        private static readonly HashSet<string> PcPlatforms = new(StringComparer.OrdinalIgnoreCase) { "win", "mac", "linux" };

        // GOG's offline installers: setup_<game>_<version>_(<build>).exe, with numbered .bin parts beside them.
        private static readonly Regex GogInstallerRegex = new(@"^setup_.+_\(\d+\)\.exe$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly HashSet<string> InstallerNames = new(StringComparer.OrdinalIgnoreCase) { "setup", "install", "installer" };

        public static QualityModel Parse(ParsedGameRelease release, string platformId)
        {
            return new QualityModel(ParseQuality(release, platformId), new Revision(RevisionNumber(release.Revision) + 1));
        }

        // A copy already on disk: on PC, its files say what it is when its name doesn't.
        public static QualityModel Parse(ParsedGameRelease release, string platformId, IEnumerable<GameFilePart> parts)
        {
            var model = Parse(release, platformId);

            if (IsPcPlatform(platformId) && model.Quality == Quality.Unverified)
            {
                model.Quality = FromFiles(parts.ToList());
            }

            return model;
        }

        public static bool IsRedumpPlatform(string platformId) => platformId != null && RedumpPlatforms.Contains(platformId);

        public static bool IsPcPlatform(string platformId) => platformId != null && PcPlatforms.Contains(platformId);

        // From the release name: tokens indexers and stores put there.
        private static Quality FromName(ParsedGameRelease release)
        {
            var tokens = Regex.Split(release.ReleaseTitle ?? string.Empty, @"[^A-Za-z0-9]+").Where(t => t.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (tokens.Contains("GOG"))
            {
                return Quality.Gog;
            }

            if (tokens.Contains("ISO") || release.Format == GameReleaseFormat.Iso)
            {
                return Quality.DiscImage;
            }

            if (tokens.Contains("Portable"))
            {
                return Quality.Portable;
            }

            return tokens.Overlaps(InstallerNames) ? Quality.Installer : null;
        }

        private static Quality FromFiles(List<GameFilePart> parts)
        {
            var names = parts.Select(p => Path.GetFileName(p.RelativePath)).ToList();

            if (names.Any(n => GogInstallerRegex.IsMatch(n)))
            {
                return Quality.Gog;
            }

            if (names.Any(n => Path.GetExtension(n).Equals(".exe", StringComparison.OrdinalIgnoreCase) && InstallerNames.Any(i => n.StartsWith(i, StringComparison.OrdinalIgnoreCase))))
            {
                return Quality.Installer;
            }

            if (parts.Any(p => p.Role == GameFilePartRole.DiscImage))
            {
                return Quality.DiscImage;
            }

            return parts.Any() ? Quality.Portable : Quality.Unverified;
        }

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

            if (IsPcPlatform(platformId))
            {
                var pc = FromName(release);

                if (pc != null)
                {
                    return pc;
                }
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
