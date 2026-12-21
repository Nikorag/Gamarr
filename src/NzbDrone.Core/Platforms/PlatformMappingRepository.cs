using System.Linq;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Platforms
{
    public interface IPlatformMappingRepository : IBasicRepository<PlatformMapping>
    {
        PlatformMapping FindByPlatformId(string platformId);
    }

    public class PlatformMappingRepository : BasicRepository<PlatformMapping>, IPlatformMappingRepository
    {
        public PlatformMappingRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public PlatformMapping FindByPlatformId(string platformId)
        {
            return Query(m => m.PlatformId == platformId).SingleOrDefault();
        }
    }
}
