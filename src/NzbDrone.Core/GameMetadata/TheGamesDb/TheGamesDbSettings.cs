using FluentValidation;
using NzbDrone.Core.Annotations;
using NzbDrone.Core.ThingiProvider;
using NzbDrone.Core.Validation;

namespace NzbDrone.Core.GameMetadata.TheGamesDb
{
    public class TheGamesDbSettingsValidator : AbstractValidator<TheGamesDbSettings>
    {
        public TheGamesDbSettingsValidator()
        {
            RuleFor(c => c.ApiKey).NotEmpty();
            RuleFor(c => c.ApiUrl).ValidRootUrl();
        }
    }

    public class TheGamesDbSettings : IProviderConfig
    {
        private static readonly TheGamesDbSettingsValidator Validator = new();

        public TheGamesDbSettings()
        {
            ApiUrl = "https://api.thegamesdb.net";
        }

        [FieldDefinition(0, Label = "ApiKey", HelpText = "GameMetadataTheGamesDbApiKeyHelpText", HelpLink = "https://api.thegamesdb.net/key.php", Privacy = PrivacyLevel.ApiKey)]
        public string ApiKey { get; set; }

        [FieldDefinition(1, Label = "GameMetadataApiUrl", Advanced = true)]
        public string ApiUrl { get; set; }

        public NzbDroneValidationResult Validate()
        {
            return new NzbDroneValidationResult(Validator.Validate(this));
        }
    }
}
