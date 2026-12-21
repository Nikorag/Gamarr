using System;
using NzbDrone.Core.Datastore;

namespace NzbDrone.Core.Games
{
    // A known regional release of a game on a platform (from metadata), e.g. Super Mario 64 (Japan) 1996-06-23.
    public class RegionalRelease : IEmbeddedDocument
    {
        public Region Region { get; set; }
        public string Title { get; set; }
        public DateTime? ReleaseDate { get; set; }
        public string Serial { get; set; }
    }
}
