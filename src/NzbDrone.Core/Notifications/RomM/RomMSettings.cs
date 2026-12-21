using FluentValidation;
using NzbDrone.Core.Annotations;
using NzbDrone.Core.Validation;

namespace NzbDrone.Core.Notifications.RomM
{
    public class RomMSettingsValidator : AbstractValidator<RomMSettings>
    {
        public RomMSettingsValidator()
        {
            RuleFor(c => c.Url).IsValidUrl();
            RuleFor(c => c.ApiToken).NotEmpty()
                .Must(t => t == null || t.StartsWith("rmm_"))
                .WithMessage("RomM client API tokens start with rmm_");
        }
    }

    public class RomMSettings : NotificationSettingsBase<RomMSettings>
    {
        private static readonly RomMSettingsValidator Validator = new();

        public RomMSettings()
        {
            ScanChangedPlatformsOnly = true;
        }

        [FieldDefinition(0, Label = "Url", HelpText = "NotificationsRomMSettingsUrlHelpText", Placeholder = "http://romm:8080")]
        public string Url { get; set; }

        [FieldDefinition(1, Label = "ApiKey", Privacy = PrivacyLevel.ApiKey, HelpText = "NotificationsRomMSettingsApiTokenHelpText")]
        public string ApiToken { get; set; }

        [FieldDefinition(2, Label = "NotificationsRomMSettingsScanChangedPlatformsOnly", Type = FieldType.Checkbox, HelpText = "NotificationsRomMSettingsScanChangedPlatformsOnlyHelpText")]
        public bool ScanChangedPlatformsOnly { get; set; }

        public override NzbDroneValidationResult Validate()
        {
            return new NzbDroneValidationResult(Validator.Validate(this));
        }
    }
}
