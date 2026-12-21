using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games.Verification;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GamesTests.Verification
{
    [TestFixture]
    public class DatPlatformMatcherFixture : CoreTest<PlatformRegistry>
    {
        private IReadOnlyList<PlatformDefinition> _platforms;

        [SetUp]
        public void Setup()
        {
            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());

            _platforms = Subject.All();
        }

        [TestCase("Nintendo - Super Nintendo Entertainment System", "snes")]
        [TestCase("Nintendo - Super Nintendo Entertainment System (20240101-000000)", "snes")]
        [TestCase("Nintendo - Super Nintendo Entertainment System (Parent-Clone) (20240101-000000)", "snes")]
        [TestCase("Nintendo - Nintendo Entertainment System (Headered)", "nes")]
        [TestCase("Nintendo - Game Boy", "gb")]
        [TestCase("Nintendo - Game Boy Color", "gbc")]
        [TestCase("Nintendo - Game Boy Advance", "gba")]
        [TestCase("Nintendo - Nintendo 64 (BigEndian)", "n64")]
        [TestCase("Sony - PlayStation - Datfile (123)", "psx")]
        [TestCase("Sony - PlayStation 2 - Datfile (4567) (2024-01-01 00-00-00)", "ps2")]
        [TestCase("Sony - PlayStation Portable", "psp")]
        [TestCase("Sega - Saturn - Datfile (10)", "saturn")]
        [TestCase("Sega - Dreamcast", "dreamcast")]
        [TestCase("Nintendo Game Boy - Games - [GB]", "gb")]
        [TestCase("Nintendo Super Nintendo Entertainment System - Games - [SFC]", "snes")]
        [TestCase("Nintendo Game Boy Advance - Applications - [GBA]", "gba")]
        [TestCase("Atari 2600 - Games - [BIN]", "atari2600")]
        public void should_match_dat_name_to_platform(string datName, string platformId)
        {
            DatPlatformMatcher.Match(datName, _platforms).Should().Be(platformId);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("(20240101)")]
        [TestCase("Testmaker - Imaginary Console")]
        [TestCase("Games")]
        public void should_not_match_unknown_names(string datName)
        {
            DatPlatformMatcher.Match(datName, _platforms).Should().BeNull();
        }

        [Test]
        public void should_not_guess_when_a_name_belongs_to_two_platforms()
        {
            var platforms = new List<PlatformDefinition>
            {
                new() { Id = "one", Name = "Console One", Manufacturer = "Maker", AlternativeNames = new List<string> { "Shared" } },
                new() { Id = "two", Name = "Console Two", Manufacturer = "Maker", AlternativeNames = new List<string> { "Shared" } }
            };

            DatPlatformMatcher.Match("Maker - Shared", platforms).Should().BeNull();
            DatPlatformMatcher.Match("Maker - Console Two", platforms).Should().Be("two");
        }

        [Test]
        public void should_match_alternative_names_and_platforms_without_manufacturer()
        {
            var platforms = new List<PlatformDefinition>
            {
                new() { Id = "one", Name = "Console One", AlternativeNames = null },
                new() { Id = "two", Name = "Console Two", Manufacturer = "Maker", AlternativeNames = new List<string> { "C-2" } }
            };

            DatPlatformMatcher.Match("Console One - Datfile (1)", platforms).Should().Be("one");
            DatPlatformMatcher.Match("Maker - C2", platforms).Should().Be("two");
        }
    }
}
