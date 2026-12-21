using System;
using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.ThingiProvider;

namespace NzbDrone.Core.GameMetadata
{
    public interface IGameMetadataSourceFactory : IProviderFactory<IGameMetadataSource, GameMetadataSourceDefinition>
    {
        // Enabled for search, not in back-off, ordered by priority.
        List<IGameMetadataSource> SearchEnabled();
        List<IGameMetadataSource> RefreshEnabled();

        // Enabled for search, including sources that are backing off after failures.
        List<IGameMetadataSource> SearchConfigured();
    }

    public class GameMetadataSourceFactory : ProviderFactory<IGameMetadataSource, GameMetadataSourceDefinition>, IGameMetadataSourceFactory
    {
        private readonly IGameMetadataSourceStatusService _statusService;
        private readonly Logger _logger;

        public GameMetadataSourceFactory(IGameMetadataSourceStatusService statusService,
                                         IGameMetadataSourceRepository providerRepository,
                                         IEnumerable<IGameMetadataSource> providers,
                                         IServiceProvider container,
                                         IEventAggregator eventAggregator,
                                         Logger logger)
            : base(providerRepository, providers, container, eventAggregator, logger)
        {
            _statusService = statusService;
            _logger = logger;
        }

        protected override List<GameMetadataSourceDefinition> Active()
        {
            return base.Active().Where(c => c.Enable).ToList();
        }

        public override void SetProviderCharacteristics(IGameMetadataSource provider, GameMetadataSourceDefinition definition)
        {
            base.SetProviderCharacteristics(provider, definition);

            definition.SupportsSearch = provider.SupportsSearch;
        }

        public List<IGameMetadataSource> SearchEnabled()
        {
            return Available(d => d.EnableSearch && d.SupportsSearch);
        }

        public List<IGameMetadataSource> RefreshEnabled()
        {
            return Available(d => d.EnableRefresh);
        }

        public List<IGameMetadataSource> SearchConfigured()
        {
            return GetAvailableProviders()
                .Where(p => ((GameMetadataSourceDefinition)p.Definition).EnableSearch && p.SupportsSearch)
                .ToList();
        }

        private List<IGameMetadataSource> Available(Func<GameMetadataSourceDefinition, bool> predicate)
        {
            var blocked = _statusService.GetBlockedProviders().ToDictionary(s => s.ProviderId);

            return GetAvailableProviders()
                .Where(p => predicate((GameMetadataSourceDefinition)p.Definition))
                .Where(p =>
                {
                    if (blocked.TryGetValue(p.Definition.Id, out var status))
                    {
                        _logger.Debug("Temporarily ignoring metadata source {0} till {1} due to recent failures.", p.Definition.Name, status.DisabledTill.Value.ToLocalTime());
                        return false;
                    }

                    return true;
                })
                .OrderBy(p => ((GameMetadataSourceDefinition)p.Definition).Priority)
                .ThenBy(p => p.Definition.Id)
                .ToList();
        }
    }
}
