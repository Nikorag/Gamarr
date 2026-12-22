using System;
using System.Collections.Generic;
using Equ;
using FluentValidation;
using NzbDrone.Core.Annotations;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Validation;

namespace NzbDrone.Core.Indexers.Direct
{
    public class DirectIndexerSettingsValidator : AbstractValidator<DirectIndexerSettings>
    {
    }

    public class DirectIndexerSettings : PropertywiseEquatable<DirectIndexerSettings>, IIndexerSettings
    {
        private static readonly DirectIndexerSettingsValidator Validator = new();

        public DirectIndexerSettings()
        {
            BaseUrl = string.Empty;
            MultiLanguages = Array.Empty<int>();
            FailDownloads = Array.Empty<int>();
        }

        // Where the source is: a URL, a path or whatever your search tool takes.
        [FieldDefinition(0, Label = "IndexerSettingsDirectSource", HelpText = "IndexerSettingsDirectSourceHelpText")]
        public string BaseUrl { get; set; }

        [FieldDefinition(1, Type = FieldType.Select, SelectOptions = typeof(RealLanguageFieldConverter), Label = "IndexerSettingsMultiLanguageRelease", HelpText = "IndexerSettingsMultiLanguageReleaseHelpText", Advanced = true)]
        public IEnumerable<int> MultiLanguages { get; set; }

        [FieldDefinition(2, Type = FieldType.Select, SelectOptions = typeof(FailDownloads), Label = "IndexerSettingsFailDownloads", HelpText = "IndexerSettingsFailDownloadsHelpText", Advanced = true)]
        public IEnumerable<int> FailDownloads { get; set; }

        public NzbDroneValidationResult Validate()
        {
            return new NzbDroneValidationResult(Validator.Validate(this));
        }
    }
}
