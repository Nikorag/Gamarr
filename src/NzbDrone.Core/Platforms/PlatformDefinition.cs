using System.Collections.Generic;

namespace NzbDrone.Core.Platforms
{
    // A gaming platform Gamarr can manage. Built-in definitions ship in platforms.json;
    // per-install folder overrides are stored as PlatformMappings and merged by the registry.
    public class PlatformDefinition
    {
        public PlatformDefinition()
        {
            AlternativeNames = new List<string>();
            ProviderIds = new Dictionary<string, List<string>>();
            FileExtensions = new List<string>();
            ArchiveExtensions = new List<string>();
            Bios = new List<BiosRequirement>();
            NamingConventions = new List<RomNamingConvention>();
            NewznabCategories = new List<int>();
        }

        // Stable internal identifier, e.g. "n64". Persisted on PlatformRelease; never rename.
        public string Id { get; set; }
        public string Name { get; set; }
        public string ShortName { get; set; }
        public string Manufacturer { get; set; }
        public PlatformCategory Category { get; set; }
        public int? ReleaseYear { get; set; }
        public List<string> AlternativeNames { get; set; }

        // Platform ids in each metadata source, keyed by source name (igdb, screenscraper, thegamesdb).
        // Ids differ per source, some sources split one platform (Neo Geo AES/MVS) and some do not know it at all.
        // The first id is the one used when querying the source.
        public Dictionary<string, List<string>> ProviderIds { get; set; }

        // Folder under the EmuDeck "roms" directory, and RomM platform slug (folder name). Null when unsupported.
        public string EmuDeckFolder { get; set; }
        public string RomMSlug { get; set; }

        // Newznab/Torznab categories used only for this platform's games (e.g. 1010 Console/NDS).
        public List<int> NewznabCategories { get; set; }

        // Lower-case, with leading dot. Order is preference: the first is the canonical format.
        public List<string> FileExtensions { get; set; }
        public List<string> ArchiveExtensions { get; set; }
        public MultiDiscConvention MultiDisc { get; set; }

        // A game is a folder of files kept as it is (installers, a disc image and its extras, or an installed
        // game), not ROMs grouped by name: PC and modern consoles. Everything in a download except download
        // leftovers belongs to the one copy.
        public bool FolderGames { get; set; }
        public List<BiosRequirement> Bios { get; set; }
        public List<RomNamingConvention> NamingConventions { get; set; }
    }

    public class BiosRequirement
    {
        public string FileName { get; set; }
        public string Md5 { get; set; }
        public bool Required { get; set; }
        public string Description { get; set; }
    }

    public enum PlatformCategory
    {
        Console = 0,
        Handheld = 1,
        Computer = 2,
        Arcade = 3
    }

    // How a platform's multi-disc games are held so emulators can swap discs.
    public enum MultiDiscConvention
    {
        // Cartridge or single-image platform.
        None = 0,

        // Disc images (chd/cue/iso...) referenced by an .m3u playlist.
        M3uPlaylist = 1,

        // Discs kept side by side in one folder; the emulator handles swapping by name.
        Folder = 2
    }

    public enum RomNamingConvention
    {
        NoIntro = 0,
        Redump = 1,
        Tosec = 2,
        GoodTools = 3,
        Mame = 4,
        Scene = 5
    }
}
