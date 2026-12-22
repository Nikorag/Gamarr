using System;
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
            RuleFor(c => c.AllowedHosts).NotEmpty();
            RuleFor(c => c.MaxParallelDownloads).InclusiveBetween(1, 8);
        }
    }

    public class DirectDownloadSettings : DownloadClientSettingsBase<DirectDownloadSettings>, IHasGameCategory
    {
        private static readonly DirectDownloadSettingsValidator Validator = new();

        [FieldDefinition(0, Label = "DownloadClientDirectDownloadFolder", Type = FieldType.Path, HelpText = "DownloadClientDirectDownloadFolderHelpText")]
        public string DownloadFolder { get; set; }

        [FieldDefinition(1, Type = FieldType.Text, Label = "DownloadClientDirectAllowedHosts", HelpText = "DownloadClientDirectAllowedHostsHelpText")]
        public string AllowedHosts { get; set; } = "uptobox.dlarchive.my.id,www.romsgames.net,archive.org,nopaystation.com,dlpsgame.com";

        [FieldDefinition(2, Type = FieldType.Number, Label = "DownloadClientDirectMaxParallelDownloads", HelpText = "DownloadClientDirectMaxParallelDownloadsHelpText", Advanced = true)]
        public int MaxParallelDownloads { get; set; } = 2;

        public string GameCategory => DirectDownload.Category;
        public override NzbDroneValidationResult Validate() => new(Validator.Validate(this));
    }
}
