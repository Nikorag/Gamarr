using System;
using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Queue;
using Sonarr.Api.V3.CustomFormats;
using Sonarr.Http.REST;

namespace Gamarr.Api.V1.Queue
{
    public class QueueResource : RestResource
    {
        public int? GameId { get; set; }
        public string GameTitle { get; set; }
        public int? PlatformReleaseId { get; set; }
        public string PlatformId { get; set; }
        public string Edition { get; set; }

        // Whether Gamarr grabbed this download. Downloads it didn't grab are only matched for display.
        public bool GameRequested { get; set; }
        public int MatchConfidence { get; set; }
        public bool MatchOverridden { get; set; }

        public List<Language> Languages { get; set; }
        public QualityModel Quality { get; set; }
        public List<CustomFormatResource> CustomFormats { get; set; }
        public int CustomFormatScore { get; set; }
        public decimal Size { get; set; }
        public decimal SizeLeft { get; set; }
        public TimeSpan? TimeLeft { get; set; }
        public string Title { get; set; }
        public DateTime? EstimatedCompletionTime { get; set; }
        public DateTime? Added { get; set; }
        public QueueStatus Status { get; set; }
        public TrackedDownloadStatus? TrackedDownloadStatus { get; set; }
        public TrackedDownloadState? TrackedDownloadState { get; set; }
        public List<TrackedDownloadStatusMessage> StatusMessages { get; set; }
        public string ErrorMessage { get; set; }
        public string DownloadId { get; set; }
        public DownloadProtocol Protocol { get; set; }
        public string DownloadClient { get; set; }
        public bool DownloadClientHasPostImportCategory { get; set; }
        public string Indexer { get; set; }
        public string OutputPath { get; set; }
    }

    public static class QueueResourceMapper
    {
        public static QueueResource ToResource(this NzbDrone.Core.Queue.Queue model)
        {
            if (model == null)
            {
                return null;
            }

            var remoteGame = model.RemoteGame;

            return new QueueResource
            {
                Id = model.Id,
                GameId = model.Game?.Id,
                GameTitle = model.Game?.Title,
                PlatformReleaseId = model.PlatformRelease?.Id,
                PlatformId = model.PlatformRelease?.PlatformId,
                Edition = model.PlatformRelease?.Edition,
                GameRequested = remoteGame?.GameRequested ?? false,
                MatchConfidence = remoteGame?.MatchConfidence ?? 0,
                MatchOverridden = remoteGame?.MatchOverridden ?? false,
                Languages = model.Languages,
                Quality = model.Quality,
                CustomFormats = remoteGame?.CustomFormats?.ToResource(false) ?? new List<CustomFormatResource>(),
                CustomFormatScore = remoteGame?.CustomFormatScore ?? 0,
                Size = model.Size,
                SizeLeft = model.SizeLeft,
                TimeLeft = model.TimeLeft,
                Title = model.Title,
                EstimatedCompletionTime = model.EstimatedCompletionTime,
                Added = model.Added,
                Status = model.Status,
                TrackedDownloadStatus = model.TrackedDownloadStatus,
                TrackedDownloadState = model.TrackedDownloadState,
                StatusMessages = model.StatusMessages,
                ErrorMessage = model.ErrorMessage,
                DownloadId = model.DownloadId,
                Protocol = model.Protocol,
                DownloadClient = model.DownloadClient,
                DownloadClientHasPostImportCategory = model.DownloadClientHasPostImportCategory,
                Indexer = model.Indexer,
                OutputPath = model.OutputPath
            };
        }

        public static List<QueueResource> ToResource(this IEnumerable<NzbDrone.Core.Queue.Queue> models)
        {
            return models.Select(ToResource).ToList();
        }
    }
}
