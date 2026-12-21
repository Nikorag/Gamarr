using System.Linq;
using NLog;
using NzbDrone.Core.Download;
using NzbDrone.Core.Games.Import;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Games
{
    // Keeps a platform release's status in step with its files and downloads: Available once it has a file,
    // Downloading after a grab, DownloadFailed when that download fails, Missing when its last file goes.
    public class PlatformReleaseStatusService : IHandle<GameGrabbedEvent>,
                                                IHandle<GameImportedEvent>,
                                                IHandle<DownloadFailedEvent>,
                                                IHandle<GameFileDeletedEvent>
    {
        private readonly IPlatformReleaseRepository _repository;
        private readonly IGameFileRepository _gameFileRepository;
        private readonly Logger _logger;

        public PlatformReleaseStatusService(IPlatformReleaseRepository repository, IGameFileRepository gameFileRepository, Logger logger)
        {
            _repository = repository;
            _gameFileRepository = gameFileRepository;
            _logger = logger;
        }

        public void Handle(GameGrabbedEvent message)
        {
            var release = message.RemoteGame?.PlatformRelease;

            // An upgrade download leaves an available release available.
            if (release != null && !HasFiles(release.Id))
            {
                SetStatus(release.Id, GameStatus.Downloading);
            }
        }

        public void Handle(GameImportedEvent message)
        {
            SetStatus(message.PlatformRelease.Id, GameStatus.Available);
        }

        public void Handle(DownloadFailedEvent message)
        {
            if (message.PlatformReleaseId > 0 && !HasFiles(message.PlatformReleaseId))
            {
                SetStatus(message.PlatformReleaseId, GameStatus.DownloadFailed);
            }
        }

        public void Handle(GameFileDeletedEvent message)
        {
            // An upgrade deletes the old copy after the new one is in place, so files remain and nothing changes.
            if (!HasFiles(message.GameFile.PlatformReleaseId))
            {
                SetStatus(message.GameFile.PlatformReleaseId, GameStatus.Missing);
            }
        }

        private bool HasFiles(int platformReleaseId) => _gameFileRepository.GetByPlatformReleaseId(platformReleaseId).Any();

        private void SetStatus(int platformReleaseId, GameStatus status)
        {
            _logger.Trace("Platform release {0} is now {1}", platformReleaseId, status);
            _repository.SetStatus(platformReleaseId, status);
        }
    }
}
