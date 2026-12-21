using NzbDrone.Core.Datastore;

namespace NzbDrone.Core.Games
{
    public class GameAlternativeTitle : IEmbeddedDocument
    {
        public string Title { get; set; }
        public string CleanTitle { get; set; }
        public Region Region { get; set; }
        public string Comment { get; set; }
    }
}
