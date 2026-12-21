using System;
using FluentValidation;
using NzbDrone.Core.Annotations;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Validation;

namespace NzbDrone.Core.CustomFormats
{
    public class EnumValueValidator<TSpecification, TEnum> : AbstractValidator<TSpecification>
        where TSpecification : CustomFormatSpecificationBase
        where TEnum : struct, Enum
    {
        public EnumValueValidator(Func<TSpecification, int> value)
        {
            RuleFor(c => value(c)).Must(v => Enum.IsDefined(typeof(TEnum), v)).WithMessage("Choose a value");
        }
    }

    // The release is for (one of) this region.
    public class RegionSpecification : CustomFormatSpecificationBase
    {
        private static readonly EnumValueValidator<RegionSpecification, Region> Validator = new(c => c.Value);

        public override int Order => 20;
        public override string ImplementationName => "Region";

        [FieldDefinition(1, Label = "CustomFormatsSpecificationRegion", Type = FieldType.Select, SelectOptions = typeof(Region))]
        public int Value { get; set; }

        protected override bool IsSatisfiedByWithoutNegate(CustomFormatInput input)
        {
            return input.GameRelease?.Regions.Contains((Region)Value) ?? false;
        }

        public override NzbDroneValidationResult Validate() => new(Validator.Validate(this));
    }

    // The dump carries this flag: hack, translation, prototype, beta, demo, unlicensed, verified [!]...
    public class RomReleaseFlagSpecification : CustomFormatSpecificationBase
    {
        private static readonly EnumValueValidator<RomReleaseFlagSpecification, RomReleaseFlags> Validator = new(c => c.Value);

        public override int Order => 21;
        public override string ImplementationName => "ROM Flag";

        [FieldDefinition(1, Label = "CustomFormatsSpecificationRomFlag", Type = FieldType.Select, SelectOptions = typeof(RomReleaseFlags))]
        public int Value { get; set; }

        protected override bool IsSatisfiedByWithoutNegate(CustomFormatInput input)
        {
            return Value != 0 && (input.GameRelease?.Flags.HasFlag((RomReleaseFlags)Value) ?? false);
        }

        public override NzbDroneValidationResult Validate() => new(Validator.Validate(this));
    }

    // The game data comes as this image or container format (CHD, RVZ, ISO, cue/bin...).
    public class GameReleaseFormatSpecification : CustomFormatSpecificationBase
    {
        private static readonly EnumValueValidator<GameReleaseFormatSpecification, GameReleaseFormat> Validator = new(c => c.Value);

        public override int Order => 22;
        public override string ImplementationName => "Image Format";

        [FieldDefinition(1, Label = "CustomFormatsSpecificationImageFormat", Type = FieldType.Select, SelectOptions = typeof(GameReleaseFormat))]
        public int Value { get; set; }

        protected override bool IsSatisfiedByWithoutNegate(CustomFormatInput input)
        {
            return input.GameRelease != null && input.GameRelease.Format == (GameReleaseFormat)Value;
        }

        public override NzbDroneValidationResult Validate() => new(Validator.Validate(this));
    }

    public class RomRevisionSpecificationValidator : AbstractValidator<RomRevisionSpecification>
    {
        public RomRevisionSpecificationValidator()
        {
            RuleFor(c => c.Min).GreaterThanOrEqualTo(0);
        }
    }

    // The dump is at least this revision ("Rev 1" is 1, "Rev B" is 2; an unrevised release is 0).
    public class RomRevisionSpecification : CustomFormatSpecificationBase
    {
        private static readonly RomRevisionSpecificationValidator Validator = new();

        public override int Order => 23;
        public override string ImplementationName => "ROM Revision";

        [FieldDefinition(1, Label = "CustomFormatsSpecificationMinimumRevision", Type = FieldType.Number)]
        public int Min { get; set; }

        protected override bool IsSatisfiedByWithoutNegate(CustomFormatInput input)
        {
            return input.GameRelease != null && RomQualityParser.RevisionNumber(input.GameRelease.Revision) >= Min;
        }

        public override NzbDroneValidationResult Validate() => new(Validator.Validate(this));
    }
}
