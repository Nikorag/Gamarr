using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GamesTests.Releases
{
    [TestFixture]
    public class GameReleaseMatcherFixture : CoreTest<GameReleaseMatcher>
    {
        private GameReleaseParser _parser;
        private List<Game> _games;
        private List<PlatformRelease> _releases;

        [SetUp]
        public void Setup()
        {
            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());
            _parser = new GameReleaseParser(Mocker.Resolve<PlatformRegistry>());

            _games = new List<Game>();
            _releases = new List<PlatformRelease>();

            GivenGame(1, "Super Mario 64", "n64");
            GivenGame(2, "Super Mario 64 DS", "nds");
            GivenGame(3, "The Legend of Zelda: A Link to the Past", "snes");
            GivenGame(4, "Final Fantasy VII", "psx", "pc");
            GivenGame(5, "Mother 3", "gba").AlternativeTitles.Add(new GameAlternativeTitle { Title = "Mother III", CleanTitle = "motheriii" });
            GivenGame(6, "Mario Paint", "snes");
        }

        private Game GivenGame(int id, string title, params string[] platforms)
        {
            var game = new Game { Id = id, Title = title, CleanTitle = GameTitleNormalizer.Clean(title), GameType = GameType.MainGame };
            _games.Add(game);

            foreach (var platform in platforms)
            {
                _releases.Add(new PlatformRelease { Id = (id * 10) + _releases.Count(r => r.GameId == id), GameId = id, PlatformId = platform });
            }

            return game;
        }

        private GameReleaseMatch Match(string title, params string[] platformIds)
        {
            return Subject.Match(_parser.Parse(title), _games, _releases, platformIds);
        }

        [TestCase("Super Mario 64 (USA)")]
        [TestCase("[N64] Super Mario 64 (USA)")]
        [TestCase("Super.Mario.64.USA.N64-GROUP")]
        public void should_match_super_mario_64(string title)
        {
            var match = Match(title);

            match.IsMatch.Should().BeTrue();
            match.Game.Id.Should().Be(1);
            match.IsAutomatic.Should().BeTrue();
        }

        [TestCase("Super Mario 64 DS (USA)")]
        [TestCase("Super.Mario.64.DS.USA.NDS-GROUP")]
        [TestCase("Super Mario 64 DS (USA) (Rev 1) [NDS]")]
        public void should_match_super_mario_64_ds_and_never_super_mario_64(string title)
        {
            var match = Match(title);

            match.IsMatch.Should().BeTrue();
            match.Game.Id.Should().Be(2);
            match.PlatformRelease.PlatformId.Should().Be("nds");
        }

        [Test]
        public void should_not_match_a_release_for_another_platform()
        {
            var match = Match("[NDS] Super Mario 64 (USA)");

            match.IsMatch.Should().BeFalse();
        }

        [TestCase("Super Mario 64 - Star Road (Hack)")]
        [TestCase("Super Mario 64 Chaos Edition")]
        [TestCase("Super Mario 64 Online")]
        public void should_not_match_titles_with_extra_words(string title)
        {
            Match(title).IsMatch.Should().BeFalse();
        }

        [Test]
        public void should_reject_a_hack_with_the_same_title()
        {
            var match = Match("Super Mario 64 (U) [h1C]");

            match.IsMatch.Should().BeFalse();
            match.Rejections.Should().Contain(r => r.Contains("hack"));
        }

        [TestCase("Super Mario 64 OST (N64) FLAC")]
        [TestCase("Super Mario 64 (USA) (Manual) [Scans]")]
        [TestCase("Super.Mario.64.Longplay.1080p.x264")]
        public void should_reject_soundtracks_manuals_and_videos(string title)
        {
            Match(title).IsMatch.Should().BeFalse();
        }

        [Test]
        public void should_match_a_game_whose_own_title_has_a_content_word()
        {
            GivenGame(7, "MTV Music Generator", "psx");

            var match = Match("MTV Music Generator (Europe) [PSX]");

            match.IsMatch.Should().BeTrue();
            match.Game.Id.Should().Be(7);
        }

        [Test]
        public void should_be_ambiguous_when_platform_is_missing_and_game_is_on_several()
        {
            var match = Match("Final Fantasy VII (USA)");

            match.IsMatch.Should().BeFalse();
            match.IsAmbiguous.Should().BeTrue();
            match.Candidates.Select(c => c.PlatformId).Should().BeEquivalentTo("psx", "pc");
        }

        [Test]
        public void should_use_indexer_platforms_to_resolve_missing_platform()
        {
            var match = Match("Final Fantasy VII (USA)", "psx");

            match.IsMatch.Should().BeTrue();
            match.PlatformRelease.PlatformId.Should().Be("psx");
            match.IsAutomatic.Should().BeTrue();
        }

        [Test]
        public void should_reject_platform_contradicting_indexer_category()
        {
            Match("[N64] Super Mario 64 (USA)", "nds").IsMatch.Should().BeFalse();
        }

        [Test]
        public void should_be_ambiguous_between_two_games_with_the_same_title()
        {
            GivenGame(8, "Aladdin", "genesis");
            GivenGame(9, "Aladdin", "genesis");

            var match = Match("Aladdin (USA) [Genesis]");

            match.IsMatch.Should().BeFalse();
            match.IsAmbiguous.Should().BeTrue();
        }

        [Test]
        public void should_match_moved_article_and_scene_title_without_punctuation()
        {
            Match("Legend of Zelda, The - A Link to the Past (USA)").Game.Id.Should().Be(3);
            Match("Legend.of.Zelda.A.Link.to.the.Past.USA.SNES-GROUP").Game.Id.Should().Be(3);
        }

        [Test]
        public void should_match_alternative_title_with_lower_confidence()
        {
            var exact = Match("Mother 3 (Japan) [GBA]");
            var alternative = Match("Mother III (Japan) [GBA]");

            alternative.IsMatch.Should().BeTrue();
            alternative.Confidence.Should().BeLessThan(exact.Confidence);
        }

        [Test]
        public void should_not_be_automatic_for_alternative_title_without_platform()
        {
            var match = Match("Mother III (Japan) [T+Eng]");

            match.IsMatch.Should().BeTrue();
            match.IsAutomatic.Should().BeFalse();
        }

        [Test]
        public void should_choose_release_by_edition()
        {
            _releases.Add(new PlatformRelease { Id = 99, GameId = 4, PlatformId = "psx", Edition = "Greatest Hits" });

            Match("Final Fantasy VII (USA) (Greatest Hits) [PSX]").PlatformRelease.Id.Should().Be(99);
            Match("Final Fantasy VII (USA) [PSX]").PlatformRelease.Id.Should().Be(40);
        }

        [Test]
        public void should_reject_a_romset()
        {
            Match("Nintendo 64 (No-Intro 2024-01-01) Romset").IsMatch.Should().BeFalse();
        }

        [TestCase("The.Witcher.3.Wild.Hunt.Hearts.of.Stone.DLC-GROUP", 100, "Hearts of Stone")]
        [TestCase("The Witcher 3 Hearts of Stone DLC [PC]", 75, "Hearts of Stone")]
        public void should_match_dlc_to_its_game_with_the_dlc_name(string title, int confidence, string name)
        {
            GivenGame(20, "The Witcher 3: Wild Hunt", "win");

            var match = Match(title, "win");

            match.IsMatch.Should().BeTrue(string.Join("; ", match.Rejections));
            match.Game.Id.Should().Be(20);
            match.ComponentType.Should().Be(GameReleaseContentType.Dlc);
            match.ComponentName.Should().Be(name);
            match.Confidence.Should().Be(confidence);
        }

        [Test]
        public void should_refuse_dlc_that_does_not_say_which()
        {
            GivenGame(20, "Borderlands 2", "win");

            var match = Match("Borderlands.2.DLC-GROUP");

            match.IsMatch.Should().BeFalse();
            match.Rejections.Should().ContainSingle(r => r.Contains("does not say which"));
        }

        [Test]
        public void should_match_an_update_with_its_version()
        {
            GivenGame(20, "Mario Kart 8 Deluxe", "switch");

            var match = Match("Mario.Kart.8.Deluxe.Update.v3.0.1.NSW-GROUP");

            match.IsMatch.Should().BeTrue(string.Join("; ", match.Rejections));
            match.ComponentType.Should().Be(GameReleaseContentType.Update);
        }

        [Test]
        public void should_refuse_an_update_without_a_version()
        {
            GivenGame(20, "Mario Kart 8 Deluxe", "switch");

            Match("Mario.Kart.8.Deluxe.Update.NSW-GROUP").Rejections.Should().ContainSingle(r => r.Contains("which version"));
        }

        [Test]
        public void should_match_a_game_with_all_its_dlc_as_the_game()
        {
            GivenGame(20, "Stardew Valley", "win");

            var match = Match("Stardew Valley + DLC [PC]");

            match.IsMatch.Should().BeTrue(string.Join("; ", match.Rejections));
            match.ComponentType.Should().BeNull();
        }

        [Test]
        public void should_read_a_game_named_like_a_dlc_as_that_game()
        {
            GivenGame(20, "Galactic Expansion", "snes");

            var match = Match("Galactic Expansion (USA)");

            match.IsMatch.Should().BeTrue(string.Join("; ", match.Rejections));
            match.ComponentType.Should().BeNull();
        }
    }
}
