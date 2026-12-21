namespace NzbDrone.Core.Games
{
    // Lifecycle state of a monitored platform release, surfaced in the library and dashboard.
    public enum GameStatus
    {
        Missing = 0,
        Searching = 1,
        Downloading = 2,
        Importing = 3,
        Available = 4,
        UpgradeAvailable = 5,
        Unmonitored = 6,
        ImportFailed = 7,
        DownloadFailed = 8,
        NeedsReview = 9
    }
}
