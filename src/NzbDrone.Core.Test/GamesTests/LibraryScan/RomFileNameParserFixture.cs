using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.LibraryScan;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GamesTests.LibraryScan
{
    [TestFixture]
    public class RomFileNameParserFixture : CoreTest
    {
        [TestCase("Legend of Zelda, The - A Link to the Past (USA)", "The Legend of Zelda - A Link to the Past")]
        [TestCase("Super Mario 64 (USA)", "Super Mario 64")]
        [TestCase("Super Mario 64 DS (Europe) (En,Fr,De,Es,It)", "Super Mario 64 DS")]
        [TestCase("Final Fantasy VII (USA) (Disc 1)", "Final Fantasy VII")]
        [TestCase("Metal Gear Solid - Disc 2", "Metal Gear Solid")]
        [TestCase("Chrono_Trigger_(USA)", "Chrono Trigger")]
        [TestCase("Pokemon - Red Version (USA, Europe) (SGB Enhanced)", "Pokemon - Red Version")]
        public void should_parse_title(string fileName, string title)
        {
            RomFileNameParser.Parse(fileName).Title.Should().Be(title);
        }

        [Test]
        public void should_parse_no_intro_regions_and_revision()
        {
            var result = RomFileNameParser.Parse("Legend of Zelda, The - A Link to the Past (USA, Europe) (Rev 1)");

            result.Regions.Should().Equal(Region.Usa, Region.Europe);
            result.Revision.Should().Be("1");
            result.Flags.Should().Be(RomReleaseFlags.None);
        }

        [Test]
        public void should_parse_goodtools_tags()
        {
            var result = RomFileNameParser.Parse("Sonic the Hedgehog (W) (REV01) [!]");

            result.Title.Should().Be("Sonic the Hedgehog");
            result.Regions.Should().Equal(Region.World);
            result.Revision.Should().Be("1");
            result.Flags.Should().Be(RomReleaseFlags.Verified);
        }

        [TestCase("Super Mario World (USA) [T+Fre]", RomReleaseFlags.Translation)]
        [TestCase("Super Mario World (U) [h1C]", RomReleaseFlags.Hack)]
        [TestCase("Super Mario World (U) [b1]", RomReleaseFlags.BadDump)]
        [TestCase("Star Fox 2 (USA) (Beta 2)", RomReleaseFlags.Beta)]
        [TestCase("Star Fox 2 (Japan) (Proto)", RomReleaseFlags.Prototype)]
        [TestCase("Tetris (USA) (Unl)", RomReleaseFlags.Unlicensed)]
        public void should_parse_flags(string fileName, RomReleaseFlags flag)
        {
            RomFileNameParser.Parse(fileName).Flags.Should().HaveFlag(flag);
        }

        [Test]
        public void should_not_treat_language_tag_as_region()
        {
            RomFileNameParser.Parse("Super Mario 64 DS (Europe) (En,Fr,De,Es,It)").Regions.Should().Equal(Region.Europe);
        }

        [Test]
        public void should_give_discs_and_tracks_of_a_set_the_same_set_name()
        {
            var disc1 = RomFileNameParser.Parse("Final Fantasy VII (USA) (Disc 1)");
            var disc2 = RomFileNameParser.Parse("Final Fantasy VII (USA) (Disc 2)");
            var playlist = RomFileNameParser.Parse("Final Fantasy VII (USA)");
            var track = RomFileNameParser.Parse("Final Fantasy VII (USA) (Disc 1) (Track 02)");
            var europe = RomFileNameParser.Parse("Final Fantasy VII (Europe) (Disc 1)");

            disc1.DiscNumber.Should().Be(1);
            disc2.DiscNumber.Should().Be(2);
            new[] { disc2.SetName, playlist.SetName, track.SetName }.Should().AllBe(disc1.SetName);
            europe.SetName.Should().NotBe(disc1.SetName);
        }
    }
}
