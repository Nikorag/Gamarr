using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GamesTests.Releases
{
    [TestFixture]
    public class RomQualityParserFixture : CoreTest
    {
        private GameReleaseParser _parser;

        [SetUp]
        public void Setup()
        {
            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());
            _parser = new GameReleaseParser(Mocker.Resolve<PlatformRegistry>());
        }

        [TestCase("Super Mario 64 (USA)", "n64", 107)]
        [TestCase("Final Fantasy VII (USA) (Disc 1)", "psx", 108)]
        [TestCase("Ridge Racer (Europe) [Redump]", null, 108)]
        [TestCase("Sonic the Hedgehog (W) (REV01) [!]", "genesis", 105)]
        [TestCase("Sonic the Hedgehog (W)", "genesis", 103)]
        [TestCase("Super Mario World (U) [b1]", "snes", 101)]
        [TestCase("Defender of the Crown (1986)(Mindscape)", "amiga", 106)]
        [TestCase("God.of.War.II.USA.PS2.DVD9-GROUP", "ps2", 104)]
        [TestCase("Some Game (USA) (Rip)", "psx", 102)]
        [TestCase("super mario 64", "n64", 103)]
        public void should_parse_rom_quality(string title, string platformId, int qualityId)
        {
            RomQualityParser.Parse(_parser.Parse(title), platformId).Quality.Id.Should().Be(qualityId);
        }

        [Test]
        public void should_make_a_later_revision_an_upgrade()
        {
            var original = RomQualityParser.Parse(_parser.Parse("Super Mario 64 (USA)"), "n64");
            var revised = RomQualityParser.Parse(_parser.Parse("Super Mario 64 (USA) (Rev 1)"), "n64");

            revised.Quality.Should().Be(original.Quality);
            revised.Revision.Should().BeGreaterThan(original.Revision);
        }

        [Test]
        public void should_list_rom_qualities_with_default_definitions()
        {
            foreach (var quality in Quality.RomQualities)
            {
                Quality.FindById(quality.Id).Should().Be(quality);
                Quality.DefaultQualityDefinitions.Should().Contain(d => d.Quality == quality);
            }
        }

        [Test]
        public void should_score_game_custom_format_conditions()
        {
            var release = _parser.Parse("Mother 3 (Japan) (Rev 1) [T+Eng].chd");
            var input = new CustomFormatInput { GameRelease = release };

            new RegionSpecification { Value = (int)Region.Japan }.IsSatisfiedBy(input).Should().BeTrue();
            new RegionSpecification { Value = (int)Region.Usa }.IsSatisfiedBy(input).Should().BeFalse();
            new RomReleaseFlagSpecification { Value = (int)RomReleaseFlags.Translation }.IsSatisfiedBy(input).Should().BeTrue();
            new RomReleaseFlagSpecification { Value = (int)RomReleaseFlags.Hack }.IsSatisfiedBy(input).Should().BeFalse();
            new GameReleaseFormatSpecification { Value = (int)GameReleaseFormat.Chd }.IsSatisfiedBy(input).Should().BeTrue();
            new RomRevisionSpecification { Min = 1 }.IsSatisfiedBy(input).Should().BeTrue();
            new RomRevisionSpecification { Min = 2 }.IsSatisfiedBy(input).Should().BeFalse();
            new RegionSpecification { Value = (int)Region.Japan, Negate = true }.IsSatisfiedBy(input).Should().BeFalse();
        }
    }
}
