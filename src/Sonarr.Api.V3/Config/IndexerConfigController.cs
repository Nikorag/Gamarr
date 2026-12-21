using FluentValidation;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.IndexerSearch;
using Sonarr.Http;
using Sonarr.Http.Validation;

namespace Sonarr.Api.V3.Config
{
    [V3ApiController("config/indexer")]
    public class IndexerConfigController : ConfigController<IndexerConfigResource>
    {
        public IndexerConfigController(IConfigService configService)
            : base(configService)
        {
            SharedValidator.RuleFor(c => c.MinimumAge)
                           .GreaterThanOrEqualTo(0);

            SharedValidator.RuleFor(c => c.Retention)
                           .GreaterThanOrEqualTo(0);

            SharedValidator.RuleFor(c => c.RssSyncInterval)
                           .IsValidRssSyncInterval();

            // Below 50 the matcher is guessing; the spec forbids grabbing low-confidence matches.
            SharedValidator.RuleFor(c => c.MatchConfidenceThreshold)
                           .InclusiveBetween(50, 100);

            SharedValidator.RuleFor(c => c.SearchQueryTemplates)
                           .NotEmpty()
                           .Must(t => SearchQueryBuilder.UnknownTokens(t).Count == 0)
                           .WithMessage(c => $"Unknown token(s): {string.Join(", ", SearchQueryBuilder.UnknownTokens(c.SearchQueryTemplates))}");

            SharedValidator.RuleFor(c => c.ScheduledSearchInterval)
                           .InclusiveBetween(0, 720);
        }

        protected override IndexerConfigResource ToResource(IConfigService model)
        {
            return IndexerConfigResourceMapper.ToResource(model);
        }
    }
}
