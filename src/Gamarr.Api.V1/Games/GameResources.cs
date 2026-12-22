using System;
using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.GameMetadata;
using NzbDrone.Core.Games;
using NzbDrone.Core.Languages;
using NzbDrone.Core.MediaCover;
using NzbDrone.Core.Platforms;
using Sonarr.Http.REST;

namespace Gamarr.Api.V1.Games
{
    // A copy of a platform release in the library.
    public class GameFileResource : RestResource
    {
        public int? ComponentId { get; set; }
        public string RelativePath { get; set; }
        public long Size { get; set; }
        public int FileCount { get; set; }
        public int DiscCount { get; set; }
        public NzbDrone.Core.Qualities.QualityModel Quality { get; set; }
        public List<Region> Regions { get; set; }
        public string Revision { get; set; }
        public string ReleaseName { get; set; }
        public VerificationStatus Verification { get; set; }
        public string VerifiedAgainst { get; set; }
        public DateTime DateAdded { get; set; }
    }

    public class GameResource : RestResource
    {
        public string Title { get; set; }
        public string SortTitle { get; set; }
        public string TitleSlug { get; set; }
        public string Overview { get; set; }
        public GameType GameType { get; set; }
        public int Year { get; set; }
        public DateTime? FirstReleaseDate { get; set; }
        public List<AlternativeTitleResource> AlternativeTitles { get; set; }
        public List<string> Developers { get; set; }
        public List<string> Publishers { get; set; }
        public List<string> Genres { get; set; }
        public List<string> GameModes { get; set; }
        public List<string> Franchises { get; set; }
        public List<MediaCover> Images { get; set; }
        public string MetadataSource { get; set; }
        public string MetadataId { get; set; }
        public List<ExternalIdResource> ExternalIds { get; set; }
        public bool Monitored { get; set; }
        public HashSet<int> Tags { get; set; }
        public DateTime Added { get; set; }
        public DateTime? LastInfoSync { get; set; }
        public List<PlatformReleaseResource> PlatformReleases { get; set; }
        public GameStatisticsResource Statistics { get; set; }
    }

    public class AlternativeTitleResource
    {
        public string Title { get; set; }
        public Region Region { get; set; }
    }

    public class ExternalIdResource
    {
        public string Source { get; set; }
        public string ExternalId { get; set; }
        public string Url { get; set; }
    }

    public class GameStatisticsResource
    {
        public int PlatformCount { get; set; }
        public int MonitoredPlatformCount { get; set; }
        public int AvailablePlatformCount { get; set; }
        public int FileCount { get; set; }
        public long SizeOnDisk { get; set; }
    }

    public class PlatformReleaseResource : RestResource
    {
        public int GameId { get; set; }
        public string PlatformId { get; set; }
        public string PlatformName { get; set; }
        public string PlatformShortName { get; set; }
        public string Title { get; set; }
        public string Edition { get; set; }
        public DateTime? ReleaseDate { get; set; }
        public List<RegionalRelease> RegionalReleases { get; set; }
        public bool Monitored { get; set; }
        public bool MonitorUpdates { get; set; }
        public VariantMonitoring VariantMonitoring { get; set; }
        public List<Region> PreferredRegions { get; set; }
        public List<Language> PreferredLanguages { get; set; }
        public int QualityProfileId { get; set; }
        public string RootFolderPath { get; set; }
        public string Path { get; set; }
        public GameStatus Status { get; set; }

        // A copy of the game itself is in the library (not only an update or DLC).
        public bool HasGame { get; set; }
        public HashSet<int> Tags { get; set; }
        public DateTime Added { get; set; }
        public DateTime? LastSearchTime { get; set; }
        public int FileCount { get; set; }
        public long SizeOnDisk { get; set; }
        public List<GameFileResource> Files { get; set; }
    }

    public class PlatformReleaseMonitorResource
    {
        public List<int> Ids { get; set; }
        public bool Monitored { get; set; }
    }

    public class AddGameResource
    {
        public AddGameResource()
        {
            Platforms = new List<AddPlatformReleaseOptions>();
            PreferredRegions = new List<Region>();
            PreferredLanguages = new List<Language>();
            Tags = new HashSet<int>();
            Monitored = true;
        }

        public string Source { get; set; }
        public string SourceId { get; set; }
        public List<AddPlatformReleaseOptions> Platforms { get; set; }
        public bool Monitored { get; set; }
        public int QualityProfileId { get; set; }
        public string RootFolderPath { get; set; }
        public VariantMonitoring VariantMonitoring { get; set; }
        public List<Region> PreferredRegions { get; set; }
        public List<Language> PreferredLanguages { get; set; }
        public HashSet<int> Tags { get; set; }
        public bool SearchOnAdd { get; set; }

        public AddGameOptions ToOptions()
        {
            return new AddGameOptions
            {
                Source = Source,
                SourceId = SourceId,
                Platforms = Platforms,
                Monitored = Monitored,
                QualityProfileId = QualityProfileId,
                RootFolderPath = RootFolderPath,
                VariantMonitoring = VariantMonitoring,
                PreferredRegions = PreferredRegions ?? new List<Region>(),
                PreferredLanguages = PreferredLanguages ?? new List<Language>(),
                Tags = Tags ?? new HashSet<int>(),
                SearchOnAdd = SearchOnAdd
            };
        }
    }

    public class GameLookupResource
    {
        public string Source { get; set; }
        public string SourceId { get; set; }
        public string Url { get; set; }
        public string Title { get; set; }
        public string Overview { get; set; }
        public GameType GameType { get; set; }
        public int Year { get; set; }
        public DateTime? FirstReleaseDate { get; set; }
        public List<string> Developers { get; set; }
        public List<string> Publishers { get; set; }
        public List<string> Genres { get; set; }
        public List<AlternativeTitleResource> AlternativeTitles { get; set; }
        public List<MediaCover> Images { get; set; }
        public string RemotePoster { get; set; }
        public List<GameLookupPlatformResource> Platforms { get; set; }

        // Set when the game is already in the library.
        public int? GameId { get; set; }
        public string TitleSlug { get; set; }
    }

    public class GameLookupPlatformResource
    {
        public string PlatformId { get; set; }
        public string PlatformName { get; set; }
        public string SourcePlatformName { get; set; }
        public DateTime? ReleaseDate { get; set; }
        public List<Region> Regions { get; set; }
        public bool InLibrary { get; set; }
    }

    public static class GameResourceMapper
    {
        public static GameResource ToResource(this Game game, List<PlatformReleaseResource> releases, List<GameExternalId> externalIds)
        {
            return new GameResource
            {
                Id = game.Id,
                Title = game.Title,
                SortTitle = game.SortTitle,
                TitleSlug = game.TitleSlug,
                Overview = game.Overview,
                GameType = game.GameType,
                Year = game.Year,
                FirstReleaseDate = game.FirstReleaseDate,
                AlternativeTitles = game.AlternativeTitles.Select(a => new AlternativeTitleResource { Title = a.Title, Region = a.Region }).ToList(),
                Developers = game.Developers,
                Publishers = game.Publishers,
                Genres = game.Genres,
                GameModes = game.GameModes,
                Franchises = game.Franchises,
                Images = game.Images.Select(i => new MediaCover(i.CoverType, i.RemoteUrl)).ToList(),
                MetadataSource = game.MetadataSource,
                MetadataId = game.MetadataId,
                ExternalIds = externalIds.Select(e => new ExternalIdResource { Source = e.Source, ExternalId = e.ExternalId, Url = e.Url }).ToList(),
                Monitored = game.Monitored,
                Tags = game.Tags,
                Added = game.Added,
                LastInfoSync = game.LastInfoSync,
                PlatformReleases = releases,
                Statistics = new GameStatisticsResource
                {
                    PlatformCount = releases.Count,
                    MonitoredPlatformCount = releases.Count(r => r.Monitored),
                    AvailablePlatformCount = releases.Count(r => r.HasGame),
                    FileCount = releases.Sum(r => r.FileCount),
                    SizeOnDisk = releases.Sum(r => r.SizeOnDisk)
                }
            };
        }

        // nonBaseComponentIds: components that are updates or DLC, whose files aren't the game.
        public static PlatformReleaseResource ToResource(this PlatformRelease release, PlatformDefinition platform, List<GameFile> files, HashSet<int> nonBaseComponentIds)
        {
            return new PlatformReleaseResource
            {
                Id = release.Id,
                GameId = release.GameId,
                PlatformId = release.PlatformId,
                PlatformName = platform?.Name ?? release.PlatformId,
                PlatformShortName = platform?.ShortName ?? release.PlatformId,
                Title = release.Title,
                Edition = release.Edition,
                ReleaseDate = release.ReleaseDate,
                RegionalReleases = release.RegionalReleases,
                Monitored = release.Monitored,
                MonitorUpdates = release.MonitorUpdates,
                VariantMonitoring = release.VariantMonitoring,
                PreferredRegions = release.PreferredRegions,
                PreferredLanguages = release.PreferredLanguages,
                QualityProfileId = release.QualityProfileId,
                RootFolderPath = release.RootFolderPath,
                Path = release.Path,
                Status = release.Status,
                HasGame = files.Any(f => f.ComponentId == null || !nonBaseComponentIds.Contains(f.ComponentId.Value)),
                Tags = release.Tags,
                Added = release.Added,
                LastSearchTime = release.LastSearchTime,
                FileCount = files.Count,
                SizeOnDisk = files.Sum(f => f.Size),
                Files = files.Select(f => f.ToResource()).ToList()
            };
        }

        public static GameFileResource ToResource(this GameFile file)
        {
            return new GameFileResource
            {
                Id = file.Id,
                ComponentId = file.ComponentId,
                RelativePath = file.RelativePath,
                Size = file.Size,
                FileCount = file.Parts.Count,
                DiscCount = file.DiscCount,
                Quality = file.Quality,
                Regions = file.Regions,
                Revision = file.Revision,
                ReleaseName = file.ReleaseName,
                Verification = file.Verification,
                VerifiedAgainst = file.VerifiedAgainst,
                DateAdded = file.DateAdded
            };
        }

        public static void ApplyTo(this PlatformReleaseResource resource, PlatformRelease release)
        {
            release.Title = resource.Title;
            release.Edition = string.IsNullOrWhiteSpace(resource.Edition) ? null : resource.Edition.Trim();
            release.Monitored = resource.Monitored;
            release.MonitorUpdates = resource.MonitorUpdates;
            release.VariantMonitoring = resource.VariantMonitoring;
            release.PreferredRegions = resource.PreferredRegions ?? new List<Region>();
            release.PreferredLanguages = resource.PreferredLanguages ?? new List<Language>();
            release.QualityProfileId = resource.QualityProfileId;
            release.RootFolderPath = resource.RootFolderPath;
            release.Tags = resource.Tags ?? new HashSet<int>();
        }

        public static GameLookupResource ToLookupResource(this GameMetadataResult result, IPlatformRegistry registry)
        {
            return new GameLookupResource
            {
                Source = result.Source,
                SourceId = result.SourceId,
                Url = result.Url,
                Title = result.Title,
                Overview = result.Overview,
                GameType = result.GameType,
                Year = result.Year,
                FirstReleaseDate = result.FirstReleaseDate,
                Developers = result.Developers,
                Publishers = result.Publishers,
                Genres = result.Genres,
                AlternativeTitles = result.AlternativeTitles.Select(a => new AlternativeTitleResource { Title = a.Title, Region = a.Region }).ToList(),
                Images = result.Images.Select(i => new MediaCover(i.CoverType, i.RemoteUrl)).ToList(),
                RemotePoster = result.Images.FirstOrDefault(i => i.CoverType == MediaCoverTypes.Poster)?.RemoteUrl,
                Platforms = result.Platforms
                    .Where(p => p.PlatformId != null)
                    .GroupBy(p => p.PlatformId)
                    .Select(g => new GameLookupPlatformResource
                    {
                        PlatformId = g.Key,
                        PlatformName = registry.Find(g.Key)?.Name ?? g.Key,
                        SourcePlatformName = g.First().SourcePlatformName,
                        ReleaseDate = g.Min(p => p.FirstReleaseDate),
                        Regions = g.SelectMany(p => p.RegionalReleases).Select(r => r.Region).Distinct().ToList()
                    })
                    .OrderBy(p => p.ReleaseDate ?? DateTime.MaxValue)
                    .ToList()
            };
        }
    }
}
