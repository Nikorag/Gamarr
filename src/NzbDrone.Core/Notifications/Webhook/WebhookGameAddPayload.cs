namespace NzbDrone.Core.Notifications.Webhook
{
    public class WebhookGameAddPayload : WebhookPayload
    {
        public WebhookGame Game { get; set; }
    }
}
