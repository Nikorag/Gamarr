using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Games
{
    public interface IGameRepository : IBasicRepository<Game>
    {
        Game FindByMetadataId(string source, string metadataId);
        List<Game> FindByCleanTitle(string cleanTitle);
        Game FindByTitleSlug(string titleSlug);
    }

    public class GameRepository : BasicRepository<Game>, IGameRepository
    {
        public GameRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public Game FindByMetadataId(string source, string metadataId)
        {
            return Query(g => g.MetadataSource == source && g.MetadataId == metadataId).SingleOrDefault();
        }

        public List<Game> FindByCleanTitle(string cleanTitle)
        {
            return Query(g => g.CleanTitle == cleanTitle);
        }

        public Game FindByTitleSlug(string titleSlug)
        {
            return Query(g => g.TitleSlug == titleSlug).FirstOrDefault();
        }
    }
}
