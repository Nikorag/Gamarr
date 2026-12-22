using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Download;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Indexers.Direct;
using NzbDrone.Core.Localization;
using NzbDrone.Core.ThingiProvider.Events;

namespace NzbDrone.Core.HealthCheck.Checks
{
    // A Direct download client only downloads for the indexer paired with it; one without an indexer does nothing.
    [CheckOn(typeof(ProviderAddedEvent<IIndexer>))]
    [CheckOn(typeof(ProviderUpdatedEvent<IIndexer>))]
    [CheckOn(typeof(ProviderDeletedEvent<IIndexer>))]
    [CheckOn(typeof(ProviderAddedEvent<IDownloadClient>))]
    [CheckOn(typeof(ProviderDeletedEvent<IDownloadClient>))]
    public class DirectPairingCheck : HealthCheckBase
    {
        private readonly IDownloadClientFactory _downloadClientFactory;
        private readonly IDirectPairingService _directPairingService;

        public DirectPairingCheck(IDownloadClientFactory downloadClientFactory,
                                  IDirectPairingService directPairingService,
                                  ILocalizationService localizationService)
            : base(localizationService)
        {
            _downloadClientFactory = downloadClientFactory;
            _directPairingService = directPairingService;
        }

        public override HealthCheck Check()
        {
            var unpaired = _downloadClientFactory.All()
                .Where(c => _directPairingService.IsDirectClient(c) && _directPairingService.PairedIndexer(c.Id) == null)
                .ToList();

            if (unpaired.Any())
            {
                return new HealthCheck(GetType(),
                    HealthCheckResult.Warning,
                    _localizationService.GetLocalizedString("DirectClientUnpairedHealthCheckMessage", new Dictionary<string, object>
                    {
                        { "downloadClientNames", string.Join(", ", unpaired.Select(c => c.Name)) }
                    }),
                    "#direct-download-client-not-paired");
            }

            return new HealthCheck(GetType());
        }
    }
}
