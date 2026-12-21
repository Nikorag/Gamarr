using System;
using System.Collections.Generic;
using System.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.History;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.HistoryTests
{
    [TestFixture]
    public class HistoryRepositoryFixture : DbTest<HistoryRepository, GameHistory>
    {
        [Test]
        public void should_read_write_dictionary()
        {
            var history = Builder<GameHistory>.CreateNew()
                .With(c => c.Languages = new List<Language> { Language.English })
                .With(c => c.Quality = new QualityModel())
                .BuildNew();

            history.Data.Add("key1", "value1");
            history.Data.Add("key2", "value2");

            Subject.Insert(history);

            StoredModel.Data.Should().HaveCount(2);
        }

        [Test]
        public void should_get_download_history()
        {
            var historyBluray = Builder<GameHistory>.CreateNew()
                .With(c => c.Languages = new List<Language> { Language.English })
                .With(c => c.Quality = new QualityModel(Quality.Bluray1080p))
                .With(c => c.PlatformReleaseId = 12)
                .With(c => c.EventType = GameHistoryEventType.Grabbed)
                .BuildNew();

            var historyDvd = Builder<GameHistory>.CreateNew()
                .With(c => c.Languages = new List<Language> { Language.English })
                .With(c => c.Quality = new QualityModel(Quality.DVD))
                .With(c => c.PlatformReleaseId = 12)
                .With(c => c.EventType = GameHistoryEventType.Grabbed)
             .BuildNew();

            Subject.Insert(historyBluray);
            Subject.Insert(historyDvd);

            var downloadHistory = Subject.FindDownloadHistory(12, new QualityModel(Quality.Bluray1080p));

            downloadHistory.Should().HaveCount(1);
        }

        [Test]
        public void should_delete_history_items_by_gameId()
        {
            var items = Builder<GameHistory>.CreateListOfSize(5)
                .TheFirst(1)
                .With(c => c.GameId = 8)
                .TheRest()
                .With(c => c.GameId = 7)
                .All()
                .With(c => c.Id = 0)
                .With(c => c.Quality = new QualityModel(Quality.Bluray1080p))
                .With(c => c.Languages = new List<Language> { Language.English })
                .With(c => c.EventType = GameHistoryEventType.Grabbed)
                .BuildListOfNew();

            Db.InsertMany(items);

            Subject.DeleteForGames(new List<int> { 7 });

            var dbItems = Subject.All();
            var removedItems = dbItems.Where(h => h.GameId == 7);
            var nonRemovedItems = dbItems.Where(h => h.GameId == 8);

            removedItems.Should().HaveCount(0);
            nonRemovedItems.Should().HaveCount(1);
        }

        [Test]
        public void should_find_grabs_without_download_id_by_title_since_date()
        {
            var items = Builder<GameHistory>.CreateListOfSize(4)
                .All()
                .With(c => c.Id = 0)
                .With(c => c.Quality = new QualityModel(Quality.NoIntro))
                .With(c => c.Languages = new List<Language>())
                .With(c => c.EventType = GameHistoryEventType.Grabbed)
                .With(c => c.SourceTitle = "Super Mario 64 (USA)")
                .With(c => c.DownloadId = null)
                .With(c => c.Date = DateTime.UtcNow.AddDays(-1))
                .TheFirst(1)
                .With(c => c.DownloadId = "hash")
                .TheNext(1)
                .With(c => c.SourceTitle = "Mario Paint (USA)")
                .TheNext(1)
                .With(c => c.Date = DateTime.UtcNow.AddDays(-60))
                .BuildListOfNew();

            Db.InsertMany(items);

            var grabs = Subject.FindGrabsWithoutDownloadId("Super Mario 64 (USA)", DateTime.UtcNow.AddDays(-30));

            grabs.Should().HaveCount(1);
            grabs.Single().DownloadId.Should().BeNull();
        }
    }
}
