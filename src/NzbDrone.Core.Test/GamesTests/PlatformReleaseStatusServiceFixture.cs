using System.Collections.Generic;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Download;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Import;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Test.GamesTests.Components;

namespace NzbDrone.Core.Test.GamesTests
{
    [TestFixture]
    public class PlatformReleaseStatusServiceFixture : CoreTest<PlatformReleaseStatusService>
    {
        private PlatformRelease _release;
        private List<GameFile> _files;

        [SetUp]
        public void Setup()
        {
            Mocker.UseInMemoryComponents();
            _release = new PlatformRelease { Id = 7, GameId = 3, PlatformId = "sms" };
            _files = new List<GameFile>();

            Mocker.GetMock<IGameFileRepository>()
                  .Setup(s => s.GetByPlatformReleaseId(7))
                  .Returns(() => _files);
        }

        private void VerifyStatus(GameStatus status)
        {
            Mocker.GetMock<IPlatformReleaseRepository>().Verify(s => s.SetStatus(7, status), Times.Once());
        }

        private void VerifyNoChange()
        {
            Mocker.GetMock<IPlatformReleaseRepository>().Verify(s => s.SetStatus(It.IsAny<int>(), It.IsAny<GameStatus>()), Times.Never());
        }

        [Test]
        public void should_be_downloading_after_grab_when_release_has_no_files()
        {
            Subject.Handle(new GameGrabbedEvent(new RemoteGame { PlatformRelease = _release }));

            VerifyStatus(GameStatus.Downloading);
        }

        [Test]
        public void should_stay_available_when_grabbing_an_upgrade()
        {
            _files.Add(new GameFile { Id = 1, PlatformReleaseId = 7 });

            Subject.Handle(new GameGrabbedEvent(new RemoteGame { PlatformRelease = _release }));

            VerifyNoChange();
        }

        [Test]
        public void should_be_available_after_import()
        {
            Subject.Handle(new GameImportedEvent { PlatformRelease = _release, GameFile = new GameFile { PlatformReleaseId = 7 } });

            VerifyStatus(GameStatus.Available);
        }

        [Test]
        public void dlc_arriving_should_not_make_the_game_available()
        {
            var dlc = Mocker.Resolve<NzbDrone.Core.Games.Components.IGameComponentService>().GetOrAddLocalDlc(_release, "Booster Pass");

            Subject.Handle(new GameImportedEvent { PlatformRelease = _release, GameFile = new GameFile { PlatformReleaseId = 7, ComponentId = dlc.Id } });

            Mocker.GetMock<IPlatformReleaseRepository>().Verify(s => s.SetStatus(It.IsAny<int>(), It.IsAny<GameStatus>()), Times.Never());
        }

        [Test]
        public void should_be_download_failed_when_download_fails_without_files()
        {
            Subject.Handle(new DownloadFailedEvent { PlatformReleaseId = 7 });

            VerifyStatus(GameStatus.DownloadFailed);
        }

        [Test]
        public void should_be_missing_when_last_file_is_deleted()
        {
            Subject.Handle(new GameFileDeletedEvent(new GameFile { PlatformReleaseId = 7 }, GameFileDeleteReason.Manual));

            VerifyStatus(GameStatus.Missing);
        }

        [Test]
        public void should_not_change_when_other_files_remain_after_delete()
        {
            _files.Add(new GameFile { Id = 2, PlatformReleaseId = 7 });

            Subject.Handle(new GameFileDeletedEvent(new GameFile { Id = 1, PlatformReleaseId = 7 }, GameFileDeleteReason.Upgrade));

            VerifyNoChange();
        }
    }
}
