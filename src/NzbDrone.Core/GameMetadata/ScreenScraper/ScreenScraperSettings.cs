using FluentValidation;
using NzbDrone.Core.Annotations;
using NzbDrone.Core.ThingiProvider;
using NzbDrone.Core.Validation;

namespace NzbDrone.Core.GameMetadata.ScreenScraper
{
    public class ScreenScraperSettingsValidator : AbstractValidator<ScreenScraperSettings>
    {
        public ScreenScraperSettingsValidator()
        {
            RuleFor(c => c.DevId).NotEmpty();
            RuleFor(c => c.DevPassword).NotEmpty();
            RuleFor(c => c.SoftName).NotEmpty();
            RuleFor(c => c.Password).NotEmpty().When(c => !string.IsNullOrWhiteSpace(c.Username));
        }
    }

    // ScreenScraper requires developer credentials (requested from ScreenScraper per application) on every call;
    // a member account is optional and raises the request quota.
    public class ScreenScraperSettings : IProviderConfig
    {
        private static readonly ScreenScraperSettingsValidator Validator = new();

        public ScreenScraperSettings()
        {
            ApiUrl = "https://api.screenscraper.fr/api2";
            SoftName = "Gamarr";
            Language = "en";
        }

        [FieldDefinition(0, Label = "GameMetadataScreenScraperDevId", HelpText = "GameMetadataScreenScraperDevIdHelpText", HelpLink = "https://www.screenscraper.fr/forumsujets.php?frub=12", Privacy = PrivacyLevel.UserName)]
        public string DevId { get; set; }

        [FieldDefinition(1, Label = "GameMetadataScreenScraperDevPassword", Type = FieldType.Password, Privacy = PrivacyLevel.Password)]
        public string DevPassword { get; set; }

        [FieldDefinition(2, Label = "GameMetadataScreenScraperSoftName", Advanced = true)]
        public string SoftName { get; set; }

        [FieldDefinition(3, Label = "Username", HelpText = "GameMetadataScreenScraperUserHelpText", Privacy = PrivacyLevel.UserName)]
        public string Username { get; set; }

        [FieldDefinition(4, Label = "Password", Type = FieldType.Password, Privacy = PrivacyLevel.Password)]
        public string Password { get; set; }

        [FieldDefinition(5, Label = "GameMetadataLanguage", HelpText = "GameMetadataLanguageHelpText")]
        public string Language { get; set; }

        [FieldDefinition(6, Label = "GameMetadataApiUrl", Advanced = true)]
        public string ApiUrl { get; set; }

        public NzbDroneValidationResult Validate()
        {
            return new NzbDroneValidationResult(Validator.Validate(this));
        }
    }
}
