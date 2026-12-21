using NzbDrone.Core.Configuration;
using NzbDrone.Core.IndexerSearch;
using Sonarr.Http.REST;

namespace Sonarr.Api.V3.Config
{
    public class IndexerConfigResource : RestResource
    {
        public int MinimumAge { get; set; }
        public int Retention { get; set; }
        public int MaximumSize { get; set; }
        public int RssSyncInterval { get; set; }

        // Matches below this confidence (0-100) are never grabbed or imported without a person.
        public int MatchConfidenceThreshold { get; set; }

        // One search query per line, built from the tokens in SearchQueryTemplateTokens.
        public string SearchQueryTemplates { get; set; }
        public string[] SearchQueryTemplateTokens { get; set; }

        // Hours between scheduled searches for missing and cutoff-unmet games; 0 turns them off.
        public int ScheduledSearchInterval { get; set; }
    }

    public static class IndexerConfigResourceMapper
    {
        public static IndexerConfigResource ToResource(IConfigService model)
        {
            return new IndexerConfigResource
            {
                MinimumAge = model.MinimumAge,
                Retention = model.Retention,
                MaximumSize = model.MaximumSize,
                RssSyncInterval = model.RssSyncInterval,
                MatchConfidenceThreshold = model.MatchConfidenceThreshold,
                SearchQueryTemplates = model.SearchQueryTemplates,
                SearchQueryTemplateTokens = SearchQueryBuilder.Tokens,
                ScheduledSearchInterval = model.ScheduledSearchInterval
            };
        }
    }
}
