using System.Collections.Generic;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Games
{
    public interface IGameFileRepository : IBasicRepository<GameFile>
    {
        List<GameFile> GetByGameId(int gameId);
        List<GameFile> GetByPlatformReleaseId(int platformReleaseId);
    }

    public class GameFileRepository : BasicRepository<GameFile>, IGameFileRepository
    {
        public GameFileRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public List<GameFile> GetByGameId(int gameId)
        {
            return Query(f => f.GameId == gameId);
        }

        public List<GameFile> GetByPlatformReleaseId(int platformReleaseId)
        {
            return Query(f => f.PlatformReleaseId == platformReleaseId);
        }
    }
}
