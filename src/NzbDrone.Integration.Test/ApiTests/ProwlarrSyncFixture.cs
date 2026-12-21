using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using FluentAssertions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using NzbDrone.Integration.Test.Stubs;
using RestSharp;
using Sonarr.Api.V3.Indexers;

namespace NzbDrone.Integration.Test.ApiTests
{
    // Prowlarr has no Gamarr application type; its Sonarr application syncs indexers to Gamarr. These tests make the
    // requests Prowlarr's Sonarr sync makes (Prowlarr src/NzbDrone.Core/Applications/Sonarr/Sonarr.cs,
    // BuildSonarrIndexer): read the indexer schema, set each field by name without checking it exists, then save with
    // forceSave only if that is refused. A field missing from the schema throws in Prowlarr, so the sync fails before
    // Gamarr sees a request. Gamarr tests the connection when an indexer is saved, so a stub stands in for Prowlarr's
    // per-indexer Newznab/Torznab feed.
    [TestFixture]
    public class ProwlarrSyncFixture : IntegrationTest
    {
        private StubHttpServer _prowlarr;

        [OneTimeSetUp]
        public void StartProwlarrStub()
        {
            _prowlarr = new StubHttpServer()
                .Route("/1/api", request => Feed(request, false))
                .Route("/2/api", request => Feed(request, true))
                .Start();
        }

        [OneTimeTearDown]
        public void StopProwlarrStub()
        {
            _prowlarr?.Dispose();
        }

        private static StubResponse Feed(HttpListenerRequest request, bool torrent)
        {
            if (request.QueryString["t"] == "caps")
            {
                return StubResponse.Text("<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
                                         "<caps><server title=\"Prowlarr stub\"/><limits default=\"100\" max=\"100\"/>" +
                                         "<searching><search available=\"yes\" supportedParams=\"q\"/></searching>" +
                                         "<categories><category id=\"1000\" name=\"Console\"/><category id=\"4000\" name=\"PC\"/></categories></caps>",
                                         "application/rss+xml");
            }

            var link = torrent ? "http://127.0.0.1/download/1.torrent" : "http://127.0.0.1/download/1.nzb";
            var type = torrent ? "application/x-bittorrent" : "application/x-nzb";
            var ns = torrent ? "torznab" : "newznab";
            var seeders = torrent ? "<torznab:attr name=\"seeders\" value=\"10\"/><torznab:attr name=\"peers\" value=\"12\"/>" : string.Empty;

            return StubResponse.Text("<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
                                     $"<rss version=\"2.0\" xmlns:{ns}=\"http://{ns}.com/schemas/2015/feed\"><channel><title>Prowlarr stub</title>" +
                                     "<item><title>Some Game (World) [SNES]</title><guid>prowlarr-stub-1</guid>" +
                                     $"<link>{link}</link><pubDate>{DateTime.UtcNow.AddHours(-1):R}</pubDate><size>1048576</size>" +
                                     $"<enclosure url=\"{link}\" length=\"1048576\" type=\"{type}\"/>" +
                                     $"<{ns}:attr name=\"category\" value=\"1000\"/>{seeders}</item></channel></rss>",
                                     "application/rss+xml");
        }

        private static readonly string[] NewznabFields = { "baseUrl", "apiPath", "apiKey", "categories", "animeCategories" };
        private static readonly string[] TorznabFields = { "minimumSeeders", "seedCriteria.seedRatio", "seedCriteria.seedTime", "seedCriteria.seasonPackSeedTime", "rejectBlocklistedTorrentHashesWhileGrabbing" };

        private IndexerResource BuildAsProwlarrDoes(string implementation, string name)
        {
            var indexer = Indexers.Schema().First(v => v.Implementation == implementation);

            indexer.Name = $"{name} (Prowlarr)";
            indexer.EnableRss = true;
            indexer.EnableAutomaticSearch = true;
            indexer.EnableInteractiveSearch = true;
            indexer.Priority = 25;

            // First(), like Prowlarr's FirstOrDefault(...).Value: a missing field fails here.
            indexer.Fields.First(x => x.Name == "baseUrl").Value = $"{_prowlarr.BaseUrl}/{(implementation == "Torznab" ? 2 : 1)}/";
            indexer.Fields.First(x => x.Name == "apiPath").Value = "/api";
            indexer.Fields.First(x => x.Name == "apiKey").Value = "prowlarrapikey";

            // Prowlarr sends these as JSON arrays; plain arrays serialize the same with this test client.
            indexer.Fields.First(x => x.Name == "categories").Value = new[] { 1000, 4050 };
            indexer.Fields.First(x => x.Name == "animeCategories").Value = new int[0];

            if (implementation == "Torznab")
            {
                indexer.Fields.First(x => x.Name == "minimumSeeders").Value = 1;
                indexer.Fields.First(x => x.Name == "seedCriteria.seedRatio").Value = 1.5;
                indexer.Fields.First(x => x.Name == "seedCriteria.seedTime").Value = 60;
                indexer.Fields.First(x => x.Name == "seedCriteria.seasonPackSeedTime").Value = 60;
                indexer.Fields.First(x => x.Name == "rejectBlocklistedTorrentHashesWhileGrabbing").Value = false;
            }

            return indexer;
        }

        // Prowlarr's AddIndexer and UpdateIndexer: send without forceSave, and again with it if Gamarr answers 400.
        private IndexerResource SaveAsProwlarrDoes(IndexerResource indexer, Method method, string path = "")
        {
            var request = Indexers.BuildRequest(path);
            request.Method = method;
            request.AddJsonBody(indexer);

            var response = RestClient.Execute(request);

            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                request = Indexers.BuildRequest(path);
                request.Method = method;
                request.AddQueryParameter("forceSave", "true");
                request.AddJsonBody(indexer);

                response = RestClient.Execute(request);
            }

            ((int)response.StatusCode).Should().BeInRange(200, 299, response.Content);

            return Newtonsoft.Json.JsonConvert.DeserializeObject<IndexerResource>(response.Content);
        }

        [TestCase("Newznab")]
        [TestCase("Torznab")]
        public void schema_should_have_every_field_prowlarr_sets(string implementation)
        {
            var names = Indexers.Schema().First(v => v.Implementation == implementation).Fields.Select(f => f.Name).ToList();

            names.Should().Contain(NewznabFields);

            if (implementation == "Torznab")
            {
                names.Should().Contain(TorznabFields);
            }
        }

        [TestCase("Newznab")]
        [TestCase("Torznab")]
        public void compatibility_fields_should_be_hidden(string implementation)
        {
            var fields = Indexers.Schema().First(v => v.Implementation == implementation).Fields;

            fields.First(f => f.Name == "animeCategories").Hidden.Should().Be("hidden");

            if (implementation == "Torznab")
            {
                fields.First(f => f.Name == "seedCriteria.seasonPackSeedTime").Hidden.Should().Be("hidden");
            }
        }

        [TestCase("Newznab")]
        [TestCase("Torznab")]
        public void indexer_built_as_prowlarr_does_should_save_and_update(string implementation)
        {
            var saved = SaveAsProwlarrDoes(BuildAsProwlarrDoes(implementation, $"Prowlarr {implementation}"), Method.POST);

            saved.Id.Should().BeGreaterThan(0);
            saved.Fields.First(f => f.Name == "baseUrl").Value.Should().Be($"{_prowlarr.BaseUrl}/{(implementation == "Torznab" ? 2 : 1)}/");
            saved.Fields.First(f => f.Name == "categories").Value.As<JArray>().Select(t => (int)t).Should().BeEquivalentTo(new List<int> { 1000, 4050 });

            // Prowlarr updates an indexer it synced earlier with PUT and forceSave.
            saved.Fields.First(f => f.Name == "categories").Value = new[] { 1000 };

            var updated = SaveAsProwlarrDoes(saved, Method.PUT, saved.Id.ToString());

            updated.Fields.First(f => f.Name == "categories").Value.As<JArray>().Select(t => (int)t).Should().BeEquivalentTo(new List<int> { 1000 });

            Indexers.Delete(saved.Id);
        }
    }
}
