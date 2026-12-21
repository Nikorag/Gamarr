using System;
using System.Collections.Generic;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Games;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Qualities;

namespace NzbDrone.Core.History
{
    public class GameHistory : ModelBase
    {
        public const string DOWNLOAD_CLIENT = "downloadClient";
        public const string RELEASE_SOURCE = "releaseSource";
        public const string RELEASE_GROUP = "releaseGroup";
        public const string SIZE = "size";
        public const string INDEXER = "indexer";
        public const string MATCH_CONFIDENCE = "matchConfidence";

        public GameHistory()
        {
            Data = new Dictionary<string, string>();
            Languages = new List<Language>();
        }

        public int GameId { get; set; }
        public int PlatformReleaseId { get; set; }
        public string SourceTitle { get; set; }
        public QualityModel Quality { get; set; }
        public DateTime Date { get; set; }
        public GameHistoryEventType EventType { get; set; }
        public Dictionary<string, string> Data { get; set; }
        public List<Language> Languages { get; set; }
        public string DownloadId { get; set; }

        public Game Game { get; set; }
        public PlatformRelease PlatformRelease { get; set; }
    }

    public enum GameHistoryEventType
    {
        Unknown = 0,
        Grabbed = 1,
        LibraryImported = 2,
        DownloadFolderImported = 3,
        DownloadFailed = 4,
        GameFileDeleted = 5,
        GameFileRenamed = 6,
        DownloadIgnored = 7
    }
}
