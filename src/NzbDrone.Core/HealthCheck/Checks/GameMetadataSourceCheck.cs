using NzbDrone.Common.Extensions;
using NzbDrone.Core.GameMetadata;
using NzbDrone.Core.Localization;
using NzbDrone.Core.ThingiProvider.Events;

namespace NzbDrone.Core.HealthCheck.Checks
{
    [CheckOn(typeof(ProviderAddedEvent<IGameMetadataSource>))]
    [CheckOn(typeof(ProviderUpdatedEvent<IGameMetadataSource>))]
    [CheckOn(typeof(ProviderDeletedEvent<IGameMetadataSource>))]
    [CheckOn(typeof(ProviderStatusChangedEvent<IGameMetadataSource>))]
    public class GameMetadataSourceCheck : HealthCheckBase
    {
        private readonly IGameMetadataSourceFactory _sourceFactory;

        public GameMetadataSourceCheck(IGameMetadataSourceFactory sourceFactory, ILocalizationService localizationService)
            : base(localizationService)
        {
            _sourceFactory = sourceFactory;
        }

        public override HealthCheck Check()
        {
            if (_sourceFactory.SearchConfigured().Empty())
            {
                return new HealthCheck(GetType(), HealthCheckResult.Error, _localizationService.GetLocalizedString("GameMetadataSourceNoSourcesEnabledHealthCheckMessage"), "#no-metadata-sources-available-with-search-enabled");
            }

            if (_sourceFactory.SearchEnabled().Empty())
            {
                return new HealthCheck(GetType(), HealthCheckResult.Warning, _localizationService.GetLocalizedString("GameMetadataSourceNoSourcesAvailableHealthCheckMessage"), "#metadata-sources-are-unavailable-due-to-failures");
            }

            return new HealthCheck(GetType());
        }
    }
}
