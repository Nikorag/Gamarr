using System.Collections.Generic;

namespace NzbDrone.Core.Notifications.Webhook
{
    public class WebhookImportPayload : WebhookPayload
    {
        public WebhookGame Game { get; set; }
        public WebhookPlatformRelease PlatformRelease { get; set; }
        public WebhookGameFile GameFile { get; set; }
        public bool IsUpgrade { get; set; }
        public List<WebhookGameFile> ReplacedFiles { get; set; }
        public string DownloadClient { get; set; }
        public string DownloadClientType { get; set; }
        public string DownloadId { get; set; }
        public string SourcePath { get; set; }
    }
}
