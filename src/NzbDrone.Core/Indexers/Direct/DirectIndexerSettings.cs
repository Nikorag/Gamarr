using System;
using System.Collections.Generic;
using Equ;
using FluentValidation;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Annotations;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Validation;

namespace NzbDrone.Core.Indexers.Direct
{
    public class DirectIndexerSettingsValidator : AbstractValidator<DirectIndexerSettings>
    {
        public DirectIndexerSettingsValidator()
        {
            RuleFor(c => c.BaseUrl).NotEmpty().When(c => c.BaseUrl != null);
            RuleFor(c => c.BaseUrl).Must(value => string.IsNullOrWhiteSpace(value) || Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                .WithMessage("Source must be an absolute HTTP or HTTPS URL.");
        }
    }

    public class DirectIndexerSettings : PropertywiseEquatable<DirectIndexerSettings>, IIndexerSettings
    {
        private static readonly DirectIndexerSettingsValidator Validator = new();
        public DirectIndexerSettings()
        {
            BaseUrl = "https://uptobox.dlarchive.my.id";
            MultiLanguages = Array.Empty<int>();
            FailDownloads = Array.Empty<int>();
            ProviderHosts = "uptobox.dlarchive.my.id,www.romsgames.net,archive.org,nopaystation.com,dlpsgame.com";
        }

        [FieldDefinition(0, Label = "IndexerSettingsDirectSource", HelpText = "IndexerSettingsDirectSourceHelpText")]
        public string BaseUrl { get; set; }

        [FieldDefinition(1, Type = FieldType.Text, Label = "IndexerSettingsDirectProviderHosts", HelpText = "IndexerSettingsDirectProviderHostsHelpText", Advanced = true)]
        public string ProviderHosts { get; set; }

        [FieldDefinition(2, Type = FieldType.Select, SelectOptions = typeof(RealLanguageFieldConverter), Label = "IndexerSettingsMultiLanguageRelease", HelpText = "IndexerSettingsMultiLanguageReleaseHelpText", Advanced = true)]
        public IEnumerable<int> MultiLanguages { get; set; }

        [FieldDefinition(3, Type = FieldType.Select, SelectOptions = typeof(FailDownloads), Label = "IndexerSettingsFailDownloads", HelpText = "IndexerSettingsFailDownloadsHelpText", Advanced = true)]
        public IEnumerable<int> FailDownloads { get; set; }

        public NzbDroneValidationResult Validate() => new(Validator.Validate(this));
    }
}
