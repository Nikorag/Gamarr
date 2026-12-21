using FluentValidation;
using NzbDrone.Core.Annotations;
using NzbDrone.Core.ThingiProvider;
using NzbDrone.Core.Validation;

namespace NzbDrone.Core.GameMetadata.Igdb
{
    public class IgdbSettingsValidator : AbstractValidator<IgdbSettings>
    {
        public IgdbSettingsValidator()
        {
            RuleFor(c => c.ClientId).NotEmpty();
            RuleFor(c => c.ClientSecret).NotEmpty();
        }
    }

    public class IgdbSettings : IProviderConfig
    {
        private static readonly IgdbSettingsValidator Validator = new();

        public IgdbSettings()
        {
            ApiUrl = "https://api.igdb.com/v4";
            TokenUrl = "https://id.twitch.tv/oauth2/token";
        }

        [FieldDefinition(0, Label = "GameMetadataIgdbClientId", HelpText = "GameMetadataIgdbClientIdHelpText", HelpLink = "https://api-docs.igdb.com/#account-creation", Privacy = PrivacyLevel.UserName)]
        public string ClientId { get; set; }

        [FieldDefinition(1, Label = "GameMetadataIgdbClientSecret", Type = FieldType.Password, Privacy = PrivacyLevel.Password)]
        public string ClientSecret { get; set; }

        [FieldDefinition(2, Label = "GameMetadataApiUrl", Advanced = true)]
        public string ApiUrl { get; set; }

        [FieldDefinition(3, Label = "GameMetadataIgdbTokenUrl", Advanced = true)]
        public string TokenUrl { get; set; }

        public NzbDroneValidationResult Validate()
        {
            return new NzbDroneValidationResult(Validator.Validate(this));
        }
    }
}
