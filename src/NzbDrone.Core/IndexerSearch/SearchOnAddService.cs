using System.Collections.Generic;
using NLog;
using NzbDrone.Core.Games;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.IndexerSearch
{
    // "Start search for missing game" when adding: queue a search for each monitored platform release added.
    public class SearchOnAddService : IHandle<PlatformReleaseAddedEvent>
    {
        private readonly IManageCommandQueue _commandQueueManager;
        private readonly Logger _logger;

        public SearchOnAddService(IManageCommandQueue commandQueueManager, Logger logger)
        {
            _commandQueueManager = commandQueueManager;
            _logger = logger;
        }

        public void Handle(PlatformReleaseAddedEvent message)
        {
            var release = message.PlatformRelease;

            if (!message.SearchForRelease || !release.Monitored)
            {
                return;
            }

            _logger.Debug("Searching for {0} on {1}, as requested when it was added", release.GameId, release.PlatformId);
            _commandQueueManager.Push(new GameSearchCommand(new List<int> { release.Id }));
        }
    }
}
