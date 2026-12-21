using System.Collections.Generic;
using NzbDrone.Core.Messaging.Commands;

namespace NzbDrone.Core.Games.LibraryScan
{
    // Dry run: reads the root folder and matches what it finds, changing nothing.
    public class LibraryScanCommand : Command
    {
        public string RootFolderPath { get; set; }

        public override bool SendUpdatesToClient => true;
        public override bool RequiresDiskAccess => true;
    }

    // Adds the chosen candidates of the last scan of a root folder to the library.
    public class LibraryImportCommand : Command
    {
        public LibraryImportCommand()
        {
            Items = new List<LibraryImportItem>();
            PreferredRegions = new List<Region>();
            Monitored = true;
        }

        public string RootFolderPath { get; set; }
        public int QualityProfileId { get; set; }
        public bool Monitored { get; set; }
        public VariantMonitoring VariantMonitoring { get; set; }
        public List<Region> PreferredRegions { get; set; }
        public List<LibraryImportItem> Items { get; set; }

        public override bool SendUpdatesToClient => true;
        public override bool RequiresDiskAccess => true;
    }

    public class LibraryImportItem
    {
        public string CandidateId { get; set; }

        // The metadata result to add the candidate as: the scan's match, or a suggestion the person chose.
        public string Source { get; set; }
        public string SourceId { get; set; }
    }
}
