using System;
using System.Collections.Generic;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Datastore;

namespace NzbDrone.Core.Games
{
    // A game as a work, independent of the platforms it was released on.
    // The monitored, downloadable unit is the PlatformRelease.
    public class Game : ModelBase
    {
        public Game()
        {
            AlternativeTitles = new List<GameAlternativeTitle>();
            Developers = new List<string>();
            Publishers = new List<string>();
            Genres = new List<string>();
            GameModes = new List<string>();
            Franchises = new List<string>();
            Images = new List<MediaCover.MediaCover>();
            Tags = new HashSet<int>();
        }

        public string Title { get; set; }
        public string CleanTitle { get; set; }
        public string SortTitle { get; set; }
        public string TitleSlug { get; set; }
        public string Overview { get; set; }
        public GameType GameType { get; set; }
        public int Year { get; set; }
        public DateTime? FirstReleaseDate { get; set; }
        public List<GameAlternativeTitle> AlternativeTitles { get; set; }
        public List<string> Developers { get; set; }
        public List<string> Publishers { get; set; }
        public List<string> Genres { get; set; }
        public List<string> GameModes { get; set; }
        public List<string> Franchises { get; set; }
        public List<MediaCover.MediaCover> Images { get; set; }

        // Source of the metadata Gamarr refreshes this game from, and the id within it.
        public string MetadataSource { get; set; }
        public string MetadataId { get; set; }

        public bool Monitored { get; set; }
        public HashSet<int> Tags { get; set; }
        public DateTime Added { get; set; }
        public DateTime? LastInfoSync { get; set; }

        public override string ToString()
        {
            return string.Format("[{0}][{1}]", MetadataId, Title.NullSafe());
        }
    }
}
