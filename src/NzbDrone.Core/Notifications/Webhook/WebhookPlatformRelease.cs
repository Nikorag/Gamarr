using System.Collections.Generic;
using NzbDrone.Core.Games;

namespace NzbDrone.Core.Notifications.Webhook
{
    public class WebhookPlatformRelease
    {
        public int Id { get; set; }
        public string PlatformId { get; set; }
        public string PlatformName { get; set; }
        public string Edition { get; set; }
        public string Path { get; set; }
        public bool Monitored { get; set; }
        public List<string> Tags { get; set; }

        public WebhookPlatformRelease()
        {
        }

        public WebhookPlatformRelease(PlatformRelease platformRelease, string platformName, List<string> tags)
        {
            Id = platformRelease.Id;
            PlatformId = platformRelease.PlatformId;
            PlatformName = platformName;
            Edition = platformRelease.Edition;
            Path = platformRelease.Path;
            Monitored = platformRelease.Monitored;
            Tags = tags;
        }
    }
}
