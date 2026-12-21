using System.Collections.Generic;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.Games
{
    public interface IGameFileService
    {
        GameFile Get(int id);
        List<GameFile> GetByGameId(int gameId);
        List<GameFile> GetByPlatformReleaseId(int platformReleaseId);

        // Files a release would replace (or sit beside, if none) under the platform release's variant monitoring.
        List<GameFile> GetCompetingFiles(RemoteGame remoteGame);
    }

    public class GameFileService : IGameFileService
    {
        private readonly IGameFileRepository _repository;

        public GameFileService(IGameFileRepository repository)
        {
            _repository = repository;
        }

        public GameFile Get(int id)
        {
            return _repository.Get(id);
        }

        public List<GameFile> GetByGameId(int gameId)
        {
            return _repository.GetByGameId(gameId);
        }

        public List<GameFile> GetByPlatformReleaseId(int platformReleaseId)
        {
            return _repository.GetByPlatformReleaseId(platformReleaseId);
        }

        public List<GameFile> GetCompetingFiles(RemoteGame remoteGame)
        {
            var files = _repository.GetByPlatformReleaseId(remoteGame.PlatformRelease.Id);

            return GameVariants.CompetingFiles(remoteGame.PlatformRelease, remoteGame.ParsedRelease, files);
        }
    }
}
