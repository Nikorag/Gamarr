using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Games;
using NzbDrone.Core.Platforms;

namespace NzbDrone.Core.IndexerSearch.Definitions
{
    public class GameSearchCriteria
    {
        public GameSearchCriteria()
        {
            Queries = new List<string>();
            Categories = new List<int>();
        }

        public Game Game { get; set; }
        public PlatformRelease PlatformRelease { get; set; }
        public PlatformDefinition Platform { get; set; }

        // Search terms, most specific first; generated from the configured query templates.
        public List<string> Queries { get; set; }

        // Newznab categories that hold this platform's games (empty when the platform has none of its own).
        public List<int> Categories { get; set; }

        public bool MonitoredOnly { get; set; }
        public bool UserInvokedSearch { get; set; }
        public bool InteractiveSearch { get; set; }

        public override string ToString()
        {
            return $"[{Game?.Title} ({PlatformRelease?.PlatformId})] {string.Join(" | ", Queries.Select(q => $"'{q}'"))}";
        }
    }
}
