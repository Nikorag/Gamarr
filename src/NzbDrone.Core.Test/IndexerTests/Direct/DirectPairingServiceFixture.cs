using System.Collections.Generic;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Download;
using NzbDrone.Core.Download.Clients.Direct;
using NzbDrone.Core.Exceptions;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Indexers.Direct;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.ThingiProvider.Events;

namespace NzbDrone.Core.Test.IndexerTests.Direct
{
    [TestFixture]
    public class DirectPairingServiceFixture : CoreTest<DirectPairingService>
    {
        private List<IndexerDefinition> _indexers;
        private List<DownloadClientDefinition> _clients;

        [SetUp]
        public void Setup()
        {
            _clients = new List<DownloadClientDefinition>
            {
                new() { Id = 1, Name = "Direct A", Implementation = nameof(DirectDownload) },
                new() { Id = 2, Name = "Direct B", Implementation = nameof(DirectDownload) },
                new() { Id = 3, Name = "qBittorrent", Implementation = "QBittorrent" }
            };

            _indexers = new List<IndexerDefinition>
            {
                new() { Id = 10, Name = "My NAS", Implementation = nameof(DirectIndexer), DownloadClientId = 1 },
                new() { Id = 11, Name = "Torznab", Implementation = "Torznab" }
            };

            Mocker.GetMock<IIndexerRepository>().Setup(s => s.All()).Returns(() => _indexers);
            Mocker.GetMock<IDownloadClientRepository>().Setup(s => s.All()).Returns(() => _clients);
        }

        private static IndexerDefinition NewDirectIndexer(int id, int downloadClientId) =>
            new() { Id = id, Name = "Other", Implementation = nameof(DirectIndexer), DownloadClientId = downloadClientId };

        private static IDownloadClient Client(DownloadClientDefinition definition, DownloadProtocol protocol)
        {
            var client = new Mock<IDownloadClient>();
            client.SetupGet(c => c.Protocol).Returns(protocol);
            client.SetupGet(c => c.Definition).Returns(definition);

            return client.Object;
        }

        [Test]
        public void a_direct_indexer_needs_its_own_direct_client()
        {
            Subject.PairingProblem(NewDirectIndexer(12, 0)).Should().Contain("Choose");
            Subject.PairingProblem(NewDirectIndexer(12, 3)).Should().Contain("not a Direct download client");
            Subject.PairingProblem(NewDirectIndexer(12, 1)).Should().Contain("already paired with My NAS");
            Subject.PairingProblem(NewDirectIndexer(12, 2)).Should().BeNull();
        }

        [Test]
        public void an_indexer_keeps_its_own_pairing_when_edited()
        {
            Subject.PairingProblem(_indexers[0]).Should().BeNull();
        }

        [Test]
        public void other_indexers_cannot_use_a_direct_client()
        {
            Subject.PairingProblem(new IndexerDefinition { Id = 11, Implementation = "Torznab", DownloadClientId = 2 }).Should().Contain("only a Direct indexer");
            Subject.PairingProblem(new IndexerDefinition { Id = 11, Implementation = "Torznab", DownloadClientId = 3 }).Should().BeNull();
        }

        [Test]
        public void a_paired_client_cannot_be_deleted_on_its_own()
        {
            Assert.Throws<NzbDroneClientException>(() => Subject.EnsureClientCanBeDeleted(new[] { 1 }));
            Assert.DoesNotThrow(() => Subject.EnsureClientCanBeDeleted(new[] { 2, 3 }));
        }

        [Test]
        public void deleting_a_direct_indexer_deletes_its_client()
        {
            var paired = Subject.PairedClients(new[] { 10, 11 });

            paired.Should().ContainSingle(c => c.Id == 1);

            Subject.DeletePairedClients(paired);

            Mocker.GetMock<IDownloadClientRepository>().Verify(s => s.Delete(1), Times.Once());
            VerifyEventPublished<ProviderDeletedEvent<IDownloadClient>>();
        }

        [Test]
        public void a_direct_release_only_goes_to_its_indexers_client()
        {
            var release = new ReleaseInfo { DownloadProtocol = DownloadProtocol.Direct, IndexerId = 10 };

            Assert.DoesNotThrow(() => Subject.EnsureCanDownload(release, Client(_clients[0], DownloadProtocol.Direct)));
            Assert.Throws<DownloadClientRejectedReleaseException>(() => Subject.EnsureCanDownload(release, Client(_clients[1], DownloadProtocol.Direct)));
            Assert.Throws<DownloadClientRejectedReleaseException>(() => Subject.EnsureCanDownload(release, Client(_clients[2], DownloadProtocol.Torrent)));
        }

        [Test]
        public void a_direct_client_takes_nothing_else()
        {
            var release = new ReleaseInfo { DownloadProtocol = DownloadProtocol.Torrent, IndexerId = 11 };

            Assert.Throws<DownloadClientRejectedReleaseException>(() => Subject.EnsureCanDownload(release, Client(_clients[0], DownloadProtocol.Direct)));
            Assert.DoesNotThrow(() => Subject.EnsureCanDownload(release, Client(_clients[2], DownloadProtocol.Torrent)));
        }
    }
}
