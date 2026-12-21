using System;
using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Qualities;

namespace NzbDrone.Core.Notifications.Webhook
{
    public class WebhookRelease
    {
        public WebhookRelease()
        {
        }

        public WebhookRelease(QualityModel quality, RemoteGame remoteGame)
        {
            Quality = quality.Quality.Name;
            QualityVersion = quality.Revision.Version;
            ReleaseGroup = remoteGame.ParsedRelease.ReleaseGroup;
            ReleaseTitle = remoteGame.Release.Title;
            Indexer = remoteGame.Release.Indexer;
            Size = remoteGame.Release.Size;
            CustomFormats = remoteGame.CustomFormats?.Select(x => x.Name).ToList();
            CustomFormatScore = remoteGame.CustomFormatScore;
            Languages = remoteGame.Languages;
            MatchConfidence = remoteGame.MatchConfidence;
            MatchOverridden = remoteGame.MatchOverridden;
            IndexerFlags = Enum.GetValues(typeof(IndexerFlags)).Cast<IndexerFlags>().Where(r => (remoteGame.Release.IndexerFlags & r) == r).Select(r => r.ToString()).ToList();
        }

        public string Quality { get; set; }
        public int QualityVersion { get; set; }
        public string ReleaseGroup { get; set; }
        public string ReleaseTitle { get; set; }
        public string Indexer { get; set; }
        public long Size { get; set; }
        public int CustomFormatScore { get; set; }
        public List<string> CustomFormats { get; set; }
        public List<Language> Languages { get; set; }
        public List<string> IndexerFlags { get; set; }
        public int MatchConfidence { get; set; }
        public bool MatchOverridden { get; set; }
    }
}
