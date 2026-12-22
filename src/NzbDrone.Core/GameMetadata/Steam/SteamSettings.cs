using FluentValidation;
using NzbDrone.Core.Annotations;
using NzbDrone.Core.ThingiProvider;
using NzbDrone.Core.Validation;

namespace NzbDrone.Core.GameMetadata.Steam
{
    public class SteamSettingsValidator : AbstractValidator<SteamSettings>
    {
        public SteamSettingsValidator()
        {
            RuleFor(c => c.StoreUrl).ValidRootUrl();
            RuleFor(c => c.CountryCode).Matches("^[A-Za-z]{2}$");
        }
    }

    public class SteamSettings : IProviderConfig
    {
        private static readonly SteamSettingsValidator Validator = new();

        public SteamSettings()
        {
            StoreUrl = "https://store.steampowered.com";
            CountryCode = "us";
        }

        // Store availability differs by region; a game missing from one country's store is not found.
        [FieldDefinition(0, Label = "GameMetadataSteamCountryCode", HelpText = "GameMetadataSteamCountryCodeHelpText", Advanced = true)]
        public string CountryCode { get; set; }

        [FieldDefinition(1, Label = "GameMetadataApiUrl", Advanced = true)]
        public string StoreUrl { get; set; }

        public NzbDroneValidationResult Validate()
        {
            return new NzbDroneValidationResult(Validator.Validate(this));
        }
    }
}
