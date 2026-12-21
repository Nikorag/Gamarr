using System.Collections.Generic;
using FluentValidation;
using NzbDrone.Core.Annotations;
using NzbDrone.Core.Validation;

namespace NzbDrone.Core.Notifications.Discord
{
    public class DiscordSettingsValidator : AbstractValidator<DiscordSettings>
    {
        public DiscordSettingsValidator()
        {
            RuleFor(c => c.WebHookUrl).IsValidUrl();
        }
    }

    public class DiscordSettings : NotificationSettingsBase<DiscordSettings>
    {
        public DiscordSettings()
        {
            // Set Default Fields
            GrabFields = new[]
            {
                (int)DiscordGrabFieldType.Overview,
                (int)DiscordGrabFieldType.Platform,
                (int)DiscordGrabFieldType.Genres,
                (int)DiscordGrabFieldType.Quality,
                (int)DiscordGrabFieldType.Group,
                (int)DiscordGrabFieldType.Size,
                (int)DiscordGrabFieldType.Links,
                (int)DiscordGrabFieldType.Release,
                (int)DiscordGrabFieldType.Poster,
                (int)DiscordGrabFieldType.Fanart,
                (int)DiscordGrabFieldType.Indexer,
                (int)DiscordGrabFieldType.CustomFormats,
                (int)DiscordGrabFieldType.CustomFormatScore,
                (int)DiscordGrabFieldType.MatchConfidence
            };
            ManualInteractionFields = new[]
            {
                (int)DiscordManualInteractionFieldType.Overview,
                (int)DiscordManualInteractionFieldType.Platform,
                (int)DiscordManualInteractionFieldType.Genres,
                (int)DiscordManualInteractionFieldType.Quality,
                (int)DiscordManualInteractionFieldType.Group,
                (int)DiscordManualInteractionFieldType.Size,
                (int)DiscordManualInteractionFieldType.Links,
                (int)DiscordManualInteractionFieldType.DownloadTitle,
                (int)DiscordManualInteractionFieldType.Poster,
                (int)DiscordManualInteractionFieldType.Fanart
            };
        }

        private static readonly DiscordSettingsValidator Validator = new();

        [FieldDefinition(0, Label = "NotificationsSettingsWebhookUrl", HelpText = "NotificationsDiscordSettingsWebhookUrlHelpText")]
        public string WebHookUrl { get; set; }

        [FieldDefinition(1, Label = "Username", Privacy = PrivacyLevel.UserName, HelpText = "NotificationsDiscordSettingsUsernameHelpText")]
        public string Username { get; set; }

        [FieldDefinition(2, Label = "NotificationsDiscordSettingsAvatar", HelpText = "NotificationsDiscordSettingsAvatarHelpText", Type = FieldType.Textbox)]
        public string Avatar { get; set; }

        [FieldDefinition(3, Label = "NotificationsDiscordSettingsAuthor", Advanced = true, HelpText = "NotificationsDiscordSettingsAuthorHelpText", Type = FieldType.Textbox)]
        public string Author { get; set; }

        [FieldDefinition(4, Label = "NotificationsDiscordSettingsOnGrabFields", Advanced = true, SelectOptions = typeof(DiscordGrabFieldType), HelpText = "NotificationsDiscordSettingsOnGrabFieldsHelpText", Type = FieldType.Select)]
        public IEnumerable<int> GrabFields { get; set; }

        [FieldDefinition(5, Label = "NotificationsDiscordSettingsOnManualInteractionFields", Advanced = true, SelectOptions = typeof(DiscordManualInteractionFieldType), HelpText = "NotificationsDiscordSettingsOnManualInteractionFieldsHelpText", Type = FieldType.Select)]
        public IEnumerable<int> ManualInteractionFields { get; set; }

        public override NzbDroneValidationResult Validate()
        {
            return new NzbDroneValidationResult(Validator.Validate(this));
        }
    }
}
