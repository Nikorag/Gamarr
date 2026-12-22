using System.Collections.Generic;
using NzbDrone.Common.Messaging;
using NzbDrone.Core.Download;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.Games.Import
{
    // A copy of a game was added to the library from a download or a folder.
    public class GameImportedEvent : IEvent
    {
        public GameFile GameFile { get; set; }
        public Game Game { get; set; }
        public PlatformRelease PlatformRelease { get; set; }

        // Files this import replaced (an upgrade); empty for a new copy.
        public List<GameFile> ReplacedFiles { get; set; }
        public bool IsUpgrade => ReplacedFiles.Count > 0;

        public RemoteGame RemoteGame { get; set; }
        public DownloadClientItemClientInfo DownloadClientInfo { get; set; }
        public string DownloadId { get; set; }
        public string SourcePath { get; set; }

        public GameImportedEvent()
        {
            ReplacedFiles = new List<GameFile>();
        }
    }

    // Every copy a download held has been imported.
    public class DownloadImportedEvent : IEvent
    {
        public Game Game { get; set; }
        public PlatformRelease PlatformRelease { get; set; }
        public List<GameFile> ImportedFiles { get; set; }
        public DownloadClientItemClientInfo DownloadClientInfo { get; set; }
        public string DownloadId { get; set; }
        public string SourceTitle { get; set; }
    }

    public enum GameFileDeleteReason
    {
        Manual = 0,
        Upgrade = 1,
        MissingFromDisk = 2,

        // An older update, beyond the number of updates to keep.
        OldUpdate = 3
    }

    public class GameFileDeletedEvent : IEvent
    {
        public GameFile GameFile { get; set; }
        public GameFileDeleteReason Reason { get; set; }

        public GameFileDeletedEvent(GameFile gameFile, GameFileDeleteReason reason)
        {
            GameFile = gameFile;
            Reason = reason;
        }
    }
}
