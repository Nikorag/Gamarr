using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Games
{
    public interface IGameExternalIdRepository : IBasicRepository<GameExternalId>
    {
        List<GameExternalId> GetByGameId(int gameId);
        GameExternalId Find(string source, string externalId);
    }

    public class GameExternalIdRepository : BasicRepository<GameExternalId>, IGameExternalIdRepository
    {
        public GameExternalIdRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public List<GameExternalId> GetByGameId(int gameId)
        {
            return Query(e => e.GameId == gameId);
        }

        public GameExternalId Find(string source, string externalId)
        {
            return Query(e => e.Source == source && e.ExternalId == externalId).SingleOrDefault();
        }
    }
}
