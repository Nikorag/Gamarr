using NzbDrone.Core.Datastore;

namespace NzbDrone.Core.Games
{
    // Maps a game to its identifier in an external metadata source (igdb, screenscraper, thegamesdb, romm...).
    public class GameExternalId : ModelBase
    {
        public int GameId { get; set; }
        public string Source { get; set; }
        public string ExternalId { get; set; }
        public string Url { get; set; }
    }

    public static class ExternalIdSources
    {
        public const string Igdb = "igdb";
        public const string ScreenScraper = "screenscraper";
        public const string TheGamesDb = "thegamesdb";
        public const string RomM = "romm";
        public const string Steam = "steam";
        public const string Rawg = "rawg";
    }
}
