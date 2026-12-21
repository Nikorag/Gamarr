using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games;

namespace NzbDrone.Core.Test.GamesTests
{
    [TestFixture]
    public class GameTitleNormalizerFixture
    {
        [TestCase("Super Mario 64", "supermario64")]
        [TestCase("Pokémon: Red & Blue", "pokemonredandblue")]
        [TestCase("The Legend of Zelda: Ocarina of Time", "thelegendofzeldaocarinaoftime")]
        [TestCase("  ", "")]
        [TestCase(null, "")]
        public void should_clean_title(string title, string expected)
        {
            GameTitleNormalizer.Clean(title).Should().Be(expected);
        }

        [Test]
        public void should_keep_numbers_distinct()
        {
            GameTitleNormalizer.Clean("Super Mario 64").Should().NotBe(GameTitleNormalizer.Clean("Super Mario 64 DS"));
            GameTitleNormalizer.Clean("Final Fantasy VII").Should().NotBe(GameTitleNormalizer.Clean("Final Fantasy VIII"));
        }

        [TestCase("The Legend of Zelda", "legend of zelda")]
        [TestCase("A Boy and His Blob", "boy and his blob")]
        [TestCase("Theme Park", "theme park")]
        public void should_build_sort_title(string title, string expected)
        {
            GameTitleNormalizer.SortTitle(title).Should().Be(expected);
        }
    }
}
