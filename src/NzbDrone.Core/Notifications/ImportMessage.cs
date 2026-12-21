using System.Collections.Generic;
using NzbDrone.Core.Download;
using NzbDrone.Core.Games;

namespace NzbDrone.Core.Notifications
{
    // A copy of a game was imported into the library; an upgrade when it replaced older copies.
    public class ImportMessage
    {
        public ImportMessage()
        {
            ReplacedFiles = new List<GameFile>();
        }

        public string Message { get; set; }
        public Game Game { get; set; }
        public PlatformRelease PlatformRelease { get; set; }
        public GameFile GameFile { get; set; }
        public List<GameFile> ReplacedFiles { get; set; }
        public bool IsUpgrade => ReplacedFiles.Count > 0;
        public string SourcePath { get; set; }
        public string DownloadId { get; set; }
        public DownloadClientItemClientInfo DownloadClientInfo { get; set; }

        public override string ToString()
        {
            return Message;
        }
    }
}
