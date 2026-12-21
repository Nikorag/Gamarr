using System.Collections.Generic;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Games.Import;

namespace NzbDrone.Core.RootFolders
{
    public class RootFolder : ModelBase
    {
        public string Path { get; set; }

        // How games are organised under this folder (ADR 0007). CustomPlatformFolder is the template used by the Custom layout.
        public LibraryLayout Layout { get; set; }
        public string CustomPlatformFolder { get; set; }
        public bool Accessible { get; set; }
        public long? FreeSpace { get; set; }
        public long? TotalSpace { get; set; }

        public List<UnmappedFolder> UnmappedFolders { get; set; }
    }
}
