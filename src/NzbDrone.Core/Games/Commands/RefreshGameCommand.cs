using System.Collections.Generic;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Messaging.Commands;

namespace NzbDrone.Core.Games.Commands
{
    public class RefreshGameCommand : Command
    {
        public RefreshGameCommand()
        {
            GameIds = new List<int>();
        }

        public RefreshGameCommand(List<int> gameIds)
        {
            GameIds = gameIds;
        }

        // Empty means the whole library (the scheduled refresh).
        public List<int> GameIds { get; set; }

        public override bool SendUpdatesToClient => true;
        public override bool UpdateScheduledTask => GameIds.Empty();
        public override bool IsLongRunning => GameIds.Empty();
    }
}
