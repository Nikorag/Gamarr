using System;
using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Games;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Qualities;

namespace NzbDrone.Core.History
{
    public interface IHistoryRepository : IBasicRepository<GameHistory>
    {
        GameHistory MostRecentForPlatformRelease(int platformReleaseId);
        List<GameHistory> FindByPlatformReleaseId(int platformReleaseId);
        GameHistory MostRecentForDownloadId(string downloadId);
        List<GameHistory> FindByDownloadId(string downloadId);
        List<GameHistory> FindGrabsWithoutDownloadId(string sourceTitle, DateTime since);
        List<GameHistory> GetByGame(int gameId, GameHistoryEventType? eventType);
        List<GameHistory> FindDownloadHistory(int platformReleaseId, QualityModel quality);
        void DeleteForGames(List<int> gameIds);
        void DeleteForPlatformReleases(List<int> platformReleaseIds);
        List<GameHistory> Since(DateTime date, GameHistoryEventType? eventType);
        PagingSpec<GameHistory> GetPaged(PagingSpec<GameHistory> pagingSpec, int[] languages, int[] qualities);
    }

    public class HistoryRepository : BasicRepository<GameHistory>, IHistoryRepository
    {
        public HistoryRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        private static string Table => TableMapping.Mapper.TableNameMapping(typeof(GameHistory));

        public GameHistory MostRecentForPlatformRelease(int platformReleaseId)
        {
            return Query(h => h.PlatformReleaseId == platformReleaseId).MaxBy(h => h.Date);
        }

        public List<GameHistory> FindByPlatformReleaseId(int platformReleaseId)
        {
            return Query(h => h.PlatformReleaseId == platformReleaseId).OrderByDescending(h => h.Date).ToList();
        }

        public GameHistory MostRecentForDownloadId(string downloadId)
        {
            return Query(h => h.DownloadId == downloadId).MaxBy(h => h.Date);
        }

        public List<GameHistory> FindByDownloadId(string downloadId)
        {
            return Query(h => h.DownloadId == downloadId);
        }

        public List<GameHistory> FindGrabsWithoutDownloadId(string sourceTitle, DateTime since)
        {
            return Query(h => h.EventType == GameHistoryEventType.Grabbed && h.DownloadId == null && h.SourceTitle == sourceTitle && h.Date >= since);
        }

        public List<GameHistory> GetByGame(int gameId, GameHistoryEventType? eventType)
        {
            var builder = JoinedBuilder().Where<GameHistory>(h => h.GameId == gameId);

            if (eventType.HasValue)
            {
                builder.Where<GameHistory>(h => h.EventType == eventType);
            }

            return PagedQuery(builder).OrderByDescending(h => h.Date).ToList();
        }

        public List<GameHistory> FindDownloadHistory(int platformReleaseId, QualityModel quality)
        {
            return Query(h =>
                h.PlatformReleaseId == platformReleaseId &&
                h.Quality == quality &&
                (h.EventType == GameHistoryEventType.Grabbed ||
                 h.EventType == GameHistoryEventType.DownloadFailed ||
                 h.EventType == GameHistoryEventType.DownloadFolderImported))
                .ToList();
        }

        public void DeleteForGames(List<int> gameIds)
        {
            Delete(c => gameIds.Contains(c.GameId));
        }

        public void DeleteForPlatformReleases(List<int> platformReleaseIds)
        {
            Delete(c => platformReleaseIds.Contains(c.PlatformReleaseId));
        }

        public List<GameHistory> Since(DateTime date, GameHistoryEventType? eventType)
        {
            var builder = JoinedBuilder().Where<GameHistory>(x => x.Date >= date);

            if (eventType.HasValue)
            {
                builder.Where<GameHistory>(h => h.EventType == eventType);
            }

            return PagedQuery(builder).OrderBy(h => h.Date).ToList();
        }

        public PagingSpec<GameHistory> GetPaged(PagingSpec<GameHistory> pagingSpec, int[] languages, int[] qualities)
        {
            pagingSpec.Records = GetPagedRecords(PagedBuilder(languages, qualities), pagingSpec, PagedQuery);

            var countTemplate = $"SELECT COUNT(*) FROM (SELECT /**select**/ FROM \"{Table}\" /**join**/ /**innerjoin**/ /**leftjoin**/ /**where**/ /**groupby**/ /**having**/) AS \"Inner\"";
            pagingSpec.TotalRecords = GetPagedRecordCount(PagedBuilder(languages, qualities).Select(typeof(GameHistory)), pagingSpec, countTemplate);

            return pagingSpec;
        }

        private SqlBuilder JoinedBuilder()
        {
            return Builder()
                .Join<GameHistory, Game>((h, g) => h.GameId == g.Id)
                .Join<GameHistory, PlatformRelease>((h, r) => h.PlatformReleaseId == r.Id);
        }

        private SqlBuilder PagedBuilder(int[] languages, int[] qualities)
        {
            var builder = JoinedBuilder();

            if (languages is { Length: > 0 })
            {
                builder.Where($"({BuildLanguageWhereClause(languages)})");
            }

            if (qualities is { Length: > 0 })
            {
                builder.Where($"({BuildQualityWhereClause(qualities)})");
            }

            return builder;
        }

        protected override IEnumerable<GameHistory> PagedQuery(SqlBuilder builder) =>
            _database.QueryJoined<GameHistory, Game, PlatformRelease>(builder, (history, game, platformRelease) =>
            {
                history.Game = game;
                history.PlatformRelease = platformRelease;
                return history;
            });

        private static string BuildLanguageWhereClause(int[] languages)
        {
            var clauses = new List<string>();

            foreach (var language in languages)
            {
                // Languages are stored as a JSON array; match the id wherever it sits in it.
                clauses.Add($"\"{Table}\".\"Languages\" LIKE '[% {language},%]'");
                clauses.Add($"\"{Table}\".\"Languages\" LIKE '[% {language}' || CHAR(13) || '%]'");
                clauses.Add($"\"{Table}\".\"Languages\" LIKE '[% {language}' || CHAR(10) || '%]'");
                clauses.Add($"\"{Table}\".\"Languages\" LIKE '[{language}]'");
            }

            return $"({string.Join(" OR ", clauses)})";
        }

        private static string BuildQualityWhereClause(int[] qualities)
        {
            var clauses = new List<string>();

            foreach (var quality in qualities)
            {
                clauses.Add($"\"{Table}\".\"Quality\" LIKE '%_quality_: {quality},%'");
            }

            return $"({string.Join(" OR ", clauses)})";
        }
    }
}
