using System;
using System.Collections.Generic;
using NzbDrone.Core.Games;

namespace NzbDrone.Core.GameMetadata
{
    // A game as described by one metadata source, already normalised to Gamarr's vocabulary.
    // Sources fill in what they know; the lookup service resolves platforms through the registry.
    public class GameMetadataResult
    {
        public GameMetadataResult()
        {
            AlternativeTitles = new List<GameAlternativeTitle>();
            Platforms = new List<GameMetadataPlatform>();
            Developers = new List<string>();
            Publishers = new List<string>();
            Genres = new List<string>();
            GameModes = new List<string>();
            Franchises = new List<string>();
            Images = new List<MediaCover.MediaCover>();
            ExternalIds = new List<GameExternalId>();
            Dlcs = new List<GameMetadataDlc>();
        }

        public string Source { get; set; }
        public string SourceId { get; set; }
        public string Url { get; set; }
        public string Title { get; set; }
        public string Slug { get; set; }
        public string Overview { get; set; }
        public GameType GameType { get; set; }
        public DateTime? FirstReleaseDate { get; set; }
        public int Year => FirstReleaseDate?.Year ?? 0;
        public List<GameAlternativeTitle> AlternativeTitles { get; set; }
        public List<GameMetadataPlatform> Platforms { get; set; }
        public List<string> Developers { get; set; }
        public List<string> Publishers { get; set; }
        public List<string> Genres { get; set; }
        public List<string> GameModes { get; set; }
        public List<string> Franchises { get; set; }
        public List<MediaCover.MediaCover> Images { get; set; }

        // Ids of the same game in other sources, when the source exposes them (IGDB external_games).
        public List<GameExternalId> ExternalIds { get; set; }

        // DLC and expansions, from sources that list them (IGDB).
        public List<GameMetadataDlc> Dlcs { get; set; }
    }

    public class GameMetadataDlc
    {
        public GameMetadataDlc()
        {
            SourcePlatformIds = new List<string>();
            PlatformIds = new List<string>();
        }

        public string SourceId { get; set; }
        public string Title { get; set; }
        public DateTime? ReleaseDate { get; set; }
        public List<string> SourcePlatformIds { get; set; }

        // Gamarr platform ids, resolved through the registry.
        public List<string> PlatformIds { get; set; }
    }

    public class GameMetadataPlatform
    {
        public GameMetadataPlatform()
        {
            RegionalReleases = new List<RegionalRelease>();
        }

        // The source's own platform id and name, kept for diagnostics and unmapped platforms.
        public string SourcePlatformId { get; set; }
        public string SourcePlatformName { get; set; }

        // Gamarr platform id, or null when the platform is not in the registry.
        public string PlatformId { get; set; }
        public DateTime? FirstReleaseDate { get; set; }
        public List<RegionalRelease> RegionalReleases { get; set; }
    }
}
