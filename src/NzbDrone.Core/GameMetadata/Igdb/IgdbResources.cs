using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace NzbDrone.Core.GameMetadata.Igdb
{
    // Shapes of the IGDB v4 responses Gamarr requests (only the expanded fields it asks for).
    public class IgdbTokenResource
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; set; }

        [JsonPropertyName("expires_in")]
        public long ExpiresIn { get; set; }
    }

    public class IgdbGameResource
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; }

        [JsonPropertyName("slug")]
        public string Slug { get; set; }

        [JsonPropertyName("summary")]
        public string Summary { get; set; }

        [JsonPropertyName("url")]
        public string Url { get; set; }

        [JsonPropertyName("first_release_date")]
        public long? FirstReleaseDate { get; set; }

        [JsonPropertyName("game_type")]
        public IgdbNamedResource GameType { get; set; }

        [JsonPropertyName("cover")]
        public IgdbImageResource Cover { get; set; }

        [JsonPropertyName("screenshots")]
        public List<IgdbImageResource> Screenshots { get; set; }

        [JsonPropertyName("artworks")]
        public List<IgdbImageResource> Artworks { get; set; }

        [JsonPropertyName("platforms")]
        public List<IgdbPlatformResource> Platforms { get; set; }

        [JsonPropertyName("alternative_names")]
        public List<IgdbAlternativeNameResource> AlternativeNames { get; set; }

        [JsonPropertyName("involved_companies")]
        public List<IgdbInvolvedCompanyResource> InvolvedCompanies { get; set; }

        [JsonPropertyName("genres")]
        public List<IgdbNamedResource> Genres { get; set; }

        [JsonPropertyName("game_modes")]
        public List<IgdbNamedResource> GameModes { get; set; }

        [JsonPropertyName("franchise")]
        public IgdbNamedResource Franchise { get; set; }

        [JsonPropertyName("franchises")]
        public List<IgdbNamedResource> Franchises { get; set; }

        [JsonPropertyName("release_dates")]
        public List<IgdbReleaseDateResource> ReleaseDates { get; set; }

        [JsonPropertyName("dlcs")]
        public List<IgdbDlcResource> Dlcs { get; set; }

        [JsonPropertyName("expansions")]
        public List<IgdbDlcResource> Expansions { get; set; }
    }

    // A DLC or expansion: an IGDB game of its own, expanded with its name and platform ids.
    public class IgdbDlcResource
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; }

        [JsonPropertyName("first_release_date")]
        public long? FirstReleaseDate { get; set; }

        [JsonPropertyName("platforms")]
        public List<long> Platforms { get; set; }
    }

    public class IgdbNamedResource
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; }

        // game_types use "type" rather than "name".
        [JsonPropertyName("type")]
        public string Type { get; set; }
    }

    public class IgdbImageResource
    {
        [JsonPropertyName("image_id")]
        public string ImageId { get; set; }
    }

    public class IgdbPlatformResource
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; }
    }

    public class IgdbAlternativeNameResource
    {
        [JsonPropertyName("name")]
        public string Name { get; set; }

        [JsonPropertyName("comment")]
        public string Comment { get; set; }
    }

    public class IgdbInvolvedCompanyResource
    {
        [JsonPropertyName("company")]
        public IgdbNamedResource Company { get; set; }

        [JsonPropertyName("developer")]
        public bool Developer { get; set; }

        [JsonPropertyName("publisher")]
        public bool Publisher { get; set; }

        [JsonPropertyName("porting")]
        public bool Porting { get; set; }
    }

    public class IgdbReleaseDateResource
    {
        [JsonPropertyName("date")]
        public long? Date { get; set; }

        [JsonPropertyName("platform")]
        public long? Platform { get; set; }

        [JsonPropertyName("release_region")]
        public IgdbReleaseRegionResource ReleaseRegion { get; set; }
    }

    public class IgdbReleaseRegionResource
    {
        [JsonPropertyName("region")]
        public string Region { get; set; }
    }
}
