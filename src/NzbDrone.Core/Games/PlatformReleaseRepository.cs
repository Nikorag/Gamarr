using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Games
{
    public interface IPlatformReleaseRepository : IBasicRepository<PlatformRelease>
    {
        List<PlatformRelease> GetByGameId(int gameId);
        List<PlatformRelease> GetByPlatform(string platformId);
        PlatformRelease Find(int gameId, string platformId, string edition);
        List<PlatformRelease> GetMonitored();
        void SetMonitored(IEnumerable<int> ids, bool monitored);
        void SetStatus(int id, GameStatus status);
    }

    public class PlatformReleaseRepository : BasicRepository<PlatformRelease>, IPlatformReleaseRepository
    {
        public PlatformReleaseRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public List<PlatformRelease> GetByGameId(int gameId)
        {
            return Query(r => r.GameId == gameId);
        }

        public List<PlatformRelease> GetByPlatform(string platformId)
        {
            return Query(r => r.PlatformId == platformId);
        }

        public PlatformRelease Find(int gameId, string platformId, string edition)
        {
            // Edition is compared in memory so null and empty are treated alike.
            return Query(r => r.GameId == gameId && r.PlatformId == platformId)
                .FirstOrDefault(r => (r.Edition ?? string.Empty) == (edition ?? string.Empty));
        }

        public List<PlatformRelease> GetMonitored()
        {
            return Query(r => r.Monitored == true);
        }

        public void SetMonitored(IEnumerable<int> ids, bool monitored)
        {
            var releases = ids.Select(id => new PlatformRelease { Id = id, Monitored = monitored }).ToList();

            SetFields(releases, r => r.Monitored);
        }

        public void SetStatus(int id, GameStatus status)
        {
            SetFields(new PlatformRelease { Id = id, Status = status }, r => r.Status);
        }
    }
}
