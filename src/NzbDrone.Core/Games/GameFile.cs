using System;
using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Qualities;

namespace NzbDrone.Core.Games
{
    // One complete copy of a platform release held in the library: a single ROM, or a
    // multi-disc / multi-track set (all discs, cue/bin pairs, m3u playlist) kept together.
    public class GameFile : ModelBase
    {
        public GameFile()
        {
            Parts = new List<GameFilePart>();
            Regions = new List<Region>();
            Languages = new List<Language>();
        }

        public int GameId { get; set; }
        public int PlatformReleaseId { get; set; }

        // The component (base game, update or DLC) this copy is of.
        public int? ComponentId { get; set; }

        // Relative to the platform release's library folder. For a multi-part set, the entry point
        // (m3u playlist, cue sheet or first disc) that an emulator should load.
        public string RelativePath { get; set; }
        public List<GameFilePart> Parts { get; set; }

        public List<Region> Regions { get; set; }
        public List<Language> Languages { get; set; }
        public string Revision { get; set; }
        public string Edition { get; set; }
        public RomReleaseFlags Flags { get; set; }
        public string ReleaseName { get; set; }
        public string ReleaseGroup { get; set; }
        public string OriginalFilePath { get; set; }
        public QualityModel Quality { get; set; }
        public IndexerFlags IndexerFlags { get; set; }
        public VerificationStatus Verification { get; set; }
        public string VerifiedAgainst { get; set; }

        public DateTime DateAdded { get; set; }

        public long Size => Parts.Sum(p => p.Size);
        public int DiscCount => Parts.Where(p => p.DiscNumber > 0).Select(p => p.DiscNumber).Distinct().Count();

        public override string ToString()
        {
            return string.Format("[{0}] {1}", Id, RelativePath);
        }
    }

    public class GameFilePart : IEmbeddedDocument
    {
        public string RelativePath { get; set; }
        public long Size { get; set; }
        public GameFilePartRole Role { get; set; }

        // 0 when the part does not belong to a numbered disc.
        public int DiscNumber { get; set; }
        public string Crc32 { get; set; }
        public string Md5 { get; set; }
        public string Sha1 { get; set; }
    }

    public enum GameFilePartRole
    {
        Rom = 0,
        DiscImage = 1,
        Track = 2,
        CueSheet = 3,
        Playlist = 4,
        Other = 5
    }

    public enum VerificationStatus
    {
        NotChecked = 0,
        Matched = 1,
        Mismatch = 2,
        NoReference = 3
    }
}
