using System.Collections.Generic;
using NzbDrone.Core.Messaging.Commands;

namespace NzbDrone.Core.IndexerSearch
{
    // Search indexers for specific platform releases (from the game page or the library).
    public class GameSearchCommand : Command
    {
        public GameSearchCommand()
        {
            PlatformReleaseIds = new List<int>();
        }

        public GameSearchCommand(List<int> platformReleaseIds)
        {
            PlatformReleaseIds = platformReleaseIds;
        }

        public List<int> PlatformReleaseIds { get; set; }

        public override bool SendUpdatesToClient => true;
    }

    // Search indexers for DLC (by component id).
    public class DlcSearchCommand : Command
    {
        public DlcSearchCommand()
        {
            ComponentIds = new List<int>();
        }

        public List<int> ComponentIds { get; set; }

        public override bool SendUpdatesToClient => true;
    }

    // Search indexers for newer updates of platform releases.
    public class UpdateSearchCommand : Command
    {
        public UpdateSearchCommand()
        {
            PlatformReleaseIds = new List<int>();
        }

        public List<int> PlatformReleaseIds { get; set; }

        public override bool SendUpdatesToClient => true;
    }

    // Search for every monitored platform release that has no copy yet.
    public class MissingGameSearchCommand : Command
    {
        public override bool SendUpdatesToClient => true;
    }

    // Search for every monitored platform release whose copy is below the quality profile's cutoff.
    public class CutoffUnmetGameSearchCommand : Command
    {
        public override bool SendUpdatesToClient => true;
    }

    // The scheduled task: searches a batch of missing and cutoff-unmet releases not searched for recently.
    public class ScheduledGameSearchCommand : Command
    {
        public override bool SendUpdatesToClient => true;
    }
}
