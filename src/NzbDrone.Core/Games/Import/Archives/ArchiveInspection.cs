using System.Collections.Generic;

namespace NzbDrone.Core.Games.Import.Archives
{
    public class ArchiveInspection
    {
        public ArchiveInspection()
        {
            Entries = new List<ArchiveEntryInfo>();
        }

        public bool IsSafe { get; set; }
        public string Problem { get; set; }
        public List<ArchiveEntryInfo> Entries { get; set; }
        public long UncompressedSize { get; set; }
        public long CompressedSize { get; set; }
    }
}
