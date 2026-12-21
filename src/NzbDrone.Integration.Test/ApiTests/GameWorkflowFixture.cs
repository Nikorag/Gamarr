using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using FluentAssertions;
using Gamarr.Api.V1.Games;
using NUnit.Framework;
using NzbDrone.Core.Download;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Import;
using NzbDrone.Core.Games.LibraryScan;
using NzbDrone.Integration.Test.Client;
using NzbDrone.Integration.Test.Stubs;
using NzbDrone.Test.Common.Categories;
using RestSharp;
using Sonarr.Api.V3.RootFolders;
using Sonarr.Http.ClientSchema;

namespace NzbDrone.Integration.Test.ApiTests
{
    // The whole Gamarr workflow against a running instance: metadata source, search, add a game on a platform,
    // monitor it, search an indexer, grab a release, let the download client "finish" it, and import and
    // organise the ROM into the library. TheGamesDB and the Torznab indexer are stubs served from this process,
    // the download client is a Torrent Blackhole, and the game and ROM are made up: nothing leaves the machine.
    [TestFixture]
    [IntegrationTest]
    public class GameWorkflowFixture : IntegrationTest
    {
        private const string GameTitle = "Gamarr Test Cart";
        private const string TheGamesDbId = "990001";
        private const string TheGamesDbMasterSystem = "35";
        private const string PlatformId = "sms";
        private const string ReleaseTitle = "Gamarr Test Cart (World) [SMS]";
        private const string ReleaseGuid = "gamarr-test-cart-world-sms";
        private const string RomFileName = "Gamarr Test Cart (World).sms";

        // A second made-up game, already on disk, for the existing-library scan.
        private const string ScanGameTitle = "Gamarr Scan Cart";
        private const string ScanTheGamesDbId = "990002";
        private const string ScanRomFileName = "Gamarr Scan Cart (Europe).sms";

        // Blackhole downloads only count as finished once they have been unchanged for this long.
        private static readonly TimeSpan BlackholeGracePeriod = TimeSpan.FromSeconds(30);

        private StubHttpServer _stub;
        private PlatformClient _platforms;
        private byte[] _rom;
        private byte[] _torrent;

        [OneTimeSetUp]
        public void StartStubs()
        {
            _rom = BuildRom();
            _torrent = BuildTorrent(RomFileName, _rom);

            _stub = new StubHttpServer()
                .Route("/thegamesdb/", TheGamesDb)
                .Route("/torznab/download/", _ => new StubResponse { ContentType = "application/x-bittorrent", Body = _torrent })
                .Route("/torznab/api", Torznab)
                .Start();

            _platforms = new PlatformClient(RestClientV1, ApiKey);
        }

        [OneTimeTearDown]
        public void StopStubs()
        {
            _stub?.Dispose();
        }

        [Test]
        public void should_take_a_game_from_metadata_search_to_an_organised_rom_in_the_library()
        {
            var stopwatch = Stopwatch.StartNew();
            var rootFolderPath = GameRootFolder;
            var torrentFolder = GetTempDirectory("Download", "TorrentBlackhole", "Torrents");
            var watchFolder = GetTempDirectory("Download", "TorrentBlackhole", "Watch");

            // 1. Configure a metadata provider: TheGamesDB, pointed at the stub.
            ConfigureTheGamesDb();

            // 2. Search for the game.
            var lookup = Games.Lookup(GameTitle);
            var result = lookup.Should().ContainSingle(r => r.SourceId == TheGamesDbId).Subject;
            result.Title.Should().Be(GameTitle);
            result.Source.Should().Be(ExternalIdSources.TheGamesDb);
            result.GameId.Should().BeNull();

            // 3 & 4. Pick the game and its platform: the lookup maps TheGamesDB's platform id to Gamarr's Master System.
            result.Platforms.Should().ContainSingle(p => p.PlatformId == PlatformId);
            var platform = _platforms.Get(PlatformId);
            platform.EmuDeckFolder.Should().Be("mastersystem");
            platform.FileExtensions.Should().Contain(".sms");

            // Add it on that platform, to an EmuDeck-layout root folder, unmonitored for now.
            var rootFolder = RootFolders.Post(new RootFolderResource { Path = rootFolderPath, Layout = LibraryLayout.EmuDeck });
            var qualityProfile = QualityProfiles.All().First();

            var added = Games.Add(new AddGameResource
            {
                Source = result.Source,
                SourceId = result.SourceId,
                Platforms = new List<AddPlatformReleaseOptions> { new() { PlatformId = PlatformId } },
                Monitored = false,
                QualityProfileId = qualityProfile.Id,
                RootFolderPath = rootFolder.Path,
                SearchOnAdd = false
            });

            added.Title.Should().Be(GameTitle);
            var platformRelease = added.PlatformReleases.Should().ContainSingle().Subject;
            platformRelease.PlatformId.Should().Be(PlatformId);
            platformRelease.FileCount.Should().Be(0);
            Games.Lookup(GameTitle).Single(r => r.SourceId == TheGamesDbId).GameId.Should().Be(added.Id);

            // 5. Configure monitoring: monitor the game and its Master System release.
            var game = Games.Get(added.Id);
            game.Monitored = true;
            Games.Put(game);

            var monitor = PlatformReleases.BuildRequest("monitor");
            monitor.Method = Method.PUT;
            monitor.AddJsonBody(new PlatformReleaseMonitorResource { Ids = new List<int> { platformRelease.Id }, Monitored = true });
            PlatformReleases.Execute(monitor, HttpStatusCode.Accepted);

            Games.Get(added.Id).Monitored.Should().BeTrue();
            PlatformReleases.Get(platformRelease.Id).Monitored.Should().BeTrue();

            // The test download client and indexer.
            ConfigureTorrentBlackhole(torrentFolder, watchFolder);
            var indexerId = ConfigureTorznab();

            // 6. Search the indexer for the release.
            var releases = Releases.Search(platformRelease.Id);
            _stub.Requests.Should().Contain(r => r.StartsWith("/torznab/api?t=search") && r.Contains("q=Gamarr"));

            // 7. Select the matching release.
            var release = releases.Should().ContainSingle(r => r.Guid == ReleaseGuid).Subject;
            release.IndexerId.Should().Be(indexerId);
            release.PlatformReleaseId.Should().Be(platformRelease.Id);
            release.ParsedPlatformId.Should().Be(PlatformId);
            release.Approved.Should().BeTrue("the release should be accepted, but was rejected: {0}", string.Join("; ", release.Rejections ?? new List<string>()));

            // 8. Download it through the test client: Gamarr fetches the .torrent and drops it in the blackhole.
            Releases.Grab(release);

            var torrentFile = Path.Combine(torrentFolder, ReleaseTitle + ".torrent");
            WaitFor("the grabbed .torrent in the blackhole folder", () => File.Exists(torrentFile), TimeSpan.FromSeconds(10));
            File.ReadAllBytes(torrentFile).Should().Equal(_torrent);

            // The torrent client "finishes" the download into its watch folder.
            var downloadFolder = Path.Combine(watchFolder, ReleaseTitle);
            Directory.CreateDirectory(downloadFolder);
            File.WriteAllBytes(Path.Combine(downloadFolder, RomFileName), _rom);

            var downloadedAt = DateTime.UtcNow;

            // While the blackhole waits for the files to settle, the download shows on the queue against the game.
            var queued = WaitFor("the download on the queue",
                () =>
                {
                    RefreshDownloads();
                    return Queue.GetPaged(1, 10, "timeleft", "ascending").Records.FirstOrDefault(q => q.Title == ReleaseTitle);
                },
                TimeSpan.FromSeconds(15));

            queued.GameId.Should().Be(added.Id);
            queued.PlatformReleaseId.Should().Be(platformRelease.Id);
            queued.GameRequested.Should().BeTrue();

            // 9 & 10. Import the ROM and organise it: <root>/<EmuDeck folder>/<file> for an EmuDeck root folder.
            var imported = WaitFor("the ROM to be imported",
                () =>
                {
                    if (DateTime.UtcNow - downloadedAt >= BlackholeGracePeriod)
                    {
                        RefreshDownloads();
                    }

                    var current = PlatformReleases.Get(platformRelease.Id);
                    return current.FileCount > 0 ? current : null;
                },
                BlackholeGracePeriod + TimeSpan.FromSeconds(30),
                TimeSpan.FromSeconds(1));

            var expectedPath = Path.Combine(rootFolderPath, platform.EmuDeckFolder, RomFileName);

            File.Exists(expectedPath).Should().BeTrue($"the ROM should be organised into {expectedPath}");
            File.ReadAllBytes(expectedPath).Should().Equal(_rom);
            Directory.Exists(downloadFolder).Should().BeFalse("a writable blackhole download is moved, not copied");

            // 11. It shows as available in the library.
            imported.FileCount.Should().Be(1);
            imported.Status.Should().Be(GameStatus.Available);
            imported.SizeOnDisk.Should().Be(_rom.Length);
            imported.Files.Should().ContainSingle().Which.RelativePath.Should().Be(RomFileName);

            var libraryGame = Games.All().Single(g => g.Id == added.Id);
            libraryGame.Statistics.FileCount.Should().Be(1);
            libraryGame.Statistics.AvailablePlatformCount.Should().Be(1);
            libraryGame.PlatformReleases.Single().Path.Should().Be(Path.GetDirectoryName(expectedPath));

            WaitFor("the queue to clear",
                () =>
                {
                    RefreshDownloads();
                    return Queue.GetPaged(1, 10, "timeleft", "ascending").Records.All(q => q.Title != ReleaseTitle);
                },
                TimeSpan.FromSeconds(10));

            TestContext.Progress.WriteLine($"Gamarr workflow completed in {stopwatch.Elapsed.TotalSeconds:0.0}s");
        }

        [Test]
        public void should_import_an_existing_collection_found_by_a_library_scan()
        {
            ConfigureTheGamesDb();

            // An existing EmuDeck-style collection: one cartridge in the Master System folder.
            var rootFolderPath = GetTempDirectory("ExistingLibrary");
            var romFolder = Path.Combine(rootFolderPath, "mastersystem");
            Directory.CreateDirectory(romFolder);
            File.WriteAllBytes(Path.Combine(romFolder, ScanRomFileName), BuildRom());
            RootFolders.Post(new RootFolderResource { Path = rootFolderPath, Layout = LibraryLayout.EmuDeck });

            Commands.PostAndWait(new LibraryScanCommand { RootFolderPath = rootFolderPath });

            var reportRequest = new RestRequest("libraryscan");
            reportRequest.AddQueryParameter("rootFolderPath", rootFolderPath);
            var reportResponse = RestClientV1.Execute(reportRequest);
            reportResponse.StatusCode.Should().Be(HttpStatusCode.OK);

            using var report = JsonDocument.Parse(reportResponse.Content);
            var candidate = report.RootElement.GetProperty("candidates").EnumerateArray().Should().ContainSingle().Subject;
            candidate.GetProperty("title").GetString().Should().Be(ScanGameTitle);
            candidate.GetProperty("platformId").GetString().Should().Be(PlatformId);
            candidate.GetProperty("status").GetString().Should().BeEquivalentTo("matched");
            candidate.GetProperty("match").GetProperty("sourceId").GetString().Should().Be(ScanTheGamesDbId);

            // Import it: the game is added on the Master System with the file already in place.
            Commands.PostAndWait(new LibraryImportCommand
            {
                RootFolderPath = rootFolderPath,
                QualityProfileId = QualityProfiles.All().First().Id,
                Items = new List<LibraryImportItem> { new() { CandidateId = candidate.GetProperty("id").GetString() } }
            });

            var game = Games.All().Should().ContainSingle(g => g.Title == ScanGameTitle).Subject;
            var release = game.PlatformReleases.Should().ContainSingle().Subject;
            release.PlatformId.Should().Be(PlatformId);
            release.Status.Should().Be(GameStatus.Available);
            release.FileCount.Should().Be(1);
            release.Path.Should().Be(romFolder);

            // The file stays where it is: scanning never moves an existing collection.
            File.Exists(Path.Combine(romFolder, ScanRomFileName)).Should().BeTrue();
        }

        private void ConfigureTheGamesDb()
        {
            var source = MetadataSources.All().FirstOrDefault(s => s.Implementation == "TheGamesDb") ??
                         MetadataSources.Schema().First(s => s.Implementation == "TheGamesDb");

            source.Name = "TheGamesDB (stub)";
            source.EnableSearch = true;
            source.EnableRefresh = true;
            source.Priority = 1;
            SetField(source.Fields, "apiKey", "integration-test");
            SetField(source.Fields, "apiUrl", _stub.BaseUrl + "/thegamesdb");

            var saved = source.Id == 0 ? MetadataSources.Post(source) : MetadataSources.Put(source);

            saved.EnableSearch.Should().BeTrue();

            // Only the stub may answer searches.
            foreach (var other in MetadataSources.All().Where(s => s.Id != saved.Id && (s.EnableSearch || s.EnableRefresh)))
            {
                other.EnableSearch = false;
                other.EnableRefresh = false;
                MetadataSources.Put(other);
            }
        }

        private int ConfigureTorznab()
        {
            var schema = Indexers.Schema().First(i => i.Implementation == "Torznab");

            schema.Name = "Torznab (stub)";
            schema.EnableRss = false;
            schema.EnableAutomaticSearch = true;
            schema.EnableInteractiveSearch = true;
            SetField(schema.Fields, "baseUrl", _stub.BaseUrl + "/torznab");
            SetField(schema.Fields, "apiPath", "/api");
            SetField(schema.Fields, "apiKey", "integration-test");
            SetField(schema.Fields, "categories", new[] { 1000 });

            return Indexers.Post(schema).Id;
        }

        private void ConfigureTorrentBlackhole(string torrentFolder, string watchFolder)
        {
            var schema = DownloadClients.Schema().First(c => c.Implementation == "TorrentBlackhole");

            schema.Enable = true;
            schema.Name = "Test TorrentBlackhole";
            SetField(schema.Fields, "torrentFolder", torrentFolder);
            SetField(schema.Fields, "watchFolder", watchFolder);
            SetField(schema.Fields, "readOnly", false);

            DownloadClients.Post(schema);
        }

        private void RefreshDownloads()
        {
            Commands.PostAndWait(new RefreshMonitoredDownloadsCommand());
        }

        private static void SetField(List<Field> fields, string name, object value)
        {
            fields.Should().Contain(f => f.Name == name, "the provider should have a '{0}' setting", name);
            fields.First(f => f.Name == name).Value = value;
        }

        private static T WaitFor<T>(string what, Func<T> poll, TimeSpan timeout, TimeSpan? interval = null)
        {
            var stopwatch = Stopwatch.StartNew();

            while (true)
            {
                var value = poll();

                if (value is bool done ? done : value != null)
                {
                    return value;
                }

                if (stopwatch.Elapsed > timeout)
                {
                    Assert.Fail($"Timed out after {timeout.TotalSeconds:0}s waiting for {what}");
                }

                Thread.Sleep(interval ?? TimeSpan.FromMilliseconds(250));
            }
        }

        // TheGamesDB API: a made-up homebrew game on the Master System, and the lookup tables it refers to.
        private StubResponse TheGamesDb(HttpListenerRequest request)
        {
            var path = request.Url.AbsolutePath.Substring("/thegamesdb".Length);

            switch (path)
            {
                case "/v1.1/Games/ByGameName":
                    var name = request.QueryString["name"] ?? string.Empty;

                    if (name.Contains("Scan", StringComparison.OrdinalIgnoreCase))
                    {
                        return Json(ScanGameJson());
                    }

                    return Json(name.Contains("Gamarr", StringComparison.OrdinalIgnoreCase) ? GamesJson() : EmptyGamesJson());
                case "/v1/Games/ByGameID":
                    var id = request.QueryString["id"];
                    return Json(id == TheGamesDbId ? GamesJson() : id == ScanTheGamesDbId ? ScanGameJson() : EmptyGamesJson());
                case "/v1/Platforms/ByPlatformID":
                    return Json("{\"code\":200,\"status\":\"Success\",\"data\":{\"count\":1,\"platforms\":{\"35\":{\"id\":35,\"name\":\"Sega Master System\",\"alias\":\"sega-master-system\"}}}}");
                case "/v1/Developers":
                    return Json("{\"code\":200,\"data\":{\"developers\":{\"9001\":{\"id\":9001,\"name\":\"Gamarr Test Studio\"}}}}");
                case "/v1/Publishers":
                    return Json("{\"code\":200,\"data\":{\"publishers\":{\"9002\":{\"id\":9002,\"name\":\"Gamarr Homebrew\"}}}}");
                case "/v1/Genres":
                    return Json("{\"code\":200,\"data\":{\"genres\":{\"1\":{\"id\":1,\"name\":\"Action\"}}}}");
                default:
                    return new StubResponse { StatusCode = 404 };
            }
        }

        private static string GamesJson()
        {
            return "{\"code\":200,\"status\":\"Success\",\"data\":{\"count\":1,\"games\":[{" +
                   $"\"id\":{TheGamesDbId},\"game_title\":\"{GameTitle}\",\"release_date\":\"2026-01-15\",\"platform\":{TheGamesDbMasterSystem}," +
                   "\"players\":1,\"overview\":\"A made-up homebrew cartridge used by Gamarr's integration tests.\"," +
                   "\"developers\":[9001],\"publishers\":[9002],\"genres\":[1],\"alternates\":[\"Gamarr Test Cartridge\"]" +
                   "}]},\"include\":{}}";
        }

        private static string ScanGameJson()
        {
            return "{\"code\":200,\"status\":\"Success\",\"data\":{\"count\":1,\"games\":[{" +
                   $"\"id\":{ScanTheGamesDbId},\"game_title\":\"{ScanGameTitle}\",\"release_date\":\"2026-02-01\",\"platform\":{TheGamesDbMasterSystem}," +
                   "\"players\":1,\"overview\":\"A made-up homebrew cartridge found by Gamarr's library scan test.\"," +
                   "\"developers\":[9001],\"publishers\":[9002],\"genres\":[1],\"alternates\":[]" +
                   "}]},\"include\":{}}";
        }

        private static string EmptyGamesJson()
        {
            return "{\"code\":200,\"status\":\"Success\",\"data\":{\"count\":0,\"games\":[]}}";
        }

        // Torznab: capabilities, and a search feed with one release whose .torrent the stub serves.
        private StubResponse Torznab(HttpListenerRequest request)
        {
            var type = request.QueryString["t"];

            if (type == "caps")
            {
                return Xml("<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
                           "<caps><server title=\"Gamarr stub\"/><limits default=\"100\" max=\"100\"/>" +
                           "<searching><search available=\"yes\" supportedParams=\"q\"/><tv-search available=\"no\"/><movie-search available=\"no\"/></searching>" +
                           "<categories><category id=\"1000\" name=\"Console\"/><category id=\"4000\" name=\"PC\"/></categories></caps>");
            }

            var offset = int.TryParse(request.QueryString["offset"], out var o) ? o : 0;
            var query = request.QueryString["q"] ?? string.Empty;
            var items = new StringBuilder();

            // The recent feed (no query, used when the indexer is saved) and searches for the game return the release.
            if (offset == 0 && (query.Length == 0 || query.Contains("Gamarr", StringComparison.OrdinalIgnoreCase)))
            {
                var link = $"{_stub.BaseUrl}/torznab/download/{ReleaseGuid}.torrent";

                items.Append("<item>")
                     .Append($"<title>{WebUtility.HtmlEncode(ReleaseTitle)}</title>")
                     .Append($"<guid>{ReleaseGuid}</guid>")
                     .Append($"<link>{link}</link>")
                     .Append($"<comments>{_stub.BaseUrl}/torznab/details/{ReleaseGuid}</comments>")
                     .Append($"<pubDate>{DateTime.UtcNow.AddHours(-2):R}</pubDate>")
                     .Append($"<size>{_rom.Length}</size>")
                     .Append($"<enclosure url=\"{link}\" length=\"{_rom.Length}\" type=\"application/x-bittorrent\"/>")
                     .Append("<torznab:attr name=\"category\" value=\"1000\"/>")
                     .Append("<torznab:attr name=\"seeders\" value=\"25\"/>")
                     .Append("<torznab:attr name=\"peers\" value=\"30\"/>")
                     .Append("</item>");
            }

            return Xml("<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
                       "<rss version=\"2.0\" xmlns:atom=\"http://www.w3.org/2005/Atom\" xmlns:torznab=\"http://torznab.com/schemas/2015/feed\">" +
                       $"<channel><title>Gamarr stub</title>{items}</channel></rss>");
        }

        private static StubResponse Json(string body) => StubResponse.Text(body, "application/json");

        private static StubResponse Xml(string body) => StubResponse.Text(body, "application/rss+xml");

        // A synthetic 32 KiB Master System image: a byte pattern and a "TMR SEGA" header, not a real game.
        private static byte[] BuildRom()
        {
            var rom = new byte[32 * 1024];

            for (var i = 0; i < rom.Length; i++)
            {
                rom[i] = (byte)((i * 31) ^ (i >> 8));
            }

            Encoding.ASCII.GetBytes("GAMARR TEST CART").CopyTo(rom, 0x100);
            Encoding.ASCII.GetBytes("TMR SEGA").CopyTo(rom, 0x7FF0);

            return rom;
        }

        // A minimal single-file .torrent for the ROM (bencoded, keys in sorted order).
        private static byte[] BuildTorrent(string fileName, byte[] content)
        {
            const int pieceLength = 16 * 1024;

            var pieces = new MemoryStream();

            for (var offset = 0; offset < content.Length; offset += pieceLength)
            {
                var hash = SHA1.HashData(content.AsSpan(offset, Math.Min(pieceLength, content.Length - offset)));
                pieces.Write(hash, 0, hash.Length);
            }

            var output = new MemoryStream();

            void Write(string s)
            {
                var bytes = Encoding.UTF8.GetBytes(s);
                output.Write(bytes, 0, bytes.Length);
            }

            void WriteString(string s) => Write($"{Encoding.UTF8.GetByteCount(s)}:{s}");

            var name = Path.GetFileNameWithoutExtension(fileName);

            Write("d");
            WriteString("announce");
            WriteString("http://127.0.0.1/announce");
            WriteString("info");
            Write("d");
            WriteString("files");
            Write("l");
            Write($"d6:lengthi{content.Length}e4:pathl");
            WriteString(fileName);
            Write("ee");
            Write("e");
            WriteString("name");
            WriteString(name);
            WriteString("piece length");
            Write($"i{pieceLength}e");
            WriteString("pieces");
            Write($"{pieces.Length}:");
            pieces.WriteTo(output);
            Write("e");
            Write("e");

            return output.ToArray();
        }
    }
}
