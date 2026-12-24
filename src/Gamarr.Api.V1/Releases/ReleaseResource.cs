using System;
using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Qualities;
using Sonarr.Api.V3.CustomFormats;
using Sonarr.Http.REST;

namespace Gamarr.Api.V1.Releases
{
    public class ReleaseResource : RestResource
    {
        public string Guid { get; set; }
        public string Title { get; set; }
        public long Size { get; set; }
        public int Age { get; set; }
        public double AgeHours { get; set; }
        public double AgeMinutes { get; set; }
        public DateTime PublishDate { get; set; }
        public int IndexerId { get; set; }
        public string Indexer { get; set; }

        // The site a release comes from, for indexers that search several (the Direct indexer).
        public string Origin { get; set; }
        public int IndexerFlags { get; set; }
        public List<int> Categories { get; set; }
        public DownloadProtocol Protocol { get; set; }
        public string DownloadUrl { get; set; }
        public string InfoUrl { get; set; }
        public string CommentUrl { get; set; }
        public string MagnetUrl { get; set; }
        public string InfoHash { get; set; }
        public int? Seeders { get; set; }
        public int? Leechers { get; set; }

        // What the title says.
        public string ParsedTitle { get; set; }
        public string ParsedPlatformId { get; set; }
        public List<Region> Regions { get; set; }
        public List<Language> Languages { get; set; }
        public string Revision { get; set; }
        public string Version { get; set; }
        public int DiscNumber { get; set; }
        public string Edition { get; set; }
        public RomReleaseFlags Flags { get; set; }
        public GameReleaseContentType ContentType { get; set; }
        public GameReleaseFormat Format { get; set; }
        public DumpConvention Convention { get; set; }
        public string ReleaseGroup { get; set; }
        public QualityModel Quality { get; set; }
        public int QualityWeight { get; set; }

        // What it was matched to.
        public int? GameId { get; set; }
        public string GameTitle { get; set; }
        public int? PlatformReleaseId { get; set; }
        public string PlatformId { get; set; }
        public int MatchConfidence { get; set; }
        public bool MatchAmbiguous { get; set; }
        public bool MatchOverridden { get; set; }
        public bool AutomaticMatch { get; set; }
        public List<string> MatchRejections { get; set; }
        public List<ReleaseMatchCandidateResource> MatchCandidates { get; set; }

        public List<CustomFormatResource> CustomFormats { get; set; }
        public int CustomFormatScore { get; set; }

        public bool Approved { get; set; }
        public bool TemporarilyRejected { get; set; }
        public bool Rejected { get; set; }
        public List<string> Rejections { get; set; }
        public bool DownloadAllowed { get; set; }
        public int ReleaseWeight { get; set; }

        // Grab and push only.
        public int? DownloadClientId { get; set; }
        public string DownloadClient { get; set; }

        // Grab only: grab this release for the platform release given instead of the one it was matched to.
        public bool? ShouldOverride { get; set; }
        public int? OverridePlatformReleaseId { get; set; }
    }

    public class ReleaseMatchCandidateResource
    {
        public int PlatformReleaseId { get; set; }
        public int GameId { get; set; }
        public string PlatformId { get; set; }
        public string Edition { get; set; }
    }

    public static class ReleaseResourceMapper
    {
        public static ReleaseResource ToResource(this DownloadDecision decision, int matchConfidenceThreshold)
        {
            var remoteGame = decision.RemoteGame;
            var release = remoteGame.Release;
            var parsed = remoteGame.ParsedRelease;
            var match = remoteGame.Match;
            var torrent = release as TorrentInfo;

            return new ReleaseResource
            {
                Guid = release.Guid,
                Title = release.Title,
                Size = release.Size,
                Age = release.Age,
                AgeHours = release.AgeHours,
                AgeMinutes = release.AgeMinutes,
                PublishDate = release.PublishDate,
                IndexerId = release.IndexerId,
                Indexer = release.Indexer,
                Origin = release.Origin,
                IndexerFlags = (int)release.IndexerFlags,
                Categories = release.Categories,
                Protocol = release.DownloadProtocol,
                DownloadUrl = release.DownloadUrl,
                InfoUrl = release.InfoUrl,
                CommentUrl = release.CommentUrl,
                MagnetUrl = torrent?.MagnetUrl,
                InfoHash = torrent?.InfoHash,
                Seeders = torrent?.Seeders,
                Leechers = torrent?.Peers.HasValue == true && torrent.Seeders.HasValue ? torrent.Peers.Value - torrent.Seeders.Value : null,

                ParsedTitle = parsed?.Title,
                ParsedPlatformId = parsed?.PlatformId,
                Regions = parsed?.Regions ?? new List<Region>(),
                Languages = remoteGame.Languages,
                Revision = parsed?.Revision,
                Version = parsed?.Version,
                DiscNumber = parsed?.DiscNumber ?? 0,
                Edition = parsed?.Edition,
                Flags = parsed?.Flags ?? RomReleaseFlags.None,
                ContentType = parsed?.ContentType ?? GameReleaseContentType.Game,
                Format = parsed?.Format ?? GameReleaseFormat.Unknown,
                Convention = parsed?.Convention ?? DumpConvention.Unknown,
                ReleaseGroup = parsed?.ReleaseGroup,
                Quality = remoteGame.Quality,

                GameId = remoteGame.Game?.Id,
                GameTitle = remoteGame.Game?.Title,
                PlatformReleaseId = remoteGame.PlatformRelease?.Id,
                PlatformId = remoteGame.PlatformRelease?.PlatformId,
                MatchConfidence = remoteGame.MatchConfidence,
                MatchAmbiguous = match?.IsAmbiguous ?? false,
                MatchOverridden = remoteGame.MatchOverridden,
                AutomaticMatch = remoteGame.MatchOverridden || (match?.IsMatch == true && remoteGame.MatchConfidence >= matchConfidenceThreshold),
                MatchRejections = match?.Rejections ?? new List<string>(),
                MatchCandidates = (match?.Candidates ?? new List<PlatformRelease>()).Select(c => new ReleaseMatchCandidateResource
                {
                    PlatformReleaseId = c.Id,
                    GameId = c.GameId,
                    PlatformId = c.PlatformId,
                    Edition = c.Edition
                }).ToList(),

                CustomFormats = remoteGame.CustomFormats?.ToResource(false) ?? new List<CustomFormatResource>(),
                CustomFormatScore = remoteGame.CustomFormatScore,

                Approved = decision.Approved,
                TemporarilyRejected = decision.TemporarilyRejected,
                Rejected = decision.Rejected,
                Rejections = decision.Rejections.Select(r => r.Message).ToList(),
                DownloadAllowed = remoteGame.DownloadAllowed
            };
        }

        public static ReleaseInfo ToModel(this ReleaseResource resource)
        {
            ReleaseInfo model;

            if (resource.Protocol == DownloadProtocol.Torrent)
            {
                model = new TorrentInfo
                {
                    MagnetUrl = resource.MagnetUrl,
                    InfoHash = resource.InfoHash,
                    Seeders = resource.Seeders,
                    Peers = resource.Seeders.HasValue && resource.Leechers.HasValue ? resource.Seeders + resource.Leechers : null
                };
            }
            else
            {
                model = new ReleaseInfo();
            }

            model.Guid = resource.Guid;
            model.Title = resource.Title;
            model.Size = resource.Size;
            model.DownloadUrl = resource.DownloadUrl;
            model.InfoUrl = resource.InfoUrl;
            model.CommentUrl = resource.CommentUrl;
            model.IndexerId = resource.IndexerId;
            model.Indexer = resource.Indexer;
            model.Origin = resource.Origin;
            model.IndexerFlags = (IndexerFlags)resource.IndexerFlags;
            model.DownloadProtocol = resource.Protocol;
            model.Categories = resource.Categories ?? new List<int>();
            model.PublishDate = resource.PublishDate.ToUniversalTime();

            return model;
        }
    }
}
