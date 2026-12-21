using System;
using System.Collections.Generic;
using NzbDrone.Core.History;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Qualities;
using Sonarr.Api.V3.CustomFormats;
using Sonarr.Http.REST;

namespace Gamarr.Api.V1.History
{
    public class HistoryResource : RestResource
    {
        public int GameId { get; set; }
        public string GameTitle { get; set; }
        public int PlatformReleaseId { get; set; }
        public string PlatformId { get; set; }
        public string Edition { get; set; }
        public string SourceTitle { get; set; }
        public List<Language> Languages { get; set; }
        public QualityModel Quality { get; set; }
        public List<CustomFormatResource> CustomFormats { get; set; }
        public int CustomFormatScore { get; set; }
        public bool QualityCutoffNotMet { get; set; }
        public DateTime Date { get; set; }
        public string DownloadId { get; set; }
        public GameHistoryEventType EventType { get; set; }
        public Dictionary<string, string> Data { get; set; }
    }

    public static class HistoryResourceMapper
    {
        public static HistoryResource ToResource(this GameHistory model)
        {
            if (model == null)
            {
                return null;
            }

            return new HistoryResource
            {
                Id = model.Id,
                GameId = model.GameId,
                GameTitle = model.Game?.Title,
                PlatformReleaseId = model.PlatformReleaseId,
                PlatformId = model.PlatformRelease?.PlatformId,
                Edition = model.PlatformRelease?.Edition,
                SourceTitle = model.SourceTitle,
                Languages = model.Languages,
                Quality = model.Quality,
                Date = model.Date,
                DownloadId = model.DownloadId,
                EventType = model.EventType,
                Data = model.Data
            };
        }
    }
}
