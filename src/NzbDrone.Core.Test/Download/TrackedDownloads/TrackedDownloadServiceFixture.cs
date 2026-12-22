using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.Download;
using NzbDrone.Core.Download.History;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.History;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Test.GamesTests.Components;

namespace NzbDrone.Core.Test.Download.TrackedDownloads
{
    [TestFixture]
    public class TrackedDownloadServiceFixture : CoreTest<TrackedDownloadService>
    {
        private Game _game;
        private PlatformRelease _platformRelease;
        private DownloadClientDefinition _client;

        [SetUp]
        public void Setup()
        {
            Mocker.UseInMemoryComponents();
            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());

            var registry = Mocker.Resolve<PlatformRegistry>();
            Mocker.SetConstant<IPlatformRegistry>(registry);
            Mocker.SetConstant<IGameReleaseParser>(new GameReleaseParser(registry));
            Mocker.SetConstant<IGameReleaseMatcher>(new GameReleaseMatcher());

            Mocker.GetMock<ICustomFormatCalculationService>()
                  .Setup(s => s.ParseCustomFormat(It.IsAny<RemoteGame>(), It.IsAny<long>()))
                  .Returns(new List<CustomFormat>());

            Mocker.SetConstant<IRemoteGameBuilder>(Mocker.Resolve<RemoteGameBuilder>());

            _game = new Game { Id = 5, Title = "Super Mario 64", CleanTitle = GameTitleNormalizer.Clean("Super Mario 64"), GameType = GameType.MainGame };
            _platformRelease = new PlatformRelease { Id = 50, GameId = 5, PlatformId = "n64" };

            Mocker.GetMock<IGameService>()
                  .Setup(s => s.GetAllGames())
                  .Returns(new List<Game> { _game });

            Mocker.GetMock<IGameService>()
                  .Setup(s => s.GetGame(_game.Id))
                  .Returns(_game);

            Mocker.GetMock<IPlatformReleaseService>()
                  .Setup(s => s.GetAll())
                  .Returns(new List<PlatformRelease> { _platformRelease });

            Mocker.GetMock<IPlatformReleaseService>()
                  .Setup(s => s.Get(It.IsAny<IEnumerable<int>>()))
                  .Returns<IEnumerable<int>>(ids => ids.Contains(_platformRelease.Id) ? new List<PlatformRelease> { _platformRelease } : new List<PlatformRelease>());

            _client = new DownloadClientDefinition
            {
                Id = 1,
                Name = "Client",
                Protocol = DownloadProtocol.Torrent
            };
        }

        private DownloadClientItem GivenDownloadItem(string title, string downloadId)
        {
            return new DownloadClientItem
            {
                Title = title,
                DownloadId = downloadId,
                TotalSize = 1000,
                DownloadClientInfo = new DownloadClientItemClientInfo
                {
                    Protocol = _client.Protocol,
                    Id = _client.Id,
                    Name = _client.Name
                }
            };
        }

        private GameHistory GivenGrab(string downloadId, string title, bool matchOverridden = false)
        {
            var grab = new GameHistory
            {
                GameId = _game.Id,
                PlatformReleaseId = _platformRelease.Id,
                DownloadId = downloadId,
                SourceTitle = title,
                EventType = GameHistoryEventType.Grabbed,
                Date = DateTime.UtcNow.AddHours(-1),
                Quality = new QualityModel(Quality.NoIntro),
                Data = new Dictionary<string, string>
                {
                    { "indexer", "My Indexer" },
                    { "protocol", "Torrent" },
                    { "matchOverridden", matchOverridden.ToString() },
                    { GameHistory.RELEASE_SOURCE, ReleaseSourceType.InteractiveSearch.ToString() }
                }
            };

            Mocker.GetMock<IHistoryService>()
                  .Setup(s => s.FindGrab(downloadId, It.IsAny<string>()))
                  .Returns(grab);

            return grab;
        }

        [Test]
        public void should_map_remote_game_from_grab_history()
        {
            GivenGrab("hash1", "Super Mario 64 (USA) [N64]");

            var trackedDownload = Subject.TrackDownload(_client, GivenDownloadItem("some folder name", "hash1"));

            trackedDownload.RemoteGame.Should().NotBeNull();
            trackedDownload.RemoteGame.Game.Should().Be(_game);
            trackedDownload.RemoteGame.PlatformRelease.Should().Be(_platformRelease);
            trackedDownload.RemoteGame.GameRequested.Should().BeTrue();
            trackedDownload.RemoteGame.MatchOverridden.Should().BeFalse();
            trackedDownload.RemoteGame.Quality.Quality.Should().Be(Quality.NoIntro);
            trackedDownload.RemoteGame.Release.Title.Should().Be("Super Mario 64 (USA) [N64]");
            trackedDownload.RemoteGame.Release.DownloadProtocol.Should().Be(DownloadProtocol.Torrent);
            trackedDownload.RemoteGame.ReleaseSource.Should().Be(ReleaseSourceType.InteractiveSearch);
            trackedDownload.Indexer.Should().Be("My Indexer");
        }

        [Test]
        public void should_preserve_overridden_match_from_grab_history()
        {
            GivenGrab("hash1", "Some Unrecognisable Release", true);

            var trackedDownload = Subject.TrackDownload(_client, GivenDownloadItem("Some Unrecognisable Release", "hash1"));

            trackedDownload.RemoteGame.Should().NotBeNull();
            trackedDownload.RemoteGame.PlatformRelease.Should().Be(_platformRelease);
            trackedDownload.RemoteGame.MatchOverridden.Should().BeTrue();
            trackedDownload.RemoteGame.MatchConfidence.Should().Be(100);
            trackedDownload.RemoteGame.GameRequested.Should().BeTrue();
        }

        [Test]
        public void should_set_indexer_id_from_download_history()
        {
            GivenGrab("hash1", "Super Mario 64 (USA) [N64]");

            Mocker.GetMock<IDownloadHistoryService>()
                  .Setup(s => s.GetLatestGrab("hash1"))
                  .Returns(new DownloadHistory { IndexerId = 7, DownloadId = "hash1" });

            var trackedDownload = Subject.TrackDownload(_client, GivenDownloadItem("some folder name", "hash1"));

            trackedDownload.RemoteGame.Release.IndexerId.Should().Be(7);
        }

        [Test]
        public void should_link_download_without_download_id_by_title()
        {
            // Blackhole clients return no id when grabbing, so the grab is stored without one; the watch folder
            // item gets a synthetic id that no history has, and the history service falls back to the title.
            var grab = GivenGrab(null, "Super Mario 64 (USA) [N64]");

            Mocker.GetMock<IHistoryService>()
                  .Setup(s => s.FindGrab("Blackhole_Super Mario 64 (USA) [N64]_123", "Super Mario 64 (USA) [N64]"))
                  .Returns(grab);

            var trackedDownload = Subject.TrackDownload(_client, GivenDownloadItem("Super Mario 64 (USA) [N64]", "Blackhole_Super Mario 64 (USA) [N64]_123"));

            Mocker.GetMock<IHistoryService>()
                  .Verify(s => s.FindGrab("Blackhole_Super Mario 64 (USA) [N64]_123", "Super Mario 64 (USA) [N64]"), Times.Once());

            trackedDownload.RemoteGame.Should().NotBeNull();
            trackedDownload.RemoteGame.PlatformRelease.Should().Be(_platformRelease);
            trackedDownload.RemoteGame.GameRequested.Should().BeTrue();
        }

        [Test]
        public void should_match_download_without_history_by_title_for_display_only()
        {
            var trackedDownload = Subject.TrackDownload(_client, GivenDownloadItem("Super Mario 64 (USA) [N64]", "hash2"));

            trackedDownload.RemoteGame.Should().NotBeNull();
            trackedDownload.RemoteGame.PlatformRelease.Should().Be(_platformRelease);
            trackedDownload.RemoteGame.Game.Should().Be(_game);
            trackedDownload.RemoteGame.GameRequested.Should().BeFalse();
            trackedDownload.RemoteGame.MatchOverridden.Should().BeFalse();
            trackedDownload.RemoteGame.Match.Should().NotBeNull();
        }

        [Test]
        public void should_not_map_download_without_history_that_does_not_match_a_game()
        {
            var trackedDownload = Subject.TrackDownload(_client, GivenDownloadItem("Banjo-Kazooie (USA) [N64]", "hash3"));

            trackedDownload.RemoteGame.Should().BeNull();
        }

        [Test]
        public void should_set_state_from_download_history()
        {
            GivenGrab("hash1", "Super Mario 64 (USA) [N64]");

            Mocker.GetMock<IDownloadHistoryService>()
                  .Setup(s => s.GetLatestDownloadHistoryItem("hash1"))
                  .Returns(new DownloadHistory { EventType = DownloadHistoryEventType.DownloadImported, DownloadId = "hash1" });

            var trackedDownload = Subject.TrackDownload(_client, GivenDownloadItem("some folder name", "hash1"));

            trackedDownload.State.Should().Be(TrackedDownloadState.Imported);
        }

        [Test]
        public void should_unmap_tracked_download_when_platform_release_deleted()
        {
            GivenGrab("hash1", "Super Mario 64 (USA) [N64]");

            Subject.TrackDownload(_client, GivenDownloadItem("some folder name", "hash1"));

            Mocker.GetMock<IHistoryService>()
                  .Setup(s => s.FindGrab(It.IsAny<string>(), It.IsAny<string>()))
                  .Returns((GameHistory)null);

            Mocker.GetMock<IPlatformReleaseService>()
                  .Setup(s => s.GetAll())
                  .Returns(new List<PlatformRelease>());

            Subject.Handle(new PlatformReleaseDeletedEvent(_platformRelease, false));

            var trackedDownloads = Subject.GetTrackedDownloads();
            trackedDownloads.Should().HaveCount(1);
            trackedDownloads.First().RemoteGame.Should().BeNull();
        }
    }
}
