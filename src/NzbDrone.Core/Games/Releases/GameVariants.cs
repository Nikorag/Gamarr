using System.Collections.Generic;
using System.Linq;
using NzbDrone.Common.Extensions;

namespace NzbDrone.Core.Games.Releases
{
    // Which copy of a platform release a download or file is, according to the release's variant monitoring.
    // Two copies in the same slot compete (the better one replaces the other); copies in different slots are
    // kept side by side.
    public static class GameVariants
    {
        public const string BestSlot = "best";
        public const string OtherRegionSlot = "other";

        public static string SlotFor(PlatformRelease platformRelease, IEnumerable<Region> regions, string edition)
        {
            var regionList = regions?.ToList() ?? new List<Region>();

            switch (platformRelease.VariantMonitoring)
            {
                case VariantMonitoring.PreferredRegions:
                    var preferred = PreferredRegionCovered(platformRelease, regionList);
                    return preferred.HasValue ? preferred.Value.ToString() : OtherRegionSlot;

                case VariantMonitoring.AllVariants:
                    var regionKey = regionList.Any() ? string.Join("+", regionList.Distinct().OrderBy(r => r).Select(r => r.ToString())) : "unknown";
                    var editionKey = edition.IsNullOrWhiteSpace() ? string.Empty : "|" + edition.CleanEdition();
                    return regionKey + editionKey;

                default:
                    return BestSlot;
            }
        }

        public static string SlotFor(PlatformRelease platformRelease, ParsedGameRelease release)
        {
            return SlotFor(platformRelease, release?.Regions, release?.Edition);
        }

        public static string SlotFor(PlatformRelease platformRelease, GameFile file)
        {
            return SlotFor(platformRelease, file.Regions, file.Edition);
        }

        // Two releases compete when they are for the same platform release and land in the same slot.
        public static bool Competes(NzbDrone.Core.Parser.Model.RemoteGame left, NzbDrone.Core.Parser.Model.RemoteGame right)
        {
            if (left?.PlatformRelease == null || right?.PlatformRelease == null || left.PlatformRelease.Id != right.PlatformRelease.Id)
            {
                return false;
            }

            // A DLC or update download doesn't compete with one of the base game or of another DLC or version.
            if ((left.Component?.Key ?? "base") != (right.Component?.Key ?? "base"))
            {
                return false;
            }

            return SlotFor(left.PlatformRelease, left.ParsedRelease) == SlotFor(left.PlatformRelease, right.ParsedRelease);
        }

        // Files of the platform release that a new copy in this slot would compete with.
        public static List<GameFile> CompetingFiles(PlatformRelease platformRelease, ParsedGameRelease release, IEnumerable<GameFile> files)
        {
            var slot = SlotFor(platformRelease, release);

            return files.Where(f => SlotFor(platformRelease, f) == slot).ToList();
        }

        // With preferred-region monitoring, a copy from a region that isn't preferred is only wanted while
        // the release has no copy at all.
        public static bool IsUnwantedRegion(PlatformRelease platformRelease, ParsedGameRelease release, IEnumerable<GameFile> files)
        {
            return platformRelease.VariantMonitoring == VariantMonitoring.PreferredRegions &&
                   platformRelease.PreferredRegions.Any() &&
                   SlotFor(platformRelease, release) == OtherRegionSlot &&
                   files.Any();
        }

        private static Region? PreferredRegionCovered(PlatformRelease platformRelease, List<Region> regions)
        {
            foreach (var preferred in platformRelease.PreferredRegions)
            {
                if (regions.Contains(preferred) || regions.Contains(Region.World))
                {
                    return preferred;
                }
            }

            return null;
        }

        private static string CleanEdition(this string edition)
        {
            return edition.ToLowerInvariant().Replace(" edition", string.Empty).Trim();
        }
    }
}
