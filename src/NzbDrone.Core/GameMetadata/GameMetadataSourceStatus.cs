using NLog;
using NzbDrone.Common.EnvironmentInfo;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.ThingiProvider.Status;

namespace NzbDrone.Core.GameMetadata
{
    public class GameMetadataSourceStatus : ProviderStatusBase
    {
    }

    public interface IGameMetadataSourceStatusRepository : IProviderStatusRepository<GameMetadataSourceStatus>
    {
    }

    public class GameMetadataSourceStatusRepository : ProviderStatusRepository<GameMetadataSourceStatus>, IGameMetadataSourceStatusRepository
    {
        public GameMetadataSourceStatusRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }
    }

    public interface IGameMetadataSourceStatusService : IProviderStatusServiceBase<GameMetadataSourceStatus>
    {
    }

    public class GameMetadataSourceStatusService : ProviderStatusServiceBase<IGameMetadataSource, GameMetadataSourceStatus>, IGameMetadataSourceStatusService
    {
        public GameMetadataSourceStatusService(IGameMetadataSourceStatusRepository providerStatusRepository, IEventAggregator eventAggregator, IRuntimeInfo runtimeInfo, Logger logger)
            : base(providerStatusRepository, eventAggregator, runtimeInfo, logger)
        {
        }
    }
}
