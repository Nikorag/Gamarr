using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

namespace NzbDrone.Core.Notifications.Webhook
{
    [JsonConverter(typeof(StringEnumConverter), converterParameters: typeof(DefaultNamingStrategy))]
    public enum WebhookEventType
    {
        Test,
        Grab,
        GameAdd,
        GameDelete,
        Health,
        ApplicationUpdate,
        HealthRestored,
        ManualInteractionRequired,
        Import
    }
}
