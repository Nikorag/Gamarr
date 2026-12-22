using System.Collections.Generic;
using NzbDrone.Core.Languages;

namespace NzbDrone.Core.Games.Releases
{
    // What a release is: only Game releases are ever matched to a library game and downloaded.
    public enum GameReleaseContentType
    {
        Game = 0,
        Soundtrack = 1,
        Manual = 2,
        Artwork = 3,
        Guide = 4,
        Video = 5,
        Update = 6,
        Dlc = 7,
        Patch = 8,
        Pack = 9,
        Bios = 10,
        Emulator = 11,
        Cheats = 12,
        Save = 13
    }

    // The naming scheme the release follows, which says how the dump was verified.
    public enum DumpConvention
    {
        Unknown = 0,
        NoIntro = 1,
        Redump = 2,
        Tosec = 3,
        GoodTools = 4,
        Scene = 5
    }

    // Image or container format of the game data. Values are persisted in custom format conditions.
    public enum GameReleaseFormat
    {
        Unknown = 0,
        Rom = 1,
        Iso = 2,
        BinCue = 3,
        Chd = 4,
        Rvz = 5,
        Cso = 6,
        Pbp = 7,
        Wbfs = 8,
        Gdi = 9,
        Nsp = 10,
        Xci = 11,
        Nsz = 12,
        Cia = 13,
        Pkg = 14
    }

    public class ParsedGameRelease
    {
        public ParsedGameRelease()
        {
            Regions = new List<Region>();
            Languages = new List<Language>();
        }

        public string ReleaseTitle { get; set; }

        // Title with every tag, platform, region and scene token removed.
        public string Title { get; set; }
        public string CleanTitle { get; set; }

        // The platform the release names explicitly ([N64], .PS2-, (Sega Saturn)), if any.
        public string PlatformId { get; set; }

        // Set when the platform came from a bare trailing word that may belong to the title:
        // "Super Mario 64 DS" is a Nintendo DS game, but "Super Mario 64 DS" might also just be a title.
        // The title with that word put back, for the matcher to try as well.
        public string TitleWithPlatformWord { get; set; }

        public List<Region> Regions { get; set; }
        public List<Language> Languages { get; set; }
        public string Revision { get; set; }
        public string Version { get; set; }
        public int DiscNumber { get; set; }
        public string Edition { get; set; }
        public RomReleaseFlags Flags { get; set; }
        public GameReleaseContentType ContentType { get; set; }

        // The words that made the release look like something other than a game ("OST", "Manual"), so the
        // matcher can tell "Mario Paint OST" apart from a game whose own title contains the word.
        public string ContentMarker { get; set; }
        public DumpConvention Convention { get; set; }

        // Named after a DAT (No-Intro or Redump style): the scheme is decided by the platform when it is known.
        public bool UsesDatNaming { get; set; }
        public GameReleaseFormat Format { get; set; }
        public string ReleaseGroup { get; set; }

        // The base game with all its DLC ("incl. all DLC", "+DLC").
        public bool IncludesDlc { get; set; }

        // For a DLC or update: the title with the DLC/update words and the version taken out. A DLC's is the
        // game's title followed by the DLC's name; an update's is the game's title.
        public string ComponentTitle { get; set; }

        // An update's version ("1.2.3"), read from the whole release name.
        public string UpdateVersion { get; set; }

        public bool IsGame => ContentType == GameReleaseContentType.Game;
        public bool IsComponent => ContentType is GameReleaseContentType.Dlc or GameReleaseContentType.Update;

        public override string ToString() => ReleaseTitle;
    }
}
