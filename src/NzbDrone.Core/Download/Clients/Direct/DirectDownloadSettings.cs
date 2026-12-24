using FluentValidation;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Annotations;
using NzbDrone.Core.Validation;
using NzbDrone.Core.Validation.Paths;

namespace NzbDrone.Core.Download.Clients.Direct
{
    public class DirectDownloadSettingsValidator : AbstractValidator<DirectDownloadSettings>
    {
        public DirectDownloadSettingsValidator()
        {
            RuleFor(c => c.DownloadFolder).IsValidPath();
            RuleFor(c => c.MaxParallelDownloads).InclusiveBetween(1, 8);
            RuleFor(c => c.FlareSolverrUrl).IsValidUrl().When(c => !c.FlareSolverrUrl.IsNullOrWhiteSpace());
            RuleFor(c => c.FlareSolverrTimeout).InclusiveBetween(10, 300);
        }
    }

    public class DirectDownloadSettings : DownloadClientSettingsBase<DirectDownloadSettings>, IHasGameCategory
    {
        private static readonly DirectDownloadSettingsValidator Validator = new();

        [FieldDefinition(0, Label = "DownloadClientDirectDownloadFolder", Type = FieldType.Path, HelpText = "DownloadClientDirectDownloadFolderHelpText")]
        public string DownloadFolder { get; set; }

        [FieldDefinition(1, Type = FieldType.Number, Label = "DownloadClientDirectMaxParallelDownloads", HelpText = "DownloadClientDirectMaxParallelDownloadsHelpText", Advanced = true)]
        public int MaxParallelDownloads { get; set; } = 2;

        [FieldDefinition(2, Type = FieldType.Password, Label = "DownloadClientDirectRomsFunCookie", HelpText = "DownloadClientDirectRomsFunCookieHelpText", Privacy = PrivacyLevel.Password, Advanced = true)]
        public string RomsFunCookie { get; set; } = string.Empty;

        [FieldDefinition(3, Type = FieldType.Textbox, Label = "DownloadClientDirectRomsFunUserAgent", HelpText = "DownloadClientDirectRomsFunUserAgentHelpText", Advanced = true)]
        public string RomsFunUserAgent { get; set; } = "Mozilla/5.0 (iPhone; CPU iPhone OS 27_2_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/27.2.1 Mobile/15E148 Safari/604.1";

        [FieldDefinition(4, Type = FieldType.Url, Label = "DownloadClientDirectFlareSolverrUrl", HelpText = "DownloadClientDirectFlareSolverrUrlHelpText", HelpLink = "https://github.com/Nikorag/Gamarr/blob/main/docs/flaresolverr.md")]
        public string FlareSolverrUrl { get; set; } = string.Empty;

        [FieldDefinition(5, Type = FieldType.Number, Label = "DownloadClientDirectFlareSolverrTimeout", HelpText = "DownloadClientDirectFlareSolverrTimeoutHelpText", Unit = "seconds", Advanced = true)]
        public int FlareSolverrTimeout { get; set; } = 60;

        public string GameCategory => DirectDownload.Category;
        public override NzbDroneValidationResult Validate() => new(Validator.Validate(this));
    }
}
