using System.Collections.Generic;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Games;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Blocklisting
{
    public interface IBlocklistRepository : IBasicRepository<Blocklist>
    {
        List<Blocklist> BlocklistedByTitle(int platformReleaseId, string sourceTitle);
        List<Blocklist> BlocklistedByTorrentInfoHash(int platformReleaseId, string torrentInfoHash);
        void DeleteForGameIds(List<int> gameIds);
        void DeleteForPlatformReleaseIds(List<int> platformReleaseIds);
    }

    public class BlocklistRepository : BasicRepository<Blocklist>, IBlocklistRepository
    {
        public BlocklistRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public List<Blocklist> BlocklistedByTitle(int platformReleaseId, string sourceTitle)
        {
            return Query(e => e.PlatformReleaseId == platformReleaseId && e.SourceTitle.Contains(sourceTitle));
        }

        public List<Blocklist> BlocklistedByTorrentInfoHash(int platformReleaseId, string torrentInfoHash)
        {
            return Query(e => e.PlatformReleaseId == platformReleaseId && e.TorrentInfoHash.Contains(torrentInfoHash));
        }

        public void DeleteForGameIds(List<int> gameIds)
        {
            Delete(x => gameIds.Contains(x.GameId));
        }

        public void DeleteForPlatformReleaseIds(List<int> platformReleaseIds)
        {
            Delete(x => platformReleaseIds.Contains(x.PlatformReleaseId));
        }

        public override PagingSpec<Blocklist> GetPaged(PagingSpec<Blocklist> pagingSpec)
        {
            pagingSpec.Records = GetPagedRecords(PagedBuilder(), pagingSpec, PagedQuery);

            var countTemplate = $"SELECT COUNT(*) FROM (SELECT /**select**/ FROM \"{TableMapping.Mapper.TableNameMapping(typeof(Blocklist))}\" /**join**/ /**innerjoin**/ /**leftjoin**/ /**where**/ /**groupby**/ /**having**/) AS \"Inner\"";
            pagingSpec.TotalRecords = GetPagedRecordCount(PagedBuilder().Select(typeof(Blocklist)), pagingSpec, countTemplate);

            return pagingSpec;
        }

        protected override SqlBuilder PagedBuilder()
        {
            var builder = Builder()
                .Join<Blocklist, Game>((b, g) => b.GameId == g.Id)
                .Join<Blocklist, PlatformRelease>((b, r) => b.PlatformReleaseId == r.Id);

            return builder;
        }

        protected override IEnumerable<Blocklist> PagedQuery(SqlBuilder builder) =>
            _database.QueryJoined<Blocklist, Game, PlatformRelease>(builder, (blocklist, game, platformRelease) =>
            {
                blocklist.Game = game;
                blocklist.PlatformRelease = platformRelease;
                return blocklist;
            });
    }
}
