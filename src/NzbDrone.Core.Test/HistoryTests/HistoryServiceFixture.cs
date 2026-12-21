using System;
using System.Collections.Generic;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Download;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.History;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.HistoryTests
{
    [TestFixture]
    public class HistoryServiceFixture : CoreTest<HistoryService>
    {
        private const string TITLE = "Super Mario 64 (USA) [N64]";

        private static GameHistory Grab(string downloadId, DateTime date, string title = TITLE)
        {
            return new GameHistory
            {
                DownloadId = downloadId,
                SourceTitle = title,
                EventType = GameHistoryEventType.Grabbed,
                Date = date
            };
        }

        private void GivenHistoryForDownloadId(string downloadId, params GameHistory[] history)
        {
            Mocker.GetMock<IHistoryRepository>()
                  .Setup(s => s.FindByDownloadId(downloadId))
                  .Returns(new List<GameHistory>(history));
        }

        private void GivenGrabsWithoutDownloadId(params GameHistory[] history)
        {
            Mocker.GetMock<IHistoryRepository>()
                  .Setup(s => s.FindGrabsWithoutDownloadId(It.IsAny<string>(), It.IsAny<DateTime>()))
                  .Returns(new List<GameHistory>(history));
        }

        [Test]
        public void find_grab_should_return_latest_grab_for_download_id()
        {
            var older = Grab("hash", DateTime.UtcNow.AddDays(-2));
            var newer = Grab("hash", DateTime.UtcNow.AddDays(-1));
            var imported = new GameHistory { DownloadId = "hash", EventType = GameHistoryEventType.DownloadFolderImported, Date = DateTime.UtcNow };

            GivenHistoryForDownloadId("hash", older, newer, imported);

            Subject.FindGrab("hash", TITLE).Should().Be(newer);

            Mocker.GetMock<IHistoryRepository>()
                  .Verify(v => v.FindGrabsWithoutDownloadId(It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never());
        }

        [Test]
        public void find_grab_should_fall_back_to_title_for_grabs_without_download_id()
        {
            var grab = Grab(null, DateTime.UtcNow.AddDays(-1));

            GivenHistoryForDownloadId("hash");
            GivenGrabsWithoutDownloadId(grab);

            Subject.FindGrab("hash", TITLE).Should().Be(grab);

            Mocker.GetMock<IHistoryRepository>()
                  .Verify(v => v.FindGrabsWithoutDownloadId(TITLE, It.Is<DateTime>(d => d < DateTime.UtcNow.AddDays(-29) && d > DateTime.UtcNow.AddDays(-31))), Times.Once());
        }

        [Test]
        public void find_grab_should_use_title_when_download_has_no_download_id()
        {
            var grab = Grab(null, DateTime.UtcNow.AddDays(-1));

            GivenGrabsWithoutDownloadId(grab);

            Subject.FindGrab(null, TITLE).Should().Be(grab);

            Mocker.GetMock<IHistoryRepository>()
                  .Verify(v => v.FindByDownloadId(It.IsAny<string>()), Times.Never());
        }

        [Test]
        public void find_grab_should_return_latest_grab_by_title()
        {
            var older = Grab(null, DateTime.UtcNow.AddDays(-3));
            var newer = Grab(null, DateTime.UtcNow.AddDays(-1));

            GivenGrabsWithoutDownloadId(older, newer);

            Subject.FindGrab(null, TITLE).Should().Be(newer);
        }

        [Test]
        public void find_grab_should_return_null_without_title_when_no_grab_for_download_id()
        {
            GivenHistoryForDownloadId("hash");

            Subject.FindGrab("hash", null).Should().BeNull();

            Mocker.GetMock<IHistoryRepository>()
                  .Verify(v => v.FindGrabsWithoutDownloadId(It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never());
        }

        [Test]
        public void should_record_grab_with_game_and_platform_release()
        {
            var remoteGame = new RemoteGame
            {
                Game = new Game { Id = 3 },
                PlatformRelease = new PlatformRelease { Id = 30, GameId = 3 },
                ParsedRelease = new ParsedGameRelease { Title = "Super Mario 64", ReleaseGroup = "GROUP" },
                Quality = new QualityModel(Quality.NoIntro),
                Languages = new List<Language> { Language.English },
                Release = new ReleaseInfo { Title = TITLE, Indexer = "Indexer", DownloadProtocol = DownloadProtocol.Usenet, PublishDate = DateTime.UtcNow },
                MatchOverridden = true,
                ReleaseSource = ReleaseSourceType.InteractiveSearch
            };

            Subject.Handle(new GameGrabbedEvent(remoteGame) { DownloadId = "abcd", DownloadClient = "Sab" });

            Mocker.GetMock<IHistoryRepository>()
                  .Verify(v => v.Insert(It.Is<GameHistory>(h =>
                      h.EventType == GameHistoryEventType.Grabbed &&
                      h.GameId == 3 &&
                      h.PlatformReleaseId == 30 &&
                      h.DownloadId == "abcd" &&
                      h.SourceTitle == TITLE &&
                      h.Data["matchOverridden"] == "True" &&
                      h.Data[GameHistory.RELEASE_SOURCE] == "InteractiveSearch" &&
                      h.Data[GameHistory.MATCH_CONFIDENCE] == "100")),
                Times.Once());
        }
    }
}
