using NzbDrone.Core.Annotations;

namespace NzbDrone.Core.Download.Clients.Flood.Models
{
    public enum AdditionalTags
    {
        [FieldOption(Hint = "super-mario-64")]
        TitleSlug = 0,

        [FieldOption(Hint = "Verified Dump")]
        Quality = 1,

        [FieldOption(Hint = "English")]
        Languages = 2,

        [FieldOption(Hint = "Example-Raws")]
        ReleaseGroup = 3,

        [FieldOption(Hint = "1996")]
        Year = 4,

        [FieldOption(Hint = "Torznab")]
        Indexer = 5,

        [FieldOption(Hint = "n64")]
        Platform = 6
    }
}
