using System.Collections.Generic;
using FizzWare.NBuilder;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games;
using NzbDrone.Core.History;
using NzbDrone.Core.Housekeeping.Housekeepers;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.Housekeeping.Housekeepers
{
    [TestFixture]
    public class CleanupOrphanedHistoryItemsFixture : DbTest<CleanupOrphanedHistoryItems, GameHistory>
    {
        private Game _game;
        private PlatformRelease _platformRelease;

        [SetUp]
        public void Setup()
        {
            _game = Builder<Game>.CreateNew()
                                     .BuildNew();

            _platformRelease = Builder<PlatformRelease>.CreateNew()
                                       .BuildNew();
        }

        private void GivenGame()
        {
            Db.Insert(_game);
        }

        private void GivenPlatformRelease()
        {
            Db.Insert(_platformRelease);
        }

        [Test]
        public void should_delete_orphaned_items_by_game()
        {
            GivenPlatformRelease();

            var history = Builder<GameHistory>.CreateNew()
                .With(h => h.Languages = new List<Language> { Language.English })
                .With(h => h.Quality = new QualityModel())
                .With(h => h.PlatformReleaseId = _platformRelease.Id)
                .BuildNew();
            Db.Insert(history);

            Subject.Clean();
            AllStoredModels.Should().BeEmpty();
        }

        [Test]
        public void should_delete_orphaned_items_by_platformRelease()
        {
            GivenGame();

            var history = Builder<GameHistory>.CreateNew()
                .With(h => h.Languages = new List<Language> { Language.English })
                .With(h => h.Quality = new QualityModel())
                .With(h => h.GameId = _game.Id)
                .BuildNew();
            Db.Insert(history);

            Subject.Clean();
            AllStoredModels.Should().BeEmpty();
        }

        [Test]
        public void should_not_delete_unorphaned_data_by_game()
        {
            GivenGame();
            GivenPlatformRelease();

            var history = Builder<GameHistory>.CreateListOfSize(2)
                .All()
                .With(h => h.Languages = new List<Language> { Language.English })
                .With(h => h.Quality = new QualityModel())
                .With(h => h.PlatformReleaseId = _platformRelease.Id)
                .TheFirst(1)
                .With(h => h.GameId = _game.Id)
                .BuildListOfNew();

            Db.InsertMany(history);

            Subject.Clean();
            AllStoredModels.Should().HaveCount(1);
            AllStoredModels.Should().Contain(h => h.GameId == _game.Id);
        }

        [Test]
        public void should_not_delete_unorphaned_data_by_platformRelease()
        {
            GivenGame();
            GivenPlatformRelease();

            var history = Builder<GameHistory>.CreateListOfSize(2)
                .All()
                .With(h => h.Languages = new List<Language> { Language.English })
                .With(h => h.Quality = new QualityModel())
                .With(h => h.GameId = _game.Id)
                .TheFirst(1)
                .With(h => h.PlatformReleaseId = _platformRelease.Id)
                .BuildListOfNew();

            Db.InsertMany(history);

            Subject.Clean();
            AllStoredModels.Should().HaveCount(1);
            AllStoredModels.Should().Contain(h => h.PlatformReleaseId == _platformRelease.Id);
        }
    }
}
