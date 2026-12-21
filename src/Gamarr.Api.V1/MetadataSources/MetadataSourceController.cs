using FluentValidation;
using NzbDrone.Core.GameMetadata;
using NzbDrone.SignalR;
using Sonarr.Api.V3;
using Sonarr.Http;

namespace Gamarr.Api.V1.MetadataSources
{
    [V1ApiController("metadatasource")]
    public class MetadataSourceController : ProviderControllerBase<MetadataSourceResource, MetadataSourceBulkResource, IGameMetadataSource, GameMetadataSourceDefinition>
    {
        public static readonly MetadataSourceResourceMapper ResourceMapper = new();
        public static readonly MetadataSourceBulkResourceMapper BulkResourceMapper = new();

        public MetadataSourceController(IBroadcastSignalRMessage signalRBroadcaster, IGameMetadataSourceFactory factory)
            : base(signalRBroadcaster, factory, "metadatasource", ResourceMapper, BulkResourceMapper)
        {
            SharedValidator.RuleFor(c => c.Priority).InclusiveBetween(1, 50);
        }
    }
}
