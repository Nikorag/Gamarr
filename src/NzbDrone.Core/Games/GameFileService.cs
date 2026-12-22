using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.Games
{
    public interface IGameFileService
    {
        GameFile Get(int id);
        List<GameFile> GetByGameId(int gameId);
        List<GameFile> GetByPlatformReleaseId(int platformReleaseId);

        // Files of the component a release is for (base game, update or DLC).
        List<GameFile> GetComponentFiles(RemoteGame remoteGame);

        // Files a release would replace (or sit beside, if none) under the platform release's variant monitoring.
        // Only files of the same component compete.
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

        // The platform release's files of the component the release is: a DLC competes only with copies of
        // that DLC, an update only with the same version.
        public List<GameFile> GetComponentFiles(RemoteGame remoteGame)
        {
            return ComponentFiles(remoteGame);
        }

        private List<GameFile> ComponentFiles(RemoteGame remoteGame)
        {
            var files = _repository.GetByPlatformReleaseId(remoteGame.PlatformRelease.Id);
            var component = remoteGame.Component;

            return component == null ? files.Where(f => f.ComponentId == null).ToList() : files.Where(component.Holds).ToList();
        }

        public List<GameFile> GetCompetingFiles(RemoteGame remoteGame)
        {
            var files = ComponentFiles(remoteGame);

            return GameVariants.CompetingFiles(remoteGame.PlatformRelease, remoteGame.ParsedRelease, files);
        }
    }
}
