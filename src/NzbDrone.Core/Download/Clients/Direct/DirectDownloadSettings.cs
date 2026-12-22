using FluentValidation;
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
        }
    }

    public class DirectDownloadSettings : DownloadClientSettingsBase<DirectDownloadSettings>, IHasGameCategory
    {
        private static readonly DirectDownloadSettingsValidator Validator = new();

        // Where finished downloads are left for Gamarr to import, one folder or file per download.
        [FieldDefinition(0, Label = "DownloadClientDirectDownloadFolder", Type = FieldType.Path, HelpText = "DownloadClientDirectDownloadFolderHelpText")]
        public string DownloadFolder { get; set; }

        // Everything this client downloads is Gamarr's.
        public string GameCategory => DirectDownload.Category;

        public override NzbDroneValidationResult Validate()
        {
            return new NzbDroneValidationResult(Validator.Validate(this));
        }
    }
}
