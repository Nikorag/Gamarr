using FluentValidation;
using NzbDrone.Core.Annotations;
using NzbDrone.Core.ThingiProvider;
using NzbDrone.Core.Validation;

namespace NzbDrone.Core.GameMetadata.Rawg
{
    public class RawgSettingsValidator : AbstractValidator<RawgSettings>
    {
        public RawgSettingsValidator()
        {
            RuleFor(c => c.ApiKey).NotEmpty();
            RuleFor(c => c.ApiUrl).ValidRootUrl();
        }
    }

    public class RawgSettings : IProviderConfig
    {
        private static readonly RawgSettingsValidator Validator = new();

        public RawgSettings()
        {
            ApiUrl = "https://api.rawg.io/api";
        }

        [FieldDefinition(0, Label = "ApiKey", HelpText = "GameMetadataRawgApiKeyHelpText", HelpLink = "https://rawg.io/apidocs", Privacy = PrivacyLevel.ApiKey)]
        public string ApiKey { get; set; }

        [FieldDefinition(1, Label = "GameMetadataApiUrl", Advanced = true)]
        public string ApiUrl { get; set; }

        public NzbDroneValidationResult Validate()
        {
            return new NzbDroneValidationResult(Validator.Validate(this));
        }
    }
}
