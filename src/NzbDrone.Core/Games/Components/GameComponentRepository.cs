using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Games.Components
{
    public interface IGameComponentRepository : IBasicRepository<GameComponent>
    {
        List<GameComponent> GetByGameId(int gameId);
        List<GameComponent> GetByPlatformReleaseId(int platformReleaseId);
        HashSet<int> GetNonBaseIds();
    }

    public class GameComponentRepository : BasicRepository<GameComponent>, IGameComponentRepository
    {
        public GameComponentRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public List<GameComponent> GetByGameId(int gameId)
        {
            return Query(c => c.GameId == gameId);
        }

        public List<GameComponent> GetByPlatformReleaseId(int platformReleaseId)
        {
            return Query(c => c.PlatformReleaseId == platformReleaseId);
        }

        public HashSet<int> GetNonBaseIds()
        {
            return Query(c => c.Type != GameComponentType.Base).Select(c => c.Id).ToHashSet();
        }
    }
}
