using System;
using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Games
{
    public interface IGameService
    {
        Game GetGame(int id);
        List<Game> GetGames(IEnumerable<int> ids);
        List<Game> GetAllGames();
        Game FindByMetadataId(string source, string metadataId);
        Game FindByExternalId(string source, string externalId);
        Game FindByTitleSlug(string titleSlug);
        bool TitleSlugInUse(string titleSlug, int exceptGameId = 0);
        Game InsertGame(Game game);
        Game UpdateGame(Game game);

        // Writes only the metadata columns (GameMetadataApplier.Fields) and returns the game as stored, so changes
        // the user made to other settings meanwhile are kept.
        Game UpdateGameMetadata(Game game);
        void DeleteGame(int id, bool deleteFiles);
    }

    public class GameService : IGameService
    {
        private readonly IGameRepository _gameRepository;
        private readonly IGameExternalIdRepository _externalIdRepository;
        private readonly IPlatformReleaseRepository _platformReleaseRepository;
        private readonly IGameFileRepository _gameFileRepository;
        private readonly IRecycleBinProvider _recycleBinProvider;
        private readonly IDiskProvider _diskProvider;
        private readonly IEventAggregator _eventAggregator;
        private readonly Logger _logger;

        public GameService(IGameRepository gameRepository,
                           IGameExternalIdRepository externalIdRepository,
                           IPlatformReleaseRepository platformReleaseRepository,
                           IGameFileRepository gameFileRepository,
                           IRecycleBinProvider recycleBinProvider,
                           IDiskProvider diskProvider,
                           IEventAggregator eventAggregator,
                           Logger logger)
        {
            _gameRepository = gameRepository;
            _externalIdRepository = externalIdRepository;
            _platformReleaseRepository = platformReleaseRepository;
            _gameFileRepository = gameFileRepository;
            _recycleBinProvider = recycleBinProvider;
            _diskProvider = diskProvider;
            _eventAggregator = eventAggregator;
            _logger = logger;
        }

        public Game GetGame(int id) => _gameRepository.Get(id);

        public List<Game> GetGames(IEnumerable<int> ids) => _gameRepository.Get(ids).ToList();

        public List<Game> GetAllGames() => _gameRepository.All().ToList();

        public Game FindByMetadataId(string source, string metadataId) => _gameRepository.FindByMetadataId(source, metadataId);

        public Game FindByExternalId(string source, string externalId)
        {
            var link = _externalIdRepository.Find(source, externalId);

            return link == null ? FindByMetadataId(source, externalId) : _gameRepository.Find(link.GameId);
        }

        public Game FindByTitleSlug(string titleSlug) => _gameRepository.FindByTitleSlug(titleSlug);

        public bool TitleSlugInUse(string titleSlug, int exceptGameId = 0)
        {
            var existing = _gameRepository.FindByTitleSlug(titleSlug);

            return existing != null && existing.Id != exceptGameId;
        }

        public Game InsertGame(Game game)
        {
            return _gameRepository.Insert(game);
        }

        public Game UpdateGame(Game game)
        {
            game.CleanTitle = GameTitleNormalizer.Clean(game.Title);
            game.SortTitle = GameTitleNormalizer.SortTitle(game.Title);

            var updated = _gameRepository.Update(game);
            _eventAggregator.PublishEvent(new GameUpdatedEvent(updated));

            return updated;
        }

        public Game UpdateGameMetadata(Game game)
        {
            _gameRepository.SetFields(game, GameMetadataApplier.Fields);

            var updated = _gameRepository.Get(game.Id);
            _eventAggregator.PublishEvent(new GameUpdatedEvent(updated));

            return updated;
        }

        public void DeleteGame(int id, bool deleteFiles)
        {
            var game = _gameRepository.Get(id);
            var releases = _platformReleaseRepository.GetByGameId(id);

            if (deleteFiles)
            {
                foreach (var release in releases)
                {
                    DeleteReleaseFiles(release, _gameFileRepository.GetByPlatformReleaseId(release.Id), _recycleBinProvider, _diskProvider, _logger);
                }
            }

            _gameFileRepository.DeleteMany(_gameFileRepository.GetByGameId(id));
            _platformReleaseRepository.DeleteMany(releases);
            _externalIdRepository.DeleteMany(_externalIdRepository.GetByGameId(id));
            _gameRepository.Delete(id);

            _logger.Info("Deleted game {0}", game);
            _eventAggregator.PublishEvent(new GameDeletedEvent(game, deleteFiles));
        }

        // Shared with PlatformReleaseService: send a release's files to the recycle bin. The release folder
        // goes as a whole only when it holds nothing but this release's files: loose ROMs share their
        // platform folder with every other game on the platform, which must never be touched.
        internal static void DeleteReleaseFiles(PlatformRelease release, List<GameFile> files, IRecycleBinProvider recycleBin, IDiskProvider diskProvider, Logger logger)
        {
            if (release.Path.IsNullOrWhiteSpace())
            {
                return;
            }

            var partPaths = files.SelectMany(f => f.Parts.Select(p => System.IO.Path.GetFullPath(System.IO.Path.Combine(release.Path, p.RelativePath))))
                                 .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (diskProvider.FolderExists(release.Path))
            {
                var folderFiles = diskProvider.GetFiles(release.Path, true).Select(System.IO.Path.GetFullPath).ToList();

                if (folderFiles.All(partPaths.Contains))
                {
                    logger.Info("Deleting folder {0}", release.Path);
                    recycleBin.DeleteFolder(release.Path);
                    return;
                }
            }

            foreach (var part in partPaths)
            {
                if (diskProvider.FileExists(part))
                {
                    logger.Info("Deleting file {0}", part);
                    recycleBin.DeleteFile(part);
                }
            }
        }
    }
}
