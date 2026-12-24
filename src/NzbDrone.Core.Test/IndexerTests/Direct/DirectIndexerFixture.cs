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
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Indexers.Direct;
using NzbDrone.Core.IndexerSearch.Definitions;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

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

            // FlareSolverr commands, read when sent (null for other requests).
            public List<string> Commands { get; } = new();

            // Hosts of the search requests, leaving out the page loads that look up release sizes.
            public List<string> SearchHosts => Requests.Where((r, i) => !IsSizeLookup(r, Commands[i])).Select(r => r.RequestUri.Host).ToList();

            private static bool IsSizeLookup(HttpRequestMessage request, string command) => request.RequestUri.Host switch
            {
                "www.romsgames.net" => !request.RequestUri.AbsolutePath.StartsWith("/search/"),
                "romsfun.com" => request.RequestUri.AbsolutePath.StartsWith("/download/"),
                "flaresolverr" => command.Contains("sessions.") || command.Contains("/download/"),
                _ => false
            };

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests.Add(request);
                Commands.Add(request.RequestUri.Host == "flaresolverr" ? request.Content.ReadAsStringAsync(cancellationToken).Result : null);
                return Task.FromResult(_handler(request));
            }
        }

        [SetUp]
        public void Setup()
        {
            Mocker.SetConstant<IGameReleaseParser>(new GameReleaseParser(Mocker.Resolve<PlatformRegistry>()));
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

        [Test]
        public void test_should_succeed_without_host_configuration()
        {
            Subject.Test().IsValid.Should().BeTrue();
        }

        // These platforms search RomsGames first, then RomsFun.
        [TestCase("nds", "nintendo-ds", "nintendo-ds")]
        [TestCase("gba", "gameboy-advance", "game-boy-advance")]
        [TestCase("snes", "super-nintendo", "super-nintendo")]
        public async Task fetch_should_search_romsgames_then_romsfun(string platformId, string romsGamesSlug, string romsFunSlug)
        {
            var stub = UseHandler(req =>
            {
                if (req.RequestUri.Host == "www.romsgames.net")
                {
                    return JsonResponse($@"[{{ ""name"": ""Super Mario"", ""url"": ""/{romsGamesSlug}-rom-super-mario/"" }}, {{ ""name"": ""Super Mario Other"", ""url"": ""/nintendo-rom-super-mario/"" }}]");
                }

                req.RequestUri.Host.Should().Be("romsfun.com");
                return JsonResponse($@"[{{ ""id"": 7, ""slug"": ""super-mario-fun"", ""title"": {{ ""rendered"": ""Super Mario Fun"" }}, ""link"": ""https://romsfun.com/roms/{romsFunSlug}/super-mario-fun.html"" }},
                                        {{ ""id"": 8, ""slug"": ""other"", ""title"": {{ ""rendered"": ""Other Platform"" }}, ""link"": ""https://romsfun.com/roms/windows/other.html"" }}]");
            });

            var results = await Subject.Fetch(Criteria(platformId, "super mario"));

            stub.SearchHosts.Should().Equal("www.romsgames.net", "romsfun.com");
            results.Select(r => r.Title).Should().Equal("Super Mario", "Super Mario Fun");
            results[0].DownloadUrl.Should().Be($"https://www.romsgames.net/{romsGamesSlug}-rom-super-mario/");
            results[1].DownloadUrl.Should().Be("https://romsfun.com/download/super-mario-fun-7");
        }

        // DLArchive stopped publishing its file listing, and these platforms have no other direct source.
        [TestCase("switch")]
        [TestCase("switchports")]
        [TestCase("pc")]
        [TestCase("win")]
        public async Task fetch_should_not_search_platforms_without_a_direct_source(string platformId)
        {
            var stub = UseHandler(_ => JsonResponse("[]"));

            var results = await Subject.Fetch(Criteria(platformId, "zelda"));

            results.Should().BeEmpty();
            stub.Requests.Should().BeEmpty();
        }

        [Test]
        public async Task fetch_should_search_through_flaresolverr_when_cloudflare_challenges()
        {
            ((DirectIndexerSettings)Subject.Definition.Settings).FlareSolverrUrl = "http://flaresolverr:8191";
            var stub = UseHandler(req =>
            {
                if (req.RequestUri.Host == "flaresolverr")
                {
                    var command = System.Text.Json.JsonDocument.Parse(req.Content.ReadAsStringAsync().Result).RootElement;
                    var cmd = command.GetProperty("cmd").GetString();
                    if (cmd.StartsWith("sessions."))
                    {
                        return JsonResponse(@"{ ""status"": ""ok"", ""session"": ""s1"" }");
                    }

                    cmd.Should().Be("request.get");
                    var url = command.GetProperty("url").GetString();
                    string page;
                    if (url == "https://romsfun.com/download/zelda-7")
                    {
                        // The game page: the size given is the retail mirror's, not the demo's listed first.
                        command.GetProperty("session").GetString().Should().Be("s1");
                        page = MirrorTable(("Zelda (USA) (Demo)", "", "10 M"), ("Zelda (USA)", "", "50.5 M"));
                    }
                    else
                    {
                        url.Should().StartWith("https://romsfun.com/wp-json/wp/v2/rom?search=zelda");
                        var json = @"[{ ""title"": { ""rendered"": ""Zelda &amp; Friends"" }, ""link"": ""https://romsfun.com/roms/sega-saturn/zelda/"", ""slug"": ""zelda"", ""id"": 7 }]";
                        page = "<html><body><pre>" + WebUtility.HtmlEncode(json) + "</pre></body></html>";
                    }

                    return JsonResponse(System.Text.Json.JsonSerializer.Serialize(new
                    {
                        status = "ok",
                        solution = new { url = "https://romsfun.com/", status = 200, response = page, userAgent = "UA", cookies = Array.Empty<object>() }
                    }));
                }

                if (req.RequestUri.Host == "romsfun.com")
                {
                    var challenge = new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("<title>Just a moment...</title>") };
                    challenge.Headers.TryAddWithoutValidation("cf-mitigated", "challenge");
                    return challenge;
                }

                return JsonResponse("[]");
            });

            var results = await Subject.Fetch(Criteria("saturn", "zelda"));

            stub.SearchHosts.Should().Equal("www.romsgames.net", "romsfun.com", "flaresolverr");
            results.Should().ContainSingle();
            results[0].Title.Should().Be("Zelda & Friends");
            results[0].DownloadUrl.Should().Be("https://romsfun.com/download/zelda-7");
            results[0].Size.Should().Be((long)(50.5 * 1024 * 1024));

            // Search, then the size lookup in one session that is closed afterwards.
            stub.Commands.Where(c => c != null).Select(c => System.Text.Json.JsonDocument.Parse(c).RootElement.GetProperty("cmd").GetString())
                .Should().Equal("request.get", "sessions.create", "request.get", "sessions.destroy");
        }

        // RomsFun's game page lists each file with a size.
        private static string MirrorTable(params (string Name, string Type, string Size)[] rows) =>
            "<table>" + string.Concat(rows.Select((r, i) =>
                $@"<tr><td><a href=""https://romsfun.com/download/zelda-7/{i + 1}"">{r.Name}</a></td><td>{r.Type}</td><td>{r.Size}</td></tr>")) + "</table>";

        [Test]
        public async Task fetch_should_name_site_and_read_romsgames_size_from_its_page()
        {
            UseHandler(req =>
            {
                if (req.RequestUri.AbsolutePath.StartsWith("/search/"))
                {
                    return JsonResponse(@"[{ ""name"": ""Mario Kart DS"", ""url"": ""/nintendo-ds-rom-mario-kart-ds/"" }]");
                }

                if (req.RequestUri.Host == "www.romsgames.net")
                {
                    return TextResponse(@"<div>18.9 MB</div><script type=""application/ld+json"">{ ""fileSize"": ""18.9 MB"" }</script>");
                }

                return JsonResponse("[]");
            });

            var results = await Subject.Fetch(Criteria("nds", "mario kart ds"));

            var release = results.Should().ContainSingle().Subject;
            release.Origin.Should().Be("RomsGames");
            release.InfoUrl.Should().Be("https://www.romsgames.net/nintendo-ds-rom-mario-kart-ds/");
            release.Size.Should().Be((long)Math.Round(18.9 * 1024 * 1024));
        }

        [Test]
        public async Task fetch_should_give_romsfun_size_of_mirror_in_preferred_region()
        {
            UseHandler(req =>
            {
                if (req.RequestUri.Host == "romsfun.com" && req.RequestUri.AbsolutePath == "/download/zelda-7")
                {
                    return TextResponse(MirrorTable(("Zelda (USA)", "", "45.98 M"), ("Zelda (Europe)", "", "50.38 M"), ("Zelda", "Spanish Translate", "60 M")));
                }

                if (req.RequestUri.Host == "romsfun.com")
                {
                    return JsonResponse(@"[{ ""title"": { ""rendered"": ""Zelda"" }, ""link"": ""https://romsfun.com/roms/nintendo-ds/zelda.html"", ""slug"": ""zelda"", ""id"": 7 }]");
                }

                return JsonResponse("[]");
            });

            var criteria = Criteria("nds", "zelda");
            criteria.PlatformRelease.PreferredRegions = new List<Region> { Region.Europe, Region.Usa };
            var results = await Subject.Fetch(criteria);

            var release = results.Should().ContainSingle().Subject;
            release.Origin.Should().Be("RomsFun");
            release.Size.Should().Be((long)Math.Round(50.38 * 1024 * 1024));
        }

        [Test]
        public async Task fetch_should_leave_size_unknown_when_page_cannot_be_read()
        {
            UseHandler(req => req.RequestUri.AbsolutePath.StartsWith("/search/")
                ? JsonResponse(@"[{ ""name"": ""Game"", ""url"": ""/nintendo-rom-game/"" }]")
                : TextResponse("gone", HttpStatusCode.NotFound));

            var results = await Subject.Fetch(Criteria("nes", "game"));

            results.Should().ContainSingle().Which.Size.Should().Be(0);
        }

        [TestCase("50.38 M", 52827259L)]
        [TestCase("18.9 MB", 19818086L)]
        [TestCase("1.5 GB", 1610612736L)]
        [TestCase("700 KB", 716800L)]
        [TestCase("1,5 GiB", 1610612736L)]
        [TestCase("", 0L)]
        [TestCase("Unknown", 0L)]
        public void romsfun_mirrors_should_parse_site_sizes(string text, long expected)
        {
            RomsFunMirrors.ParseSize(text).Should().Be(expected);
        }

        [Test]
        public async Task fetch_should_not_use_flaresolverr_for_ordinary_errors()
        {
            ((DirectIndexerSettings)Subject.Definition.Settings).FlareSolverrUrl = "http://flaresolverr:8191";
            var stub = UseHandler(_ => JsonResponse(@"{""ok"":false,""error"":""File listing is not public.""}", HttpStatusCode.Forbidden));

            var results = await Subject.Fetch(Criteria("nes", "zelda"));

            results.Should().BeEmpty();
            stub.SearchHosts.Should().NotContain("flaresolverr");
            ExceptionVerification.ExpectedWarns(1);
        }

        [TestCase("nes", "nintendo")]
        [TestCase("gb", "gameboy")]
        [TestCase("gbc", "gameboy-color")]
        [TestCase("n64", "nintendo-64")]
        [TestCase("3ds", "nintendo-3ds")]
        [TestCase("gc", "gamecube")]
        [TestCase("wii", "nintendo-wii")]
        [TestCase("ps1", "playstation")]
        [TestCase("psx", "playstation")]
        [TestCase("ps2", "playstation-2")]
        [TestCase("psp", "playstation-portable")]
        [TestCase("genesis", "sega-genesis")]
        [TestCase("mastersystem", "sega-master-system")]
        [TestCase("sms", "sega-master-system")]
        [TestCase("dreamcast", "sega-dreamcast")]
        [TestCase("saturn", "sega-saturn")]
        [TestCase("mame", "mame")]
        [TestCase("neogeo", "snk-neo-geo")]
        public async Task fetch_should_search_only_romsgames_for_rom_platforms(string platformId, string expectedSlug)
        {
            var stub = UseHandler(req =>
            {
                if (req.RequestUri.Host == "www.romsgames.net" && req.RequestUri.AbsolutePath.StartsWith("/search/"))
                {
                    req.Headers.GetValues("X-Requested-With").Should().Contain("XMLHttpRequest");
                    return JsonResponse($@"[
                        {{ ""name"": ""Test &amp; More"", ""url"": ""/{expectedSlug}-rom-test/"" }},
                        {{ ""name"": ""Wrong Platform"", ""url"": ""/other-rom-test/"" }},
                        {{ ""name"": ""   "", ""url"": ""/{expectedSlug}-rom-empty/"" }}
                    ]");
                }

                req.RequestUri.Host.Should().BeOneOf("romsfun.com", "www.romsgames.net");
                return JsonResponse("[]");
            });

            var results = await Subject.Fetch(Criteria(platformId, "test"));

            var expectedHosts = new[] { "www.romsgames.net" };
            if (new[] { "3ds", "wii", "ps1", "psx", "ps2", "psp", "genesis", "mastersystem", "sms", "dreamcast", "saturn", "mame", "neogeo" }.Contains(platformId))
            {
                expectedHosts = expectedHosts.Append("romsfun.com").ToArray();
            }

            stub.SearchHosts.Should().Equal(expectedHosts);
            results.Should().ContainSingle();
            results[0].Title.Should().Be("Test & More");
            results[0].DownloadUrl.Should().Be($"https://www.romsgames.net/{expectedSlug}-rom-test/");
            results[0].Guid.Should().Be($"romsgames:https://www.romsgames.net/{expectedSlug}-rom-test/");
        }

        [Test]
        public async Task fetch_should_match_mame_and_neo_geo_on_romsgames_for_arcade()
        {
            var stub = UseHandler(req =>
            {
                if (req.RequestUri.Host == "www.romsgames.net")
                {
                    return JsonResponse(@"[
                        { ""name"": ""Metal Slug MAME"", ""url"": ""/mame-rom-metal-slug/"" },
                        { ""name"": ""Metal Slug Neo Geo"", ""url"": ""/snk-neo-geo-rom-metal-slug/"" },
                        { ""name"": ""Metal Slug SNES"", ""url"": ""/super-nintendo-rom-metal-slug/"" }
                    ]");
                }

                req.RequestUri.Host.Should().Be("romsfun.com");
                return JsonResponse("[]");
            });

            var results = await Subject.Fetch(Criteria("arcade", "metal slug"));

            stub.SearchHosts.Should().Equal("www.romsgames.net", "romsfun.com");
            results.Should().HaveCount(2);
            results.Should().Contain(r => r.Title == "Metal Slug MAME");
            results.Should().Contain(r => r.Title == "Metal Slug Neo Geo");
        }

        [TestCase("ps3", "PS3_GAMES.tsv")]
        [TestCase("psv", "PSV_GAMES.tsv")]
        [TestCase("psvita", "PSV_GAMES.tsv")]
        public async Task fetch_should_search_nopaystation_catalog_for_platform(string platformId, string expectedFile)
        {
            UseHandler(req =>
            {
                req.RequestUri.Host.Should().Be("nopaystation.com");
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

        [TestCase("ps4")]
        [TestCase("ps5")]
        public async Task fetch_should_search_dlpsgame_and_filter_by_platform(string platformId)
        {
            var otherPlatform = platformId == "ps4" ? "ps5" : "ps4";
            UseHandler(req =>
            {
                req.RequestUri.Host.Should().Be("dlpsgame.com");
                return JsonResponse($@"[
                    {{ ""title"": ""Bloodborne &#8211; GOTY"", ""url"": ""https://dlpsgame.com/bloodborne-{platformId}-pkg/"" }},
                    {{ ""title"": ""Bloodborne Other"", ""url"": ""https://dlpsgame.com/bloodborne-{otherPlatform}-pkg/"" }},
                    {{ ""title"": ""No Link"", ""url"": """" }}
                ]");
            });

            var results = await Subject.Fetch(Criteria(platformId, "bloodborne"));

            results.Should().ContainSingle();
            results[0].Title.Should().Be("Bloodborne \u2013 GOTY");
            results[0].DownloadUrl.Should().Be($"https://dlpsgame.com/bloodborne-{platformId}-pkg/");
            results[0].Guid.Should().Be($"dlpsgame:https://dlpsgame.com/bloodborne-{platformId}-pkg/");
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

                if (req.RequestUri.Host == "nopaystation.com")
                {
                    return TextResponse("Header\n");
                }

                if (req.RequestUri.Host == "romsfun.com")
                {
                    return JsonResponse("[]");
                }

                return JsonResponse(@"[]");
            });

            var results = await Subject.Fetch(Criteria(null, "halo"));

            stub.SearchHosts.Should().BeEquivalentTo(new[]
            {
                "www.romsgames.net",
                "nopaystation.com",
                "nopaystation.com",
                "dlpsgame.com",
                "romsfun.com"
            });
            stub.Requests.Where(r => r.RequestUri.Host == "nopaystation.com")
                .Select(r => r.RequestUri.AbsolutePath)
                .Should().BeEquivalentTo(new[] { "/tsv/PS3_GAMES.tsv", "/tsv/PSV_GAMES.tsv" });
            results.Should().ContainSingle(r => r.Title == "Halo");
        }

        [Test]
        public async Task fetch_for_unknown_platform_should_return_empty_without_requests()
        {
            var stub = UseHandler(_ => throw new InvalidOperationException("should not be called"));

            var results = await Subject.Fetch(Criteria("xbox", "halo"));

            results.Should().BeEmpty();
            stub.Requests.Should().BeEmpty();
        }

        [Test]
        public async Task fetch_should_deduplicate_and_ignore_blank_queries()
        {
            var stub = UseHandler(_ => JsonResponse(@"[{ ""name"": ""Same Game"", ""url"": ""/nintendo-rom-same/"" }]"));

            var results = await Subject.Fetch(Criteria("nes", " ", "", "same", "SAME"));

            stub.SearchHosts.Should().ContainSingle();
            results.Should().ContainSingle(r => r.Title == "Same Game");
        }

        [Test]
        public async Task fetch_should_stop_after_reaching_result_limit()
        {
            var items = string.Join(",", Enumerable.Range(1, 125).Select(i => $@"{{ ""name"": ""Game {i}"", ""url"": ""/nintendo-rom-game-{i}/"" }}"));
            var stub = UseHandler(_ => JsonResponse($"[{items}]"));

            var results = await Subject.Fetch(Criteria("nes", "first", "second"));

            results.Should().HaveCount(125);
            stub.SearchHosts.Should().ContainSingle();
        }

        [Test]
        public async Task fetch_should_survive_provider_exception_and_return_empty_when_all_fail()
        {
            UseHandler(_ => throw new HttpRequestException("network down"));

            var results = await Subject.Fetch(Criteria("nes", "zelda"));

            results.Should().BeEmpty();
            ExceptionVerification.ExpectedWarns(1);
        }
    }
}
