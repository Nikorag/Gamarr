using FluentValidation;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Indexers.Direct;
using NzbDrone.Core.Validation;
using NzbDrone.SignalR;
using Sonarr.Http;

namespace Sonarr.Api.V3.Indexers
{
    [V3ApiController]
    public class IndexerController : ProviderControllerBase<IndexerResource, IndexerBulkResource, IIndexer, IndexerDefinition>
    {
        public static readonly IndexerResourceMapper ResourceMapper = new();
        public static readonly IndexerBulkResourceMapper BulkResourceMapper = new();

        public IndexerController(IBroadcastSignalRMessage signalRBroadcaster,
            IndexerFactory indexerFactory,
            DownloadClientExistsValidator downloadClientExistsValidator,
            IDirectPairingService directPairingService)
            : base(signalRBroadcaster, indexerFactory, "indexer", ResourceMapper, BulkResourceMapper)
        {
            SharedValidator.RuleFor(c => c.Priority).InclusiveBetween(1, 50);
            SharedValidator.RuleFor(c => c.SeasonSearchMaximumSingleEpisodeAge).GreaterThanOrEqualTo(0);
            SharedValidator.RuleFor(c => c.DownloadClientId).SetValidator(downloadClientExistsValidator);

            // Direct indexers and Direct download clients only work as pairs.
            SharedValidator.RuleFor(c => c.DownloadClientId).Custom((downloadClientId, context) =>
            {
                var resource = (IndexerResource)context.InstanceToValidate;
                var problem = directPairingService.PairingProblem(new IndexerDefinition
                {
                    Id = resource.Id,
                    Implementation = resource.Implementation,
                    DownloadClientId = downloadClientId
                });

                if (problem != null)
                {
                    context.AddFailure(nameof(IndexerResource.DownloadClientId), problem);
                }
            });
        }
    }
}
