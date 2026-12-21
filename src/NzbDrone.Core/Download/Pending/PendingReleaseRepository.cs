using System.Collections.Generic;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Games;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Download.Pending
{
    public interface IPendingReleaseRepository : IBasicRepository<PendingRelease>
    {
        void DeleteByGameIds(List<int> gameIds);
        void DeleteByPlatformReleaseIds(List<int> platformReleaseIds);
        List<PendingRelease> AllByPlatformReleaseId(int platformReleaseId);
        List<PendingRelease> WithoutFallback();
    }

    public class PendingReleaseRepository : BasicRepository<PendingRelease>, IPendingReleaseRepository
    {
        public PendingReleaseRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public void DeleteByGameIds(List<int> gameIds)
        {
            Delete(r => gameIds.Contains(r.GameId));
        }

        public void DeleteByPlatformReleaseIds(List<int> platformReleaseIds)
        {
            Delete(r => platformReleaseIds.Contains(r.PlatformReleaseId));
        }

        public List<PendingRelease> AllByPlatformReleaseId(int platformReleaseId)
        {
            return Query(p => p.PlatformReleaseId == platformReleaseId);
        }

        public List<PendingRelease> WithoutFallback()
        {
            var builder = Builder()
                .InnerJoin<PendingRelease, PlatformRelease>((p, r) => p.PlatformReleaseId == r.Id)
                .Where<PendingRelease>(p => p.Reason != PendingReleaseReason.Fallback);

            return Query(builder);
        }
    }
}
