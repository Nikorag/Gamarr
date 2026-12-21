using System;
using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.History;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.HistoryTests
{
    // HistoryService.FindGrab against the real repository, so null download ids are queried as the database sees them.
    [TestFixture]
    public class FindGrabFixture : DbTest<HistoryService, GameHistory>
    {
        [SetUp]
        public void Setup()
        {
            Mocker.SetConstant<IHistoryRepository>(Mocker.Resolve<HistoryRepository>());
        }

        private GameHistory GivenGrab(string downloadId, string title, DateTime date, int platformReleaseId = 1)
        {
            var history = new GameHistory
            {
                GameId = 1,
                PlatformReleaseId = platformReleaseId,
                DownloadId = downloadId,
                SourceTitle = title,
                EventType = GameHistoryEventType.Grabbed,
                Date = date,
                Quality = new QualityModel(Quality.NoIntro),
                Languages = new List<Language>()
            };

            return Db.Insert(history);
        }

        [Test]
        public void should_find_grab_by_download_id()
        {
            GivenGrab("hash", "Super Mario 64 (USA)", DateTime.UtcNow.AddDays(-1));

            Subject.FindGrab("hash", "some other title").Should().NotBeNull();
        }

        [Test]
        public void should_find_grab_without_download_id_by_title()
        {
            GivenGrab(null, "Super Mario 64 (USA)", DateTime.UtcNow.AddDays(-1));

            var grab = Subject.FindGrab(null, "Super Mario 64 (USA)");

            grab.Should().NotBeNull();
            grab.SourceTitle.Should().Be("Super Mario 64 (USA)");
        }

        [Test]
        public void should_not_link_download_without_id_to_grab_of_another_title()
        {
            GivenGrab(null, "Mario Paint (USA)", DateTime.UtcNow.AddHours(-1), 2);
            GivenGrab(null, "Super Mario 64 (USA)", DateTime.UtcNow.AddDays(-1));

            var grab = Subject.FindGrab(null, "Super Mario 64 (USA)");

            grab.Should().NotBeNull();
            grab.SourceTitle.Should().Be("Super Mario 64 (USA)");
            grab.PlatformReleaseId.Should().Be(1);
        }

        [Test]
        public void should_not_find_grab_without_download_id_older_than_30_days()
        {
            GivenGrab(null, "Super Mario 64 (USA)", DateTime.UtcNow.AddDays(-31));

            Subject.FindGrab(null, "Super Mario 64 (USA)").Should().BeNull();
        }

        [Test]
        public void should_not_link_by_title_to_grab_that_has_a_download_id()
        {
            GivenGrab("hash", "Super Mario 64 (USA)", DateTime.UtcNow.AddDays(-1));

            Subject.FindGrab(null, "Super Mario 64 (USA)").Should().BeNull();
        }
    }
}
