using NzbDrone.Core.Annotations;

namespace NzbDrone.Core.Notifications
{
    public enum MetadataLinkType
    {
        [FieldOption(Label = "IGDB")]
        Igdb = 0,

        [FieldOption(Label = "ScreenScraper")]
        ScreenScraper = 1,

        [FieldOption(Label = "TheGamesDB")]
        TheGamesDb = 2
    }
}
