namespace NzbDrone.Core.GameMetadata
{
    public class GameSearchRequest
    {
        // Title text with any recognised platform hint removed.
        public string Term { get; set; }

        // Gamarr platform id to restrict results to, when the user named one ("mario kart n64").
        public string PlatformId { get; set; }
        public int Limit { get; set; } = 20;
    }
}
