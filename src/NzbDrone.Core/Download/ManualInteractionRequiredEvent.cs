using NzbDrone.Common.Messaging;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.Download
{
    public class ManualInteractionRequiredEvent : IEvent
    {
        public ManualInteractionRequiredEvent(TrackedDownload trackedDownload)
        {
            TrackedDownload = trackedDownload;
            RemoteGame = trackedDownload.RemoteGame;
        }

        public RemoteGame RemoteGame { get; private set; }
        public TrackedDownload TrackedDownload { get; private set; }
    }
}
