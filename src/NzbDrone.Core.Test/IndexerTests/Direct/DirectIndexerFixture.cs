using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Indexers.Direct;
using NzbDrone.Core.IndexerSearch.Definitions;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.IndexerTests.Direct
{
    [TestFixture]
    public class DirectIndexerFixture : CoreTest<DirectIndexer>
    {
        private sealed class StubHttpMessageHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

            public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
            {
                _handler = handler;
            }

            public List<HttpRequestMessage> Requests { get; } = new();

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests.Add(request);
                return Task.FromResult(_handler(request));
            }
        }

        [SetUp]
        public void Setup()
        {
            Subject.Definition = new IndexerDefinition
            {
                Id = 42,
                Name = "Direct Test",
                Settings = new DirectIndexerSettings()
            };
        }

        private StubHttpMessageHandler UseHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
        {
            var stub = new StubHttpMessageHandler(handler);
            Subject.HttpClient = new HttpClient(stub, disposeHandler: false);
            return stub;
        }

        private static HttpResponseMessage JsonResponse(string json, HttpStatusCode status = HttpStatusCode.OK) =>
            new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

        private static HttpResponseMessage TextResponse(string text, HttpStatusCode status = HttpStatusCode.OK) =>
            new(status) { Content = new StringContent(text, Encoding.UTF8, "text/plain") };

        private static GameSearchCriteria Criteria(string platformId, params string[] queries) =>
            new()
            {
                PlatformRelease = platformId == null ? null : new PlatformRelease { PlatformId = platformId },
                Queries = queries.ToList()
            };

        [Test]
        public void should_expose_expected_metadata()
        {
            Subject.Name.Should().Be("Direct");
            Subject.Protocol.Should().Be(DownloadProtocol.Direct);
            Subject.SupportsRss.Should().BeFalse();
            Subject.SupportsSearch.Should().BeTrue();
        }

        [Test]
        public async Task fetch_recent_should_return_empty_list()
        {
            var results = await Subject.FetchRecent();
            results.Should().BeEmpty();
        }

        [Test]
        public void get_download_request_should_wrap_link()
        {
            var request = Subject.GetDownloadRequest("https://archive.org/download/foo/bar.zip");
            request.Url.FullUri.Should().Be("https://archive.org/download/foo/bar.zip");
        }

        [TestCase("http://example.com")]
        [TestCase("https://example.com/api")]
        public void test_should_succeed_for_valid_http_urls(string baseUrl)
        {
            ((DirectIndexerSettings)Subject.Definition.Settings).BaseUrl = baseUrl;

            Subject.Test().IsValid.Should().BeTrue();
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("ftp://example.com")]
        [TestCase("not-a-url")]
        public void test_should_fail_for_invalid_base_url(string baseUrl)
        {
            ((DirectIndexerSettings)Subject.Definition.Settings).BaseUrl = baseUrl;

            var result = Subject.Test();
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.PropertyName == "BaseUrl");
        }

        [Test]
        public async Task fetch_should_search_dlarchive_and_filter_by_all_query_terms()
        {
            UseHandler(req =>
            {
                req.RequestUri.Host.Should().Be("uptobox.dlarchive.my.id");
                return JsonResponse(@"{
                    ""items"": [
                        { ""id"": ""a b"", ""filename"": ""  Super &amp; Mario Switch.nsp  "", ""size"": 123456 },
                        { ""id"": ""c"", ""filename"": ""Super Zelda Switch.nsp"", ""size"": 999 },
                        { ""id"": ""d"", ""filename"": ""Mario Kart Switch.nsp"", ""size"": 42 }
                    ]
                }");
            });

            var results = await Subject.Fetch(Criteria("switch", "super mario"));

            results.Should().ContainSingle();
            var item = results[0];
            item.Title.Should().Be("Super & Mario Switch.nsp");
            item.DownloadUrl.Should().Be("https://uptobox.dlarchive.my.id/files_api.php?action=file-url&id=a%20b");
            item.Guid.Should().Be("dlarchive:" + item.DownloadUrl);
            item.Size.Should().Be(123456);
            item.DownloadProtocol.Should().Be(DownloadProtocol.Direct);
            item.Indexer.Should().Be("Direct Test");
            item.IndexerId.Should().Be(42);
        }

        [Test]
        public async Task fetch_should_search_romsgames_and_archive_for_nes()
        {
            var stub = UseHandler(req =>
            {
                if (req.RequestUri.Host == "www.romsgames.net")
                {
                    req.Headers.GetValues("X-Requested-With").Should().Contain("XMLHttpRequest");
                    return JsonResponse(@"[
                        { ""name"": ""Contra &amp; More"", ""url"": ""/nintendo-rom-contra/"" },
                        { ""name"": ""Contra SNES"", ""url"": ""/super-nintendo-rom-contra/"" },
                        { ""name"": ""   "", ""url"": ""/nintendo-rom-empty/"" }
                    ]");
                }

                if (req.RequestUri.Host == "archive.org")
                {
                    return JsonResponse(@"{
                        ""response"": {
                            ""docs"": [
                                { ""identifier"": ""contra nes"", ""title"": ""Contra (USA)"" },
                                { ""identifier"": """", ""title"": ""Missing Id"" }
                            ]
                        }
                    }");
                }

                return new HttpResponseMessage(HttpStatusCode.NotFound);
            });

            var results = await Subject.Fetch(Criteria("nes", "contra"));

            stub.Requests.Should().HaveCount(2);
            results.Should().HaveCount(2);
            results.Should().Contain(r => r.Title == "Contra & More" && r.DownloadUrl == "https://www.romsgames.net/nintendo-rom-contra/" && r.Guid.StartsWith("romsgames:"));
            results.Should().Contain(r => r.Title == "Contra (USA)" && r.DownloadUrl == "https://archive.org/metadata/contra%20nes" && r.Guid.StartsWith("archive.org:"));
        }

        [TestCase("ps3", "PS3_GAMES.tsv")]
        [TestCase("psv", "PSV_GAMES.tsv")]
        public async Task fetch_should_search_nopaystation_catalog_for_platform(string platformId, string expectedFile)
        {
            UseHandler(req =>
            {
                req.RequestUri.AbsolutePath.Should().EndWith("/" + expectedFile);
                return TextResponse(
                    "Title\tRegion\tUnused\tPkg\tSize\n" +
                    "Persona Test\tUS\t\thttps://nopaystation.com/pkg/persona.pkg\t5000\n" +
                    "Persona BadSize\tEU\t\thttps://nopaystation.com/pkg/bad.pkg\tnotanumber\n" +
                    "Persona BadUrl\tJP\t\tnot-a-url\t10\n" +
                    "ShortLine\tUS\n" +
                    "Other Game\tUS\t\thttps://nopaystation.com/pkg/other.pkg\t100\n");
            });

            var results = await Subject.Fetch(Criteria(platformId, "persona"));

            results.Should().HaveCount(2);
            results.Should().Contain(r => r.Title == "Persona Test" && r.Size == 5000 && r.DownloadUrl == "https://nopaystation.com/pkg/persona.pkg");
            results.Should().Contain(r => r.Title == "Persona BadSize" && r.Size == 0 && r.DownloadUrl == "https://nopaystation.com/pkg/bad.pkg");
        }

        [Test]
        public async Task fetch_should_search_dlpsgame_and_filter_by_platform()
        {
            UseHandler(req =>
            {
                req.RequestUri.Host.Should().Be("dlpsgame.com");
                return JsonResponse(@"[
                    { ""title"": ""Bloodborne &#8211; GOTY"", ""url"": ""https://dlpsgame.com/bloodborne-ps4-pkg/"" },
                    { ""title"": ""Bloodborne PS5"", ""url"": ""https://dlpsgame.com/bloodborne-ps5-pkg/"" },
                    { ""title"": ""No Link"", ""url"": """" }
                ]");
            });

            var results = await Subject.Fetch(Criteria("ps4", "bloodborne"));

            results.Should().ContainSingle();
            results[0].Title.Should().Be("Bloodborne \u2013 GOTY");
            results[0].DownloadUrl.Should().Be("https://dlpsgame.com/bloodborne-ps4-pkg/");
            results[0].Guid.Should().Be("dlpsgame:https://dlpsgame.com/bloodborne-ps4-pkg/");
        }

        [Test]
        public async Task fetch_without_platform_should_query_all_default_providers()
        {
            var stub = UseHandler(req =>
            {
                if (req.RequestUri.Host == "www.romsgames.net")
                {
                    return JsonResponse(@"[{ ""name"": ""Halo"", ""url"": ""/xbox-rom-halo/"" }]");
                }

                if (req.RequestUri.Host == "uptobox.dlarchive.my.id")
                {
                    return JsonResponse(@"{ ""items"": [] }");
                }

                if (req.RequestUri.Host == "nopaystation.com")
                {
                    return TextResponse("Header\n");
                }

                if (req.RequestUri.Host == "dlpsgame.com")
                {
                    return JsonResponse(@"[]");
                }

                return JsonResponse(@"{ ""response"": { ""docs"": [] } }");
            });

            var results = await Subject.Fetch(Criteria(null, "halo"));

            stub.Requests.Select(r => r.RequestUri.Host).Should().BeEquivalentTo(new[]
            {
                "www.romsgames.net",
                "uptobox.dlarchive.my.id",
                "nopaystation.com",
                "dlpsgame.com",
                "archive.org"
            });
            results.Should().ContainSingle(r => r.Title == "Halo");
        }

        [Test]
        public async Task fetch_should_deduplicate_ignore_blank_queries_and_skip_disallowed_or_failing_providers()
        {
            ((DirectIndexerSettings)Subject.Definition.Settings).ProviderHosts = "archive.org";

            var stub = UseHandler(req =>
            {
                if (req.RequestUri.Host == "archive.org")
                {
                    return JsonResponse(@"{ ""response"": { ""docs"": [{ ""identifier"": ""same-id"", ""title"": ""Same Game"" }] } }");
                }

                return new HttpResponseMessage(HttpStatusCode.InternalServerError);
            });

            var results = await Subject.Fetch(Criteria("nes", " ", "", "same", "SAME"));

            // romsgames.net is blocked by ProviderHosts before sending a request; duplicate query "SAME" is skipped.
            stub.Requests.Should().ContainSingle(r => r.RequestUri.Host == "archive.org");
            results.Should().ContainSingle(r => r.Title == "Same Game");
        }

        [Test]
        public async Task fetch_should_stop_after_reaching_result_limit()
        {
            var docs = string.Join(",", Enumerable.Range(1, 125).Select(i => $@"{{ ""identifier"": ""id-{i}"", ""title"": ""Game {i}"" }}"));
            var stub = UseHandler(_ => JsonResponse($@"{{ ""response"": {{ ""docs"": [{docs}] }} }}"));

            // Use a platform with only archive? No, nes queries romsgames + archive; return empty from romsgames.
            UseHandler(req =>
            {
                stub.Requests.Add(req);
                return req.RequestUri.Host == "archive.org"
                    ? JsonResponse($@"{{ ""response"": {{ ""docs"": [{docs}] }} }}")
                    : JsonResponse("[]");
            });

            var results = await Subject.Fetch(Criteria("nes", "first", "second"));

            results.Should().HaveCount(125);
            stub.Requests.Count(r => r.RequestUri.Host == "archive.org").Should().Be(1);
        }

        [Test]
        public async Task fetch_should_allow_subdomain_of_configured_provider_host()
        {
            ((DirectIndexerSettings)Subject.Definition.Settings).ProviderHosts = "dlarchive.my.id";

            UseHandler(_ => JsonResponse(@"{ ""items"": [{ ""id"": ""1"", ""filename"": ""Zelda.nsp"", ""size"": 10 }] }"));

            var results = await Subject.Fetch(Criteria("switch", "zelda"));

            results.Should().ContainSingle(r => r.Title == "Zelda.nsp");
        }

        [Test]
        public async Task fetch_should_survive_provider_exception_and_return_empty_when_all_fail()
        {
            UseHandler(_ => throw new HttpRequestException("network down"));

            var results = await Subject.Fetch(Criteria("switch", "zelda"));

            results.Should().BeEmpty();
        }
    }
}
