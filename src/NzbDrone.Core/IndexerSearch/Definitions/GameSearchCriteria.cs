using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Components;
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

        // What is searched for: the base game (null), a DLC (Component set) or the platform release's updates.
        public GameComponentType? ComponentType { get; set; }
        public GameComponent Component { get; set; }

        // Search terms, most specific first; generated from the configured query templates.
        public List<string> Queries { get; set; }

        // Newznab categories that hold this platform's games (empty when the platform has none of its own).
        public List<int> Categories { get; set; }

        public bool MonitoredOnly { get; set; }
        public bool UserInvokedSearch { get; set; }
        public bool InteractiveSearch { get; set; }

        public override string ToString()
        {
            var part = ComponentType == null ? string.Empty : ComponentType == GameComponentType.Update ? " updates" : $" DLC {Component?.Title}";

            return $"[{Game?.Title} ({PlatformRelease?.PlatformId}){part}] {string.Join(" | ", Queries.Select(q => $"'{q}'"))}";
        }
    }
}
