using NzbDrone.Core.Datastore;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.ThingiProvider;

namespace NzbDrone.Core.GameMetadata
{
    public interface IGameMetadataSourceRepository : IProviderRepository<GameMetadataSourceDefinition>
    {
    }

    public class GameMetadataSourceRepository : ProviderRepository<GameMetadataSourceDefinition>, IGameMetadataSourceRepository
    {
        public GameMetadataSourceRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }
    }
}
