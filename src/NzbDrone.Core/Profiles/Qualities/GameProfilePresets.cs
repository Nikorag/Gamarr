using System.Collections.Generic;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Qualities;

namespace NzbDrone.Core.Profiles.Qualities
{
    public class GameProfilePreset
    {
        public string Name { get; set; }
        public Quality Cutoff { get; set; }
        public Quality[] Allowed { get; set; }
        public Dictionary<string, int> FormatScores { get; set; }
        public int MinFormatScore { get; set; }
    }

    // The profiles and custom formats a new Gamarr install starts with.
    public static class GameProfilePresets
    {
        public const string Hack = "ROM Hack";
        public const string Translation = "Fan Translation";
        public const string PrototypeOrBeta = "Prototype or Beta";
        public const string DemoOrSample = "Demo or Sample";
        public const string UnlicensedOrPirate = "Unlicensed or Pirate";
        public const string Trainer = "Trainer";
        public const string CompressedImage = "Compressed Disc Image";

        private const int Reject = -10000;

        // Retro Standard: a good playable copy. Any dump that is not bad or incomplete, upgraded until it is a
        // verified dump; no hacks, prototypes, betas, demos or trainers; compressed disc images preferred.
        public static GameProfilePreset RetroStandard => new()
        {
            Name = "Retro Standard",
            Cutoff = Quality.NoIntro,
            Allowed = new[] { Quality.Unverified, Quality.Scene, Quality.GoodTools, Quality.Tosec, Quality.NoIntro, Quality.Redump },
            MinFormatScore = 0,
            FormatScores = new Dictionary<string, int>
            {
                { Hack, Reject },
                { PrototypeOrBeta, Reject },
                { DemoOrSample, Reject },
                { Trainer, Reject },
                { UnlicensedOrPirate, -10 },
                { CompressedImage, 10 }
            }
        };

        // Complete Collector: archival copies only. Verified dumps only (they can be checked against a DAT), so
        // uncompressed images are preferred; prototypes, betas, demos and unlicensed releases are kept as variants.
        public static GameProfilePreset CompleteCollector => new()
        {
            Name = "Complete Collector",
            Cutoff = Quality.NoIntro,
            Allowed = new[] { Quality.GoodTools, Quality.Tosec, Quality.NoIntro, Quality.Redump },
            MinFormatScore = 0,
            FormatScores = new Dictionary<string, int>
            {
                { Hack, Reject },
                { Trainer, Reject },
                { CompressedImage, -10 }
            }
        };

        // PC Standard: a computer game in any installable form, upgraded until it is a DRM-free GOG installer;
        // no demos or trainers. Scene releases are not allowed.
        public static GameProfilePreset PcStandard => new()
        {
            Name = "PC Standard",
            Cutoff = Quality.Gog,
            Allowed = new[] { Quality.Unverified, Quality.Portable, Quality.Installer, Quality.DiscImage, Quality.Gog },
            MinFormatScore = 0,
            FormatScores = new Dictionary<string, int>
            {
                { DemoOrSample, Reject },
                { Trainer, Reject }
            }
        };

        public static IEnumerable<GameProfilePreset> All => new[] { RetroStandard, CompleteCollector, PcStandard };

        public static List<CustomFormat> DefaultCustomFormats()
        {
            return new List<CustomFormat>
            {
                new(Hack, Flag("Hack", RomReleaseFlags.Hack)),
                new(Translation, Flag("Translation", RomReleaseFlags.Translation)),
                new(PrototypeOrBeta, Flag("Prototype", RomReleaseFlags.Prototype), Flag("Beta", RomReleaseFlags.Beta)),
                new(DemoOrSample, Flag("Demo", RomReleaseFlags.Demo), Flag("Sample", RomReleaseFlags.Sample)),
                new(UnlicensedOrPirate, Flag("Unlicensed", RomReleaseFlags.Unlicensed), Flag("Pirate", RomReleaseFlags.Pirate)),
                new(Trainer, Flag("Trainer", RomReleaseFlags.Trained)),
                new(CompressedImage, Format("CHD", GameReleaseFormat.Chd), Format("RVZ", GameReleaseFormat.Rvz), Format("CSO", GameReleaseFormat.Cso), Format("NSZ", GameReleaseFormat.Nsz))
            };
        }

        private static ICustomFormatSpecification Flag(string name, RomReleaseFlags flag)
        {
            return new RomReleaseFlagSpecification { Name = name, Value = (int)flag };
        }

        private static ICustomFormatSpecification Format(string name, GameReleaseFormat format)
        {
            return new GameReleaseFormatSpecification { Name = name, Value = (int)format };
        }
    }
}
