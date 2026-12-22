using System;
using System.Collections.Generic;
using System.Linq;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Games;
using NzbDrone.Core.MediaCover;

namespace NzbDrone.Core.GameMetadata.Igdb
{
    public static class IgdbMapper
    {
        private const string ImageBase = "https://images.igdb.com/igdb/image/upload";

        // Expanded field list shared by search and lookup.
        public const string Fields =
            "name,slug,summary,url,first_release_date,game_type.type," +
            "cover.image_id,screenshots.image_id,artworks.image_id," +
            "platforms.name,alternative_names.name,alternative_names.comment," +
            "involved_companies.company.name,involved_companies.developer,involved_companies.publisher,involved_companies.porting," +
            "genres.name,game_modes.name,franchise.name,franchises.name," +
            "release_dates.date,release_dates.platform,release_dates.release_region.region";

        // Only asked for when looking up one game: its DLC and expansions, with the platforms each is on.
        public const string DlcFields =
            "dlcs.name,dlcs.platforms,dlcs.first_release_date,expansions.name,expansions.platforms,expansions.first_release_date";

        public static GameMetadataResult Map(IgdbGameResource game)
        {
            var result = new GameMetadataResult
            {
                Source = ExternalIdSources.Igdb,
                SourceId = game.Id.ToString(),
                Url = game.Url,
                Title = game.Name,
                Slug = game.Slug,
                Overview = game.Summary,
                GameType = MapGameType(game.GameType?.Type),
                FirstReleaseDate = FromUnix(game.FirstReleaseDate),
                Genres = Names(game.Genres),
                GameModes = Names(game.GameModes),
                Franchises = Names(new[] { game.Franchise }.Concat(game.Franchises ?? Enumerable.Empty<IgdbNamedResource>())),
                Developers = Companies(game, c => c.Developer),
                Publishers = Companies(game, c => c.Publisher)
            };

            result.AlternativeTitles = (game.AlternativeNames ?? new List<IgdbAlternativeNameResource>())
                .Where(a => a.Name.IsNotNullOrWhiteSpace() && a.Name != game.Name)
                .Select(a => new GameAlternativeTitle
                {
                    Title = a.Name,
                    CleanTitle = GameTitleNormalizer.Clean(a.Name),
                    Comment = a.Comment,
                    Region = RegionFromComment(a.Comment)
                })
                .DistinctBy(a => a.CleanTitle)
                .ToList();

            result.Platforms = MapPlatforms(game);
            result.Dlcs = (game.Dlcs ?? new List<IgdbDlcResource>())
                .Concat(game.Expansions ?? new List<IgdbDlcResource>())
                .Where(d => d.Name.IsNotNullOrWhiteSpace())
                .DistinctBy(d => d.Id)
                .Select(d => new GameMetadataDlc
                {
                    SourceId = d.Id.ToString(),
                    Title = d.Name,
                    ReleaseDate = FromUnix(d.FirstReleaseDate),
                    SourcePlatformIds = (d.Platforms ?? new List<long>()).Select(p => p.ToString()).ToList()
                })
                .ToList();
            result.Images = MapImages(game);
            result.ExternalIds.Add(new GameExternalId { Source = ExternalIdSources.Igdb, ExternalId = result.SourceId, Url = game.Url });

            return result;
        }

        private static List<GameMetadataPlatform> MapPlatforms(IgdbGameResource game)
        {
            var releaseDates = game.ReleaseDates ?? new List<IgdbReleaseDateResource>();

            return (game.Platforms ?? new List<IgdbPlatformResource>()).Select(p =>
            {
                var dates = releaseDates.Where(d => d.Platform == p.Id && d.Date.HasValue).ToList();

                return new GameMetadataPlatform
                {
                    SourcePlatformId = p.Id.ToString(),
                    SourcePlatformName = p.Name,
                    FirstReleaseDate = dates.Select(d => FromUnix(d.Date)).Min(),
                    RegionalReleases = dates
                        .GroupBy(d => MapRegion(d.ReleaseRegion?.Region))
                        .Select(g => new RegionalRelease { Region = g.Key, ReleaseDate = g.Select(d => FromUnix(d.Date)).Min() })
                        .OrderBy(r => r.ReleaseDate)
                        .ToList()
                };
            }).ToList();
        }

        private static List<MediaCover.MediaCover> MapImages(IgdbGameResource game)
        {
            var images = new List<MediaCover.MediaCover>();

            if (game.Cover?.ImageId != null)
            {
                images.Add(new MediaCover.MediaCover(MediaCoverTypes.Poster, ImageUrl("t_cover_big_2x", game.Cover.ImageId)));
            }

            var fanart = game.Artworks?.FirstOrDefault() ?? game.Screenshots?.FirstOrDefault();

            if (fanart?.ImageId != null)
            {
                images.Add(new MediaCover.MediaCover(MediaCoverTypes.Fanart, ImageUrl("t_1080p", fanart.ImageId)));
            }

            images.AddRange((game.Screenshots ?? new List<IgdbImageResource>())
                .Where(s => s.ImageId != null)
                .Take(10)
                .Select(s => new MediaCover.MediaCover(MediaCoverTypes.Screenshot, ImageUrl("t_screenshot_big", s.ImageId))));

            return images;
        }

        public static string ImageUrl(string size, string imageId)
        {
            return $"{ImageBase}/{size}/{imageId}.jpg";
        }

        public static GameType MapGameType(string type)
        {
            switch (type?.Trim().ToLowerInvariant())
            {
                case "main game": return GameType.MainGame;
                case "remake": return GameType.Remake;
                case "remaster": return GameType.Remaster;
                case "port": return GameType.Port;
                case "expansion": return GameType.Expansion;
                case "standalone expansion": return GameType.StandaloneExpansion;
                case "dlc":
                case "dlc / addon": return GameType.Dlc;
                case "bundle":
                case "pack": return GameType.Bundle;
                case "mod": return GameType.Mod;
                case "episode": return GameType.Episode;
                case "season": return GameType.Season;
                case "expanded game": return GameType.Expanded;
                default: return GameType.Unknown;
            }
        }

        // release_date_regions.region values.
        public static Region MapRegion(string region)
        {
            switch (region?.Trim().ToLowerInvariant())
            {
                case "europe": return Region.Europe;
                case "north_america": return Region.Usa;
                case "australia": return Region.Australia;
                case "new_zealand": return Region.NewZealand;
                case "japan": return Region.Japan;
                case "china": return Region.China;
                case "asia": return Region.Asia;
                case "worldwide": return Region.World;
                case "korea": return Region.Korea;
                case "brazil": return Region.Brazil;
                default: return Region.Unknown;
            }
        }

        // Alternative-name comments are free text such as "Japanese title" or "European title".
        private static Region RegionFromComment(string comment)
        {
            if (comment.IsNullOrWhiteSpace())
            {
                return Region.Unknown;
            }

            var c = comment.ToLowerInvariant();

            if (c.Contains("japan"))
            {
                return Region.Japan;
            }

            if (c.Contains("europe") || c.Contains("pal"))
            {
                return Region.Europe;
            }

            if (c.Contains("america") || c.Contains("usa") || c.Contains("us title"))
            {
                return Region.Usa;
            }

            if (c.Contains("korea"))
            {
                return Region.Korea;
            }

            if (c.Contains("chin"))
            {
                return Region.China;
            }

            if (c.Contains("german"))
            {
                return Region.Germany;
            }

            if (c.Contains("french") || c.Contains("france"))
            {
                return Region.France;
            }

            return Region.Unknown;
        }

        private static List<string> Names(IEnumerable<IgdbNamedResource> items)
        {
            return (items ?? Enumerable.Empty<IgdbNamedResource>())
                .Where(i => i != null && i.Name.IsNotNullOrWhiteSpace())
                .Select(i => i.Name)
                .Distinct()
                .ToList();
        }

        private static List<string> Companies(IgdbGameResource game, Func<IgdbInvolvedCompanyResource, bool> predicate)
        {
            return (game.InvolvedCompanies ?? new List<IgdbInvolvedCompanyResource>())
                .Where(predicate)
                .Where(c => c.Company?.Name != null)
                .Select(c => c.Company.Name)
                .Distinct()
                .ToList();
        }

        private static DateTime? FromUnix(long? seconds)
        {
            return seconds.HasValue ? DateTimeOffset.FromUnixTimeSeconds(seconds.Value).UtcDateTime : null;
        }
    }
}
