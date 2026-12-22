using System.Collections.Generic;
using System.Linq;
using System.Net;
using NLog;
using NzbDrone.Core.Download;
using NzbDrone.Core.Download.Clients.Direct;
using NzbDrone.Core.Exceptions;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.ThingiProvider.Events;

namespace NzbDrone.Core.Indexers.Direct
{
    // Direct indexers and Direct download clients work in pairs. Each Direct indexer names one Direct download
    // client (IndexerDefinition.DownloadClientId), no other indexer may use that client, and the pair can't be
    // left half-deleted:
    // - a paired client can't be deleted on its own; deleting its indexer deletes it too;
    // - releases from a Direct indexer only ever go to its own client, and a Direct client takes nothing else.
    public interface IDirectPairingService
    {
        bool IsDirectIndexer(IndexerDefinition indexer);
        bool IsDirectClient(DownloadClientDefinition client);

        // Why this indexer's pairing is not allowed, or null when it is.
        string PairingProblem(IndexerDefinition indexer);

        // The indexer a Direct client is paired with, or null.
        IndexerDefinition PairedIndexer(int downloadClientId);

        void EnsureClientCanBeDeleted(IEnumerable<int> downloadClientIds);
        List<DownloadClientDefinition> PairedClients(IEnumerable<int> indexerIds);
        void DeletePairedClients(IEnumerable<DownloadClientDefinition> clients);

        // Throws when a release can't be sent to this client.
        void EnsureCanDownload(ReleaseInfo release, IDownloadClient client);
    }

    public class DirectPairingService : IDirectPairingService
    {
        private static readonly HashSet<string> DirectIndexers = new() { nameof(DirectIndexer) };
        private static readonly HashSet<string> DirectClients = new() { nameof(DirectDownload) };

        private readonly IIndexerRepository _indexerRepository;
        private readonly IDownloadClientRepository _downloadClientRepository;
        private readonly IEventAggregator _eventAggregator;
        private readonly Logger _logger;

        public DirectPairingService(IIndexerRepository indexerRepository,
                                    IDownloadClientRepository downloadClientRepository,
                                    IEventAggregator eventAggregator,
                                    Logger logger)
        {
            _indexerRepository = indexerRepository;
            _downloadClientRepository = downloadClientRepository;
            _eventAggregator = eventAggregator;
            _logger = logger;
        }

        public bool IsDirectIndexer(IndexerDefinition indexer) => indexer != null && DirectIndexers.Contains(indexer.Implementation);
        public bool IsDirectClient(DownloadClientDefinition client) => client != null && DirectClients.Contains(client.Implementation);

        public string PairingProblem(IndexerDefinition indexer)
        {
            var client = indexer.DownloadClientId > 0 ? _downloadClientRepository.All().SingleOrDefault(c => c.Id == indexer.DownloadClientId) : null;

            if (!IsDirectIndexer(indexer))
            {
                return IsDirectClient(client) ? $"{client.Name} is a Direct download client; only a Direct indexer can use it" : null;
            }

            if (client == null)
            {
                return "Choose the Direct download client this indexer downloads with";
            }

            if (!IsDirectClient(client))
            {
                return $"{client.Name} is not a Direct download client";
            }

            var other = _indexerRepository.All().FirstOrDefault(i => i.Id != indexer.Id && i.DownloadClientId == client.Id && IsDirectIndexer(i));

            return other == null ? null : $"{client.Name} is already paired with {other.Name}";
        }

        public IndexerDefinition PairedIndexer(int downloadClientId)
        {
            return _indexerRepository.All().FirstOrDefault(i => i.DownloadClientId == downloadClientId && IsDirectIndexer(i));
        }

        public void EnsureClientCanBeDeleted(IEnumerable<int> downloadClientIds)
        {
            foreach (var id in downloadClientIds)
            {
                var indexer = PairedIndexer(id);

                if (indexer != null)
                {
                    throw new NzbDroneClientException(HttpStatusCode.BadRequest, "This download client is paired with the indexer {0}. Delete the indexer to delete both", indexer.Name);
                }
            }
        }

        public List<DownloadClientDefinition> PairedClients(IEnumerable<int> indexerIds)
        {
            var ids = indexerIds.ToHashSet();
            var clientIds = _indexerRepository.All()
                .Where(i => ids.Contains(i.Id) && IsDirectIndexer(i) && i.DownloadClientId > 0)
                .Select(i => i.DownloadClientId)
                .ToHashSet();

            return _downloadClientRepository.All().Where(c => clientIds.Contains(c.Id) && IsDirectClient(c)).ToList();
        }

        public void DeletePairedClients(IEnumerable<DownloadClientDefinition> clients)
        {
            foreach (var client in clients)
            {
                _logger.Info("Deleting download client {0} with the indexer it was paired with", client.Name);
                _downloadClientRepository.Delete(client.Id);
                _eventAggregator.PublishEvent(new ProviderDeletedEvent<IDownloadClient>(client.Id));
            }
        }

        public void EnsureCanDownload(ReleaseInfo release, IDownloadClient client)
        {
            var protocol = release.DownloadProtocol;
            var indexerId = release.IndexerId;

            if (client.Protocol != protocol)
            {
                throw new DownloadClientRejectedReleaseException(release, $"{client.Definition.Name} can't download {protocol} releases");
            }

            if (protocol != DownloadProtocol.Direct)
            {
                return;
            }

            var indexer = indexerId > 0 ? _indexerRepository.All().SingleOrDefault(i => i.Id == indexerId) : null;

            if (indexer == null || indexer.DownloadClientId != client.Definition.Id)
            {
                throw new DownloadClientRejectedReleaseException(release, $"Direct releases only download with their indexer's paired client, not {client.Definition.Name}");
            }
        }
    }
}
