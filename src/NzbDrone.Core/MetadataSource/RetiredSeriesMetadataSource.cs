using System;
using System.Collections.Generic;
using NzbDrone.Core.Exceptions;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.MetadataSource
{
    // Gamarr does not manage TV series. The TV services still in the tree (removed with the
    // rest of the series code in phase 1C) need a series metadata provider to resolve, so this
    // one refuses every call without making a network request.
    public class RetiredSeriesMetadataSource : IProvideSeriesInfo, ISearchForNewSeries
    {
        private const string Message = "TV series metadata is not available in Gamarr";

        public Tuple<Series, List<Episode>> GetSeriesInfo(int tvdbSeriesId) => throw Retired();

        public List<Series> SearchForNewSeries(string title) => throw Retired();

        public List<Series> SearchForNewSeriesByImdbId(string imdbId) => throw Retired();

        public List<Series> SearchForNewSeriesByAniListId(int aniListId) => throw Retired();

        public List<Series> SearchForNewSeriesByTmdbId(int tmdbId) => throw Retired();

        public List<Series> SearchForNewSeriesByMyAnimeListId(int malId) => throw Retired();

        private static NzbDroneClientException Retired() => new(System.Net.HttpStatusCode.Gone, Message);
    }
}
