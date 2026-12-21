using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.DecisionEngine
{
    public class DownloadDecision
    {
        public DownloadDecision(RemoteGame remoteGame, params DownloadRejection[] rejections)
        {
            RemoteGame = remoteGame;
            Rejections = rejections.ToList();
        }

        public RemoteGame RemoteGame { get; private set; }
        public IEnumerable<DownloadRejection> Rejections { get; private set; }

        public bool Approved => !Rejections.Any();

        public bool TemporarilyRejected => Rejections.Any() && Rejections.All(r => r.Type == RejectionType.Temporary);

        public bool Rejected => Rejections.Any() && Rejections.Any(r => r.Type == RejectionType.Permanent);

        public override string ToString()
        {
            if (Approved)
            {
                return "[OK] " + RemoteGame;
            }

            return "[Rejected " + Rejections.Count() + "]" + RemoteGame;
        }
    }
}
