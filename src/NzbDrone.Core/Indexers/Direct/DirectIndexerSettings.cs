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
            RuleFor(c => c.FlareSolverrUrl).IsValidUrl().When(c => !c.FlareSolverrUrl.IsNullOrWhiteSpace());
        }
    }

    public class DirectIndexerSettings : PropertywiseEquatable<DirectIndexerSettings>, IIndexerSettings
    {
        private static readonly DirectIndexerSettingsValidator Validator = new();

        public DirectIndexerSettings()
        {
            BaseUrl = string.Empty;
            MultiLanguages = Array.Empty<int>();
            FailDownloads = Array.Empty<int>();
            FlareSolverrUrl = string.Empty;
        }

        // Hosts are hardcoded per platform; kept only to satisfy IIndexerSettings without exposing a UI field.
        public string BaseUrl { get; set; }

        [FieldDefinition(0, Type = FieldType.Select, SelectOptions = typeof(RealLanguageFieldConverter), Label = "IndexerSettingsMultiLanguageRelease", HelpText = "IndexerSettingsMultiLanguageReleaseHelpText", Advanced = true)]
        public IEnumerable<int> MultiLanguages { get; set; }

        [FieldDefinition(1, Type = FieldType.Select, SelectOptions = typeof(FailDownloads), Label = "IndexerSettingsFailDownloads", HelpText = "IndexerSettingsFailDownloadsHelpText", Advanced = true)]
        public IEnumerable<int> FailDownloads { get; set; }

        [FieldDefinition(2, Type = FieldType.Url, Label = "IndexerDirectFlareSolverrUrl", HelpText = "IndexerDirectFlareSolverrUrlHelpText", HelpLink = "https://github.com/Nikorag/Gamarr/blob/main/docs/flaresolverr.md")]
        public string FlareSolverrUrl { get; set; }

        public NzbDroneValidationResult Validate() => new(Validator.Validate(this));
    }
}
