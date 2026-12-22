using System;
using System.Collections.Generic;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.Download.Clients;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Components;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Qualities;

namespace NzbDrone.Core.Parser.Model
{
    // A release found on an indexer (or pushed by a user), with what Gamarr understood of it: the parsed
    // name, the game and platform release it matched, its ROM quality and custom format score.
    public class RemoteGame
    {
        public RemoteGame()
        {
            CustomFormats = new List<CustomFormat>();
            Languages = new List<Language>();
        }

        public ReleaseInfo Release { get; set; }
        public ParsedGameRelease ParsedRelease { get; set; }
        public GameReleaseMatch Match { get; set; }
        public Game Game { get; set; }
        public PlatformRelease PlatformRelease { get; set; }

        // The part of the platform release the release is: its base game, an update or a DLC. A new update
        // version is a component that isn't saved yet.
        public GameComponent Component { get; set; }

        // Why no component could be chosen (an unknown DLC, an update without a version).
        public string ComponentProblem { get; set; }
        public QualityModel Quality { get; set; }
        public List<Language> Languages { get; set; }

        // The user chose the game and platform release for this release, overriding the match engine.
        public bool MatchOverridden { get; set; }

        // The release was found by a search for this platform release.
        public bool GameRequested { get; set; }
        public bool DownloadAllowed { get; set; }
        public TorrentSeedConfiguration SeedConfiguration { get; set; }
        public List<CustomFormat> CustomFormats { get; set; }
        public int CustomFormatScore { get; set; }
        public ReleaseSourceType ReleaseSource { get; set; }

        public int MatchConfidence => MatchOverridden ? 100 : Match?.Confidence ?? 0;

        // Tags of the game and of the platform release, which together decide the download client, delay profile,
        // release profiles and indexers that apply.
        public HashSet<int> Tags
        {
            get
            {
                var tags = new HashSet<int>();

                if (Game?.Tags != null)
                {
                    tags.UnionWith(Game.Tags);
                }

                if (PlatformRelease?.Tags != null)
                {
                    tags.UnionWith(PlatformRelease.Tags);
                }

                return tags;
            }
        }

        // A game released in the last two weeks; download clients can give these a higher priority.
        public bool IsRecentRelease()
        {
            var released = PlatformRelease?.ReleaseDate ?? Game?.FirstReleaseDate;

            return released.HasValue && released.Value >= DateTime.UtcNow.Date.AddDays(-14);
        }

        public override string ToString()
        {
            return Release.Title;
        }
    }

    public enum ReleaseSourceType
    {
        Unknown = 0,
        Rss = 1,
        Search = 2,
        UserInvokedSearch = 3,
        InteractiveSearch = 4,
        ReleasePush = 5
    }
}
