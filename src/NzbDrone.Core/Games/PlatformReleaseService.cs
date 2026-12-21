using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Games
{
    public interface IPlatformReleaseService
    {
        PlatformRelease Get(int id);
        List<PlatformRelease> Get(IEnumerable<int> ids);
        List<PlatformRelease> GetAll();
        List<string> GetAllPaths();
        List<PlatformRelease> GetByGameId(int gameId);
        PlatformRelease Find(int gameId, string platformId, string edition);
        PlatformRelease Insert(PlatformRelease release);
        PlatformRelease Update(PlatformRelease release);
        List<PlatformRelease> Update(List<PlatformRelease> releases);
        void SetMonitored(IEnumerable<int> ids, bool monitored);
        void UpdateLastSearchTime(PlatformRelease release);

        // Writes only the release dates from metadata, keeping changes the user made meanwhile.
        void UpdateReleaseDates(List<PlatformRelease> releases);
        void Delete(int id, bool deleteFiles);
    }

    public class PlatformReleaseService : IPlatformReleaseService
    {
        private readonly IPlatformReleaseRepository _repository;
        private readonly IGameFileRepository _gameFileRepository;
        private readonly IRecycleBinProvider _recycleBinProvider;
        private readonly IDiskProvider _diskProvider;
        private readonly IEventAggregator _eventAggregator;
        private readonly Logger _logger;

        public PlatformReleaseService(IPlatformReleaseRepository repository,
                                      IGameFileRepository gameFileRepository,
                                      IRecycleBinProvider recycleBinProvider,
                                      IDiskProvider diskProvider,
                                      IEventAggregator eventAggregator,
                                      Logger logger)
        {
            _repository = repository;
            _gameFileRepository = gameFileRepository;
            _recycleBinProvider = recycleBinProvider;
            _diskProvider = diskProvider;
            _eventAggregator = eventAggregator;
            _logger = logger;
        }

        public PlatformRelease Get(int id) => _repository.Get(id);

        public List<PlatformRelease> Get(IEnumerable<int> ids) => _repository.Get(ids).ToList();

        public List<PlatformRelease> GetAll() => _repository.All().ToList();

        public List<PlatformRelease> GetByGameId(int gameId) => _repository.GetByGameId(gameId);

        public PlatformRelease Find(int gameId, string platformId, string edition) => _repository.Find(gameId, platformId, edition);

        public PlatformRelease Insert(PlatformRelease release) => _repository.Insert(release);

        public PlatformRelease Update(PlatformRelease release)
        {
            var updated = _repository.Update(release);
            _eventAggregator.PublishEvent(new PlatformReleaseUpdatedEvent(updated));

            return updated;
        }

        public void UpdateLastSearchTime(PlatformRelease release)
        {
            _repository.SetFields(release, r => r.LastSearchTime);
        }

        public void UpdateReleaseDates(List<PlatformRelease> releases)
        {
            if (releases.Empty())
            {
                return;
            }

            _repository.SetFields(releases, r => r.ReleaseDate, r => r.RegionalReleases);

            foreach (var release in _repository.Get(releases.Select(r => r.Id)))
            {
                _eventAggregator.PublishEvent(new PlatformReleaseUpdatedEvent(release));
            }
        }

        // Where each platform release's files live or will live: its own folder, else its root folder.
        public List<string> GetAllPaths()
        {
            return _repository.All()
                .Select(r => r.Path.IsNotNullOrWhiteSpace() ? r.Path : r.RootFolderPath)
                .Where(p => p.IsNotNullOrWhiteSpace())
                .Distinct()
                .ToList();
        }

        public List<PlatformRelease> Update(List<PlatformRelease> releases)
        {
            _repository.UpdateMany(releases);

            foreach (var release in releases)
            {
                _eventAggregator.PublishEvent(new PlatformReleaseUpdatedEvent(release));
            }

            return releases;
        }

        public void SetMonitored(IEnumerable<int> ids, bool monitored)
        {
            var idList = ids.ToList();

            _repository.SetMonitored(idList, monitored);

            foreach (var release in _repository.Get(idList))
            {
                _eventAggregator.PublishEvent(new PlatformReleaseUpdatedEvent(release));
            }
        }

        public void Delete(int id, bool deleteFiles)
        {
            var release = _repository.Get(id);
            var files = _gameFileRepository.GetByPlatformReleaseId(id);

            if (deleteFiles)
            {
                GameService.DeleteReleaseFiles(release, files, _recycleBinProvider, _diskProvider, _logger);
            }

            _gameFileRepository.DeleteMany(files);
            _repository.Delete(id);

            _logger.Info("Deleted platform release {0}", release);
            _eventAggregator.PublishEvent(new PlatformReleaseDeletedEvent(release, deleteFiles));
        }
    }
}
