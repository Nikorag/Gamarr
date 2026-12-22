using System;
using System.Collections.Generic;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Profiles.Qualities;

namespace NzbDrone.Core.Games
{
    // A game on one platform: the unit the user monitors, searches for, downloads and organises.
    // e.g. "Super Mario 64" on "n64". Regional releases, revisions and editions are variants of it,
    // held as GameFiles according to VariantMonitoring.
    public class PlatformRelease : ModelBase
    {
        public PlatformRelease()
        {
            RegionalReleases = new List<RegionalRelease>();
            PreferredRegions = new List<Region>();
            PreferredLanguages = new List<Language>();
            Tags = new HashSet<int>();
        }

        public int GameId { get; set; }
        public string PlatformId { get; set; }

        // Title on this platform when it differs from the game title.
        public string Title { get; set; }
        public string Edition { get; set; }
        public DateTime? ReleaseDate { get; set; }
        public List<RegionalRelease> RegionalReleases { get; set; }

        public bool Monitored { get; set; }

        // Grab newer updates as they appear, keeping the number Media Management says.
        public bool MonitorUpdates { get; set; }
        public VariantMonitoring VariantMonitoring { get; set; }
        public List<Region> PreferredRegions { get; set; }
        public List<Language> PreferredLanguages { get; set; }
        public int QualityProfileId { get; set; }
        public string RootFolderPath { get; set; }

        // Folder (for multi-file games) or base path the files of this release live under; set on import.
        public string Path { get; set; }

        public GameStatus Status { get; set; }
        public HashSet<int> Tags { get; set; }
        public DateTime Added { get; set; }
        public DateTime? LastSearchTime { get; set; }

        public LazyLoaded<Game> Game { get; set; }
        public LazyLoaded<QualityProfile> QualityProfile { get; set; }

        public override string ToString()
        {
            return string.Format("[{0}][{1}][{2}]", Id, GameId, PlatformId);
        }
    }
}
