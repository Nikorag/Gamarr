using System;
using System.Collections.Generic;
using System.Linq;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Http;
using NzbDrone.Core.IndexerSearch.Definitions;
using NzbDrone.Core.ThingiProvider;

namespace NzbDrone.Core.Indexers.Newznab
{
    // Builds Newznab/Torznab API requests. Games are searched with the generic text search (t=search&q=...)
    // because the Newznab spec has no game-specific search type with useful parameters.
    public class NewznabRequestGenerator : IIndexerRequestGenerator
    {
        private readonly INewznabCapabilitiesProvider _capabilitiesProvider;

        public ProviderDefinition Definition { get; set; }
        public int MaxPages { get; set; }
        public int PageSize { get; set; }
        public NewznabSettings Settings { get; set; }

        public NewznabRequestGenerator(INewznabCapabilitiesProvider capabilitiesProvider)
        {
            _capabilitiesProvider = capabilitiesProvider;

            MaxPages = 30;
            PageSize = 100;
        }

        private bool SupportsSearch
        {
            get
            {
                var capabilities = _capabilitiesProvider.GetCapabilities(Settings);

                return capabilities.SupportedSearchParameters != null &&
                       capabilities.SupportedSearchParameters.Contains("q");
            }
        }

        public virtual IndexerPageableRequestChain GetRecentRequests()
        {
            var pageableRequests = new IndexerPageableRequestChain();

            pageableRequests.Add(GetPagedRequests(MaxPages, Settings.Categories, ""));

            return pageableRequests;
        }

        public virtual IndexerPageableRequestChain GetSearchRequests(GameSearchCriteria searchCriteria)
        {
            var pageableRequests = new IndexerPageableRequestChain();

            if (!SupportsSearch)
            {
                return pageableRequests;
            }

            var categories = SearchCategories(searchCriteria.Categories);

            // Every query runs: a bare title finds releases that omit the platform, a title plus platform finds
            // releases on indexers whose categories are too broad to narrow by. Results are de-duplicated later.
            foreach (var query in searchCriteria.Queries)
            {
                pageableRequests.Add(GetPagedRequests(MaxPages, categories, $"&q={NewsnabifyTitle(query)}"));
            }

            return pageableRequests;
        }

        // Narrows the search to the platform's own categories (e.g. 1010 for Nintendo DS) when this indexer
        // offers them and they fall within the categories configured for it; otherwise searches the configured ones.
        internal List<int> SearchCategories(IEnumerable<int> platformCategories)
        {
            var configured = Settings.Categories.ToList();

            if (platformCategories == null)
            {
                return configured;
            }

            var offered = OfferedCategories();

            var narrowed = platformCategories
                .Where(c => configured.Contains(c) || configured.Contains(c / 1000 * 1000))
                .Where(c => offered == null || offered.Contains(c))
                .Distinct()
                .ToList();

            return narrowed.Any() ? narrowed : configured;
        }

        private HashSet<int> OfferedCategories()
        {
            var categories = _capabilitiesProvider.GetCapabilities(Settings).Categories;

            if (categories == null || categories.Empty())
            {
                return null;
            }

            var offered = new HashSet<int>();

            foreach (var category in categories)
            {
                offered.Add(category.Id);
                category.Subcategories?.ForEach(s => offered.Add(s.Id));
            }

            return offered;
        }

        private IEnumerable<IndexerRequest> GetPagedRequests(int maxPages, IEnumerable<int> categories, string parameters)
        {
            if (categories.Empty())
            {
                yield break;
            }

            var categoriesQuery = string.Join(",", categories.Distinct());

            var baseUrl =
                $"{Settings.BaseUrl.TrimEnd('/')}{Settings.ApiPath.TrimEnd('/')}?t=search&cat={categoriesQuery}&extended=1{Settings.AdditionalParameters}";

            if (Settings.ApiKey.IsNotNullOrWhiteSpace())
            {
                baseUrl += "&apikey=" + Settings.ApiKey;
            }

            if (PageSize == 0)
            {
                yield return new IndexerRequest($"{baseUrl}{parameters}", HttpAccept.Rss);
            }
            else
            {
                for (var page = 0; page < maxPages; page++)
                {
                    yield return new IndexerRequest($"{baseUrl}&offset={page * PageSize}&limit={PageSize}{parameters}", HttpAccept.Rss);
                }
            }
        }

        private static string NewsnabifyTitle(string title)
        {
            title = title.Replace("+", " ");
            return Uri.EscapeDataString(title);
        }
    }
}
