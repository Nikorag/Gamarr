using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.GameMetadata;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GameMetadataTests
{
    [TestFixture]
    public class GameSearchQueryFixture : CoreTest<PlatformRegistry>
    {
        [SetUp]
        public void Setup()
        {
            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());
        }

        [TestCase("mario kart n64", "n64", "mario kart")]
        [TestCase("Mario Kart Nintendo 64", "n64", "Mario Kart")]
        [TestCase("psx final fantasy vii", "psx", "final fantasy vii")]
        [TestCase("Sonic the Hedgehog Sega Genesis", "genesis", "Sonic the Hedgehog")]
        [TestCase("Super Mario 64 DS", "nds", "Super Mario 64")]
        public void should_detect_platform_hint(string term, string platformId, string remainder)
        {
            var query = GameSearchQuery.Parse(term, Subject);

            query.PlatformId.Should().Be(platformId);
            query.TermWithoutPlatform.Should().Be(remainder);
            query.IsIdLookup.Should().BeFalse();
        }

        [TestCase("Super Mario 64")]
        [TestCase("Metroid Prime")]
        [TestCase("n64")]
        public void should_not_detect_platform_hint(string term)
        {
            var query = GameSearchQuery.Parse(term, Subject);

            query.PlatformId.Should().BeNull();
            query.RawTerm.Should().Be(term);
        }

        [TestCase("igdb:1074", "igdb", "1074")]
        [TestCase(" IGDB : 1074 ", "igdb", "1074")]
        [TestCase("screenscraper:3", "screenscraper", "3")]
        public void should_parse_id_lookup(string term, string source, string id)
        {
            var query = GameSearchQuery.Parse(term, Subject);

            query.IsIdLookup.Should().BeTrue();
            query.Source.Should().Be(source);
            query.SourceId.Should().Be(id);
        }
    }
}
