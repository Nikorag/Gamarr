using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Components;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GamesTests.Components
{
    [TestFixture]
    public class GameComponentResolverFixture : CoreTest
    {
        private List<GameComponent> _components;
        private GameReleaseParser _parser;
        private Game _game;
        private PlatformRelease _release;

        [SetUp]
        public void Setup()
        {
            _components = Mocker.UseInMemoryComponents();
            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());
            _parser = new GameReleaseParser(Mocker.Resolve<PlatformRegistry>());

            _game = new Game { Id = 1, Title = "The Witcher 3: Wild Hunt", CleanTitle = GameTitleNormalizer.Clean("The Witcher 3: Wild Hunt") };
            _release = new PlatformRelease { Id = 2, GameId = 1, PlatformId = "win", MonitorUpdates = true };

            _components.Add(new GameComponent { Id = 10, GameId = 1, PlatformReleaseId = 2, Type = GameComponentType.Base, Key = "base" });
            _components.Add(new GameComponent { Id = 11, GameId = 1, PlatformReleaseId = 2, Type = GameComponentType.Dlc, Key = "igdb:1", Title = "The Witcher 3: Wild Hunt - Hearts of Stone" });
            _components.Add(new GameComponent { Id = 12, GameId = 1, PlatformReleaseId = 2, Type = GameComponentType.Dlc, Key = "igdb:2", Title = "Blood and Wine" });
            _components.Add(new GameComponent { Id = 13, GameId = 1, PlatformReleaseId = 2, Type = GameComponentType.Update, Key = "1.31", Title = "Update 1.31" });
        }

        private ResolvedComponent Resolve(string title)
        {
            return Mocker.Resolve<GameComponentResolver>().Resolve(_parser.Parse(title), null, _game, _release);
        }

        [TestCase("The.Witcher.3.Wild.Hunt.Hearts.of.Stone.DLC-GROUP", 11)]
        [TestCase("The.Witcher.3.Wild.Hunt.Blood.and.Wine.DLC-GROUP", 12)]
        [TestCase("The.Witcher.3.Wild.Hunt.GOG", 10)]
        [TestCase("The Witcher 3 Wild Hunt Update v1.31", 13)]
        public void should_find_the_component(string title, int id)
        {
            Resolve(title).Component.Id.Should().Be(id);
        }

        [Test]
        public void should_give_a_new_update_version_as_an_unsaved_component()
        {
            var resolved = Resolve("The Witcher 3 Wild Hunt Update v1.32");

            resolved.Component.Id.Should().Be(0);
            resolved.Component.Type.Should().Be(GameComponentType.Update);
            resolved.Component.Key.Should().Be("1.32");
            resolved.Component.Monitored.Should().BeTrue("the release monitors updates");
        }

        [Test]
        public void should_report_a_dlc_the_game_is_not_known_to_have()
        {
            var resolved = Resolve("The.Witcher.3.Wild.Hunt.Unknown.Thing.DLC-GROUP");

            resolved.Component.Should().BeNull();
            resolved.Problem.Should().Contain("no DLC called 'Unknown Thing'");
        }

        [Test]
        public void should_add_a_dlc_found_in_the_library_under_its_own_name()
        {
            var component = Mocker.Resolve<GameComponentResolver>().FindOrAddDlc(_game, _release, "The Witcher 3 Wild Hunt - Secret Pack");

            component.Type.Should().Be(GameComponentType.Dlc);
            component.Title.Should().Be("Secret Pack");
            component.Key.Should().Be("local:secretpack");
            _components.Should().Contain(component);
        }
    }
}
