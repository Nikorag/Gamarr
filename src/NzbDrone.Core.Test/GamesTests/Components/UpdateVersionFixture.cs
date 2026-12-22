using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games.Components;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GamesTests.Components
{
    [TestFixture]
    public class UpdateVersionFixture : CoreTest
    {
        [TestCase("1.10", "1.9", 1)]
        [TestCase("v1.2.3", "1.2.3", 0)]
        [TestCase("1.2", "1.2.1", -1)]
        [TestCase("v196608", "v65536", 1)]
        [TestCase("1.0.0", "1", 0)]
        [TestCase("99999999999999999999.1", "99999999999999999999.0", 1)]
        public void should_compare_versions_as_numbers(string left, string right, int expected)
        {
            UpdateVersion.Compare(left, right).Should().Be(expected);
        }

        [TestCase("Mario Kart 8 Deluxe [0100152000022800][v196608]", "196608")]
        [TestCase("Some Game Update 1.2.3", "1.2.3")]
        [TestCase("Some_Game_v1_04", "1.04")]
        [TestCase("Some Game", null)]
        public void should_find_the_version_in_a_name(string name, string expected)
        {
            UpdateVersion.Find(name).Should().Be(expected);
        }
    }
}
