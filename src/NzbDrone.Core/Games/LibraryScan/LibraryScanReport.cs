using System;
using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Games.Components;

namespace NzbDrone.Core.Games.LibraryScan
{
    public enum LibraryScanCandidateStatus
    {
        // Exactly one metadata result has this title on this platform.
        Matched = 0,

        // Several results have this exact title on this platform: a person must choose.
        Ambiguous = 1,

        // No result has this exact title on this platform; close results are offered as suggestions.
        Unmatched = 2,
        AlreadyInLibrary = 3,
        LookupFailed = 4,
        Imported = 5,
        ImportFailed = 6
    }

    public class LibraryScanReport
    {
        public LibraryScanReport()
        {
            Candidates = new List<LibraryScanCandidate>();
            UnrecognisedFolders = new List<string>();
        }

        public string RootFolderPath { get; set; }
        public DateTime Scanned { get; set; }
        public List<LibraryScanCandidate> Candidates { get; set; }

        // Folders under the root that are not named after a known platform, relative to the root.
        public List<string> UnrecognisedFolders { get; set; }

        public LibraryScanCandidate Find(string candidateId) => Candidates.SingleOrDefault(c => c.Id == candidateId);
    }

    public class LibraryScanCandidate
    {
        public LibraryScanCandidate()
        {
            Suggestions = new List<LibraryScanMatch>();
            FileSets = new List<LibraryScanFileSet>();
        }

        public string Id { get; set; }
        public string PlatformId { get; set; }
        public string Title { get; set; }

        // Where the game was found: its own folder, or for loose ROMs the platform folder they sit in.
        public string Path { get; set; }

        // The platform folder. File sets' paths are relative to it, as they are for downloaded games, so a game in
        // its own folder has paths that start with that folder's name.
        public string PlatformFolder { get; set; }

        // True when Path is the game's own folder rather than a platform folder shared with other games.
        public bool IsGameFolder { get; set; }
        public LibraryScanCandidateStatus Status { get; set; }
        public string Message { get; set; }
        public int? GameId { get; set; }
        public LibraryScanMatch Match { get; set; }
        public List<LibraryScanMatch> Suggestions { get; set; }
        public List<LibraryScanFileSet> FileSets { get; set; }

        public long Size => FileSets.Sum(f => f.Parts.Sum(p => p.Size));
    }

    public class LibraryScanMatch
    {
        public string Source { get; set; }
        public string SourceId { get; set; }
        public string Title { get; set; }
        public int Year { get; set; }
    }

    // One copy of the game on disk, which becomes a GameFile on import.
    public class LibraryScanFileSet
    {
        public LibraryScanFileSet()
        {
            Regions = new List<Region>();
            Parts = new List<GameFilePart>();
        }

        public string Name { get; set; }

        // Entry point relative to the candidate's Path.
        public string RelativePath { get; set; }
        public List<Region> Regions { get; set; }
        public string Revision { get; set; }
        public RomReleaseFlags Flags { get; set; }
        public List<GameFilePart> Parts { get; set; }

        // Set for an update or DLC found in the game folder's update/ or dlc/ folder; null for the game itself.
        public GameComponentType? ComponentType { get; set; }
    }
}
