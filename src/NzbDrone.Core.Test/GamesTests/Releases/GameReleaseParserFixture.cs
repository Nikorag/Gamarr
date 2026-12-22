using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GamesTests.Releases
{
    [TestFixture]
    public class GameReleaseParserFixture : CoreTest<GameReleaseParser>
    {
        [SetUp]
        public void Setup()
        {
            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());
            Mocker.SetConstant<IPlatformRegistry>(Mocker.Resolve<PlatformRegistry>());
        }

        [TestCase("Super Mario 64 (USA)", "Super Mario 64", null)]
        [TestCase("Super Mario 64 (USA).zip", "Super Mario 64", null)]
        [TestCase("[N64] Super Mario 64 (USA)", "Super Mario 64", "n64")]
        [TestCase("Super Mario 64 (USA) [Nintendo 64]", "Super Mario 64", "n64")]
        [TestCase("Legend of Zelda, The - A Link to the Past (USA) (SNES)", "The Legend of Zelda - A Link to the Past", "snes")]
        [TestCase("Final Fantasy VII (USA) (Disc 1) [PSX]", "Final Fantasy VII", "psx")]
        [TestCase("Panzer Dragoon Saga (USA) (Sega Saturn)", "Panzer Dragoon Saga", "saturn")]
        [TestCase("God.of.War.II.USA.PS2.DVD9-GROUP", "God of War II", "ps2")]
        [TestCase("Final_Fantasy_VII_USA_PSX-GROUP", "Final Fantasy VII", "psx")]
        [TestCase("Metroid Prime Trilogy NTSC WII-ABSTRAKT", "Metroid Prime Trilogy", "wii")]
        [TestCase("Spider-Man.2.USA.PS2-GROUP", "Spider-Man 2", "ps2")]
        [TestCase("Half-Life", "Half-Life", null)]
        [TestCase("The.Legend.of.Zelda.Tears.of.the.Kingdom.NSW-GROUP", "The Legend of Zelda Tears of the Kingdom", "switch")]
        [TestCase("Cyberpunk.2077.PS5-GROUP", "Cyberpunk 2077", "ps5")]
        [TestCase("Halo.Infinite.XBOXONE-GROUP", "Halo Infinite", "xboxone")]
        [TestCase("Halo 3 (USA) [X360]", "Halo 3", "xbox360")]
        [TestCase("The Witcher 3 Wild Hunt [PC]", "The Witcher 3 Wild Hunt", "win")]
        [TestCase("Bloodborne.PS4-GROUP", "Bloodborne", "ps4")]
        [TestCase("Donkey.Kong.Bananza.NS2-GROUP", "Donkey Kong Bananza", "switch2")]
        public void should_parse_title_and_platform(string releaseTitle, string title, string platformId)
        {
            var result = Subject.Parse(releaseTitle);

            result.Title.Should().Be(title);
            result.PlatformId.Should().Be(platformId);
            result.ContentType.Should().Be(GameReleaseContentType.Game);
        }

        [Test]
        public void should_keep_ds_as_a_possible_title_word()
        {
            var result = Subject.Parse("Super Mario 64 DS (USA)");

            result.Title.Should().Be("Super Mario 64");
            result.PlatformId.Should().Be("nds");
            result.TitleWithPlatformWord.Should().Be("Super Mario 64 DS");
        }

        [Test]
        public void should_not_take_ds_from_a_scene_title_when_the_platform_is_named()
        {
            var result = Subject.Parse("Super.Mario.64.DS.USA.NDS-GROUP");

            result.Title.Should().Be("Super Mario 64 DS");
            result.PlatformId.Should().Be("nds");
            result.TitleWithPlatformWord.Should().BeNull();
            result.ReleaseGroup.Should().Be("GROUP");
        }

        [Test]
        public void should_read_scene_release_details()
        {
            var result = Subject.Parse("God.of.War.II.PAL.MULTi5.PS2.DVD9.PROPER-GROUP");

            result.Regions.Should().Equal(Region.Europe);
            result.Format.Should().Be(GameReleaseFormat.Iso);
            result.Convention.Should().Be(DumpConvention.Scene);
            result.ReleaseGroup.Should().Be("GROUP");
        }

        [Test]
        public void should_read_dat_style_details()
        {
            var result = Subject.Parse("Legend of Zelda, The - A Link to the Past (USA, Europe) (En,Fr,De) (Rev 1).sfc");

            result.Regions.Should().Equal(Region.Usa, Region.Europe);
            result.Languages.Should().Equal(Language.English, Language.French, Language.German);
            result.Revision.Should().Be("1");
            result.Format.Should().Be(GameReleaseFormat.Rom);
            result.UsesDatNaming.Should().BeTrue();
            result.Convention.Should().Be(DumpConvention.Unknown);
        }

        [TestCase("Sonic the Hedgehog (W) (REV01) [!]", DumpConvention.GoodTools)]
        [TestCase("Super Mario World (U) [h1C]", DumpConvention.GoodTools)]
        [TestCase("Defender of the Crown (1986)(Mindscape)[cr]", DumpConvention.Tosec)]
        [TestCase("Ridge Racer (Europe) [Redump]", DumpConvention.Redump)]
        [TestCase("Tetris (World) (Rev 1) [No-Intro]", DumpConvention.NoIntro)]
        public void should_detect_naming_convention(string releaseTitle, DumpConvention convention)
        {
            Subject.Parse(releaseTitle).Convention.Should().Be(convention);
        }

        [TestCase("Crash Bandicoot (USA).chd", GameReleaseFormat.Chd)]
        [TestCase("Crash Bandicoot (USA).chd.7z", GameReleaseFormat.Chd)]
        [TestCase("Metroid Prime (USA).rvz", GameReleaseFormat.Rvz)]
        [TestCase("Crash Bandicoot (USA).cue", GameReleaseFormat.BinCue)]
        public void should_read_format_from_extension(string releaseTitle, GameReleaseFormat format)
        {
            var result = Subject.Parse(releaseTitle);

            result.Format.Should().Be(format);
            result.Title.Should().Be(releaseTitle.StartsWith("Crash") ? "Crash Bandicoot" : "Metroid Prime");
        }

        [TestCase("Super Mario 64 OST FLAC", GameReleaseContentType.Soundtrack)]
        [TestCase("The Legend of Zelda Ocarina of Time Original Soundtrack", GameReleaseContentType.Soundtrack)]
        [TestCase("Super Mario 64 - Instruction Booklet (USA) [Scans]", GameReleaseContentType.Manual)]
        [TestCase("Final Fantasy VII Official Strategy Guide", GameReleaseContentType.Guide)]
        [TestCase("Nintendo 64 (No-Intro 2024-01-01) Romset", GameReleaseContentType.Pack)]
        [TestCase("SNES Full Set 1500 Games", GameReleaseContentType.Pack)]
        [TestCase("Super Mario 64 Longplay 1080p x264", GameReleaseContentType.Video)]
        [TestCase("PlayStation BIOS (SCPH-1001)", GameReleaseContentType.Bios)]
        [TestCase("Zelda Tears of the Kingdom Update v1.1.0 NSW-GROUP", GameReleaseContentType.Update)]
        [TestCase("Mother 3 English Translation Patch", GameReleaseContentType.Patch)]
        public void should_recognise_non_game_content(string releaseTitle, GameReleaseContentType type)
        {
            Subject.Parse(releaseTitle).ContentType.Should().Be(type);
        }

        [TestCase("Mother 3 (Japan) [T+Eng]", RomReleaseFlags.Translation)]
        [TestCase("Star Fox 2 (Japan) (Proto)", RomReleaseFlags.Prototype)]
        [TestCase("Super.Mario.World.HACK.SNES-GROUP", RomReleaseFlags.Hack)]
        [TestCase("Some Game (USA) (Demo)", RomReleaseFlags.Demo)]
        [TestCase("Super Mario World (USA) [Hack by Someone]", RomReleaseFlags.Hack)]
        [TestCase("Super Mario World (USA) (ROM Hack v1.2)", RomReleaseFlags.Hack)]
        public void should_read_flags(string releaseTitle, RomReleaseFlags flag)
        {
            Subject.Parse(releaseTitle).Flags.Should().HaveFlag(flag);
        }

        [Test]
        public void should_keep_title_of_hack_credited_in_brackets()
        {
            var result = Subject.Parse("Super Mario World (USA) [Hack by Someone]");

            result.Title.Should().Be("Super Mario World");
            result.Flags.Should().HaveFlag(RomReleaseFlags.Hack);
        }

        [Test]
        public void should_not_flag_title_containing_hack_as_a_word()
        {
            Subject.Parse(".hack Infection (USA)").Flags.Should().NotHaveFlag(RomReleaseFlags.Hack);
        }

        [Test]
        public void should_read_edition_and_version()
        {
            var result = Subject.Parse("Final Fantasy VII (USA) (Greatest Hits) (v1.1)");

            result.Edition.Should().Be("Greatest Hits");
            result.Version.Should().Be("v1.1");
            result.Revision.Should().BeNull();
        }

        [TestCase("The.Witcher.3.Wild.Hunt.Hearts.of.Stone.DLC-GROUP", "The Witcher 3 Wild Hunt Hearts of Stone")]
        [TestCase("The Witcher 3 - DLC - Hearts of Stone [PC]", "The Witcher 3 Hearts of Stone")]
        [TestCase("Borderlands 2 Season Pass", "Borderlands 2")]
        [TestCase("Diablo III Expansion Reaper of Souls", "Diablo III Reaper of Souls")]
        public void should_read_dlc_releases(string title, string componentTitle)
        {
            var result = Subject.Parse(title);

            result.ContentType.Should().Be(GameReleaseContentType.Dlc);
            result.IsComponent.Should().BeTrue();
            result.ComponentTitle.Should().Be(componentTitle);
        }

        [TestCase("Mario.Kart.8.Deluxe.Update.v3.0.1.NSW-GROUP", "Mario Kart 8 Deluxe", "3.0.1")]
        [TestCase("Mario Kart 8 Deluxe [Update v196608] [NSP]", "Mario Kart 8 Deluxe", "196608")]
        [TestCase("Some Game Update 1.2.3", "Some Game", "1.2.3")]
        [TestCase("Some.Game.Update-GROUP", "Some Game", null)]
        public void should_read_update_releases(string title, string componentTitle, string version)
        {
            var result = Subject.Parse(title);

            result.ContentType.Should().Be(GameReleaseContentType.Update);
            result.ComponentTitle.Should().Be(componentTitle);
            result.UpdateVersion.Should().Be(version);
        }

        [TestCase("The.Witcher.3.Wild.Hunt.incl.all.DLC-GROUP", "The Witcher 3 Wild Hunt")]
        [TestCase("Stardew Valley + DLC [PC]", "Stardew Valley")]
        [TestCase("Some Game Including DLCs", "Some Game")]
        [TestCase("Some.Game.with.DLC.MULTI5-GROUP", "Some Game")]
        public void should_read_a_game_with_all_its_dlc_as_the_game(string title, string gameTitle)
        {
            var result = Subject.Parse(title);

            result.ContentType.Should().Be(GameReleaseContentType.Game);
            result.IncludesDlc.Should().BeTrue();
            result.Title.Should().Be(gameTitle);
        }
    }
}
