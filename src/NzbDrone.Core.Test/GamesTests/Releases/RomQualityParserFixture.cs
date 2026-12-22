using System.Collections.Generic;
using System.Linq;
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
        [TestCase("The.Witcher.3.Wild.Hunt.GOG", "win", 114)]
        [TestCase("The Witcher 3 Wild Hunt [PC] [ISO]", "win", 113)]
        [TestCase("Some.Game.Portable-GROUP", "win", 111)]
        [TestCase("Some Game Installer", "win", 112)]
        [TestCase("Some Game", "win", 103)]
        [TestCase("Some Game [ISO]", "ps2", 103)]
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

        [TestCase("setup_the_witcher_3_4.04_(12345).exe|setup_the_witcher_3_4.04_(12345)-1.bin", 114)]
        [TestCase("Setup.exe|data1.cab", 112)]
        [TestCase("game.iso|autorun.inf", 113)]
        [TestCase("bin/game.exe|data/pak0.pak", 111)]
        public void should_tell_pc_quality_from_files(string files, int qualityId)
        {
            var parts = files.Split('|').Select(f => new GameFilePart
            {
                RelativePath = f,
                Role = f.EndsWith(".iso") ? GameFilePartRole.DiscImage : GameFilePartRole.Rom
            });

            RomQualityParser.Parse(_parser.Parse("Some Game"), "win", parts).Quality.Id.Should().Be(qualityId);
        }

        [Test]
        public void should_prefer_the_release_name_to_files_on_pc()
        {
            var parts = new[] { new GameFilePart { RelativePath = "setup.exe" } };

            RomQualityParser.Parse(_parser.Parse("Some.Game.GOG"), "win", parts).Quality.Should().Be(Quality.Gog);
        }

        [Test]
        public void should_not_use_files_for_rom_platforms()
        {
            var parts = new[] { new GameFilePart { RelativePath = "setup.exe" } };

            RomQualityParser.Parse(_parser.Parse("Some Game"), "snes", parts).Quality.Should().Be(Quality.Unverified);
        }
    }
}
