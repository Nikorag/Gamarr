using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Download;
using NzbDrone.Core.Download.Clients.Direct;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Platforms;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.Download.DownloadClientTests.Direct
{
    [TestFixture]
    public class DirectDownloadFixture : DownloadClientFixtureBase<DirectDownload>
    {
        private const string RomsFunPage = "https://romsfun.com/download/zelda-1857";

        private string _downloadFolder;

        private sealed class StubHttpMessageHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;

            public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
            {
                _handler = (req, _) => Task.FromResult(handler(req));
            }

            public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
            {
                _handler = handler;
            }

            public List<HttpRequestMessage> Requests { get; } = new();

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests.Add(request);
                return _handler(request, cancellationToken);
            }
        }

        [SetUp]
        public void Setup()
        {
            Mocker.SetConstant<IGameReleaseParser>(new GameReleaseParser(Mocker.Resolve<PlatformRegistry>()));
            _downloadFolder = Path.Combine(Path.GetTempPath(), "gamarr-direct-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_downloadFolder);

            Subject.Definition = new DownloadClientDefinition
            {
                Id = 7,
                Name = "Direct Client",
                Settings = new DirectDownloadSettings
                {
                    DownloadFolder = _downloadFolder,
                    MaxParallelDownloads = 2
                }
            };
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_downloadFolder))
            {
                Directory.Delete(_downloadFolder, true);
            }
        }

        private DirectDownloadSettings ClientSettings => (DirectDownloadSettings)Subject.Definition.Settings;

        private RemoteGame GameWith(string title, string url, long size = 0)
        {
            var game = CreateRemoteGame();
            game.Release.Title = title;
            game.Release.DownloadUrl = url;
            game.Release.Size = size;
            return game;
        }

        private static HttpResponseMessage BytesResponse(string content, HttpStatusCode status = HttpStatusCode.OK) =>
            new(status) { Content = new ByteArrayContent(Encoding.UTF8.GetBytes(content)) };

        private static HttpResponseMessage JsonResponse(string json, HttpStatusCode status = HttpStatusCode.OK) =>
            new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

        private static HttpResponseMessage RedirectResponse(HttpStatusCode status, string location)
        {
            var response = new HttpResponseMessage(status);
            if (location != null)
            {
                response.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
            }

            return response;
        }

        [Test]
        public void should_expose_expected_metadata_and_status()
        {
            Subject.Name.Should().Be("Direct Download");
            Subject.Protocol.Should().Be(DownloadProtocol.Direct);

            var status = Subject.GetStatus();
            status.IsLocalhost.Should().BeTrue();
            status.OutputRootFolders.Should().ContainSingle(p => p.FullPath == _downloadFolder);
        }

        [Test]
        public void test_should_validate_folder()
        {
            Mocker.GetMock<IDiskProvider>().Setup(d => d.FolderExists(_downloadFolder)).Returns(true);
            Mocker.GetMock<IDiskProvider>().Setup(d => d.FolderWritable(_downloadFolder)).Returns(true);

            Subject.Test().IsValid.Should().BeTrue();
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("ftp://archive.org/file.zip")]
        [TestCase("not-a-url")]
        public void download_should_reject_invalid_urls(string url)
        {
            Assert.ThrowsAsync<InvalidOperationException>(() => Subject.Download(GameWith("Bad", url), CreateIndexer()));
        }

        [Test]
        public void download_should_reject_disallowed_host()
        {
            Assert.ThrowsAsync<InvalidOperationException>(() => Subject.Download(GameWith("Bad", "https://evil.example/game.zip"), CreateIndexer()));
        }

        [Test]
        public async Task download_should_complete_transfer_and_report_item()
        {
            Subject.TestMessageHandler = new StubHttpMessageHandler(_ => BytesResponse("payload-data"));

            var id = await Subject.Download(GameWith("Cool:Game?", "https://sub.dlpsgame.com/game.bin", 12), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            var item = Subject.GetItems().Single();
            VerifyCompleted(item);
            item.DownloadId.Should().Be(id);
            item.Category.Should().Be(DirectDownload.Category);
            item.Title.Should().Be("Cool:Game?");
            item.TotalSize.Should().Be(12);
            item.CanMoveFiles.Should().BeTrue();
            item.CanBeRemoved.Should().BeTrue();
            Path.GetFileName(item.OutputPath.FullPath).Should().Be("Cool Game.bin");
            File.ReadAllText(item.OutputPath.FullPath).Should().Be("payload-data");
        }

        [Test]
        public async Task download_should_sanitize_filename_edge_cases()
        {
            Subject.TestMessageHandler = new StubHttpMessageHandler(_ => BytesResponse("ok"));

            await Subject.Download(GameWith("..", "https://dlpsgame.com/1.bin"), CreateIndexer());
            await Subject.Download(GameWith(new string('A', 200), "https://dlpsgame.com/2.bin"), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            var items = Subject.GetItems().ToList();
            items.Should().Contain(i => Path.GetFileName(i.OutputPath.FullPath) == "default.bin");
            items.Should().Contain(i => Path.GetFileName(i.OutputPath.FullPath).Length == 140);
        }

        [TestCase(".", "default")]
        [TestCase("download.json", "default")]
        [TestCase("Back\\Slash", "Back Slash")]
        [TestCase("Super Mario Bros.", "Super Mario Bros.")]
        [TestCase("Spy vs. Spy (NES)", "Spy vs. Spy (NES)")]
        public async Task download_should_use_safe_filename(string title, string expected)
        {
            Subject.TestMessageHandler = new StubHttpMessageHandler(_ => BytesResponse("ok"));

            await Subject.Download(GameWith(title, "https://dlpsgame.com/1.bin"), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            var item = Subject.GetItems().Single();
            VerifyCompleted(item);
            Path.GetFileName(item.OutputPath.FullPath).Should().Be(expected + ".bin");
        }

        [Test]
        public async Task download_should_fetch_directly_from_static_romsgames_host()
        {
            var stub = new StubHttpMessageHandler(_ => BytesResponse("rom-bytes"));
            Subject.TestMessageHandler = stub;

            await Subject.Download(GameWith("Static", "https://static.romsgames.net/rom.zip"), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            var item = Subject.GetItems().Single();
            VerifyCompleted(item);
            File.ReadAllText(item.OutputPath.FullPath).Should().Be("rom-bytes");
            var request = stub.Requests.Should().ContainSingle(r => r.Method == HttpMethod.Get).Subject;
            request.Headers.Referrer.Should().Be(new Uri("https://www.romsgames.net/"));
        }

        [Test]
        public async Task download_should_send_romsgames_page_referer_to_static_host()
        {
            Uri staticReferer = null;
            Subject.TestMessageHandler = new StubHttpMessageHandler(req =>
            {
                if (req.RequestUri.Host == "www.romsgames.net" && req.Method == HttpMethod.Get)
                {
                    return BytesResponse(@"<form id=""download-form"" action=""/api/dl""></form><button data-media-id=""99""></button>");
                }

                if (req.RequestUri.Host == "www.romsgames.net" && req.Method == HttpMethod.Post)
                {
                    return JsonResponse(@"{ ""downloadUrl"": ""https://static.romsgames.net/abc/output.bin"" }");
                }

                staticReferer = req.Headers.Referrer;
                return BytesResponse("rom-zip-bytes");
            });

            await Subject.Download(GameWith("Rom", "https://www.romsgames.net/sega-genesis-rom-california-games/"), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            var item = Subject.GetItems().Single();
            VerifyCompleted(item);
            staticReferer.Should().Be(new Uri("https://www.romsgames.net/sega-genesis-rom-california-games/"));
        }

        [Test]
        public async Task download_should_report_server_error_and_keep_response_readable()
        {
            Subject.TestMessageHandler = new StubHttpMessageHandler(_ => BytesResponse("server exploded", HttpStatusCode.InternalServerError));

            await Subject.Download(GameWith("Broken", "https://dlpsgame.com/broken.bin"), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            var item = Subject.GetItems().Single();
            VerifyFailed(item);
            item.Message.Should().Contain("500");

            // The failed request is logged with its response body as a warning, then the download fails with an error.
            ExceptionVerification.ExpectedWarns(1);
            ExceptionVerification.ExpectedErrors(1);
        }

        [TestCase("attachment; filename=\"game.zip\"", "https://dlpsgame.com/output.bin", "Game.zip")]
        [TestCase(null, "https://dlpsgame.com/files/game.7z?key=1", "Game.7z")]
        [TestCase(null, "https://dlpsgame.com/get.php", "Game")]
        [TestCase(null, "https://dlpsgame.com/get", "Game")]
        public async Task download_should_take_extension_from_server_or_url(string disposition, string url, string expected)
        {
            Subject.TestMessageHandler = new StubHttpMessageHandler(_ =>
            {
                var response = BytesResponse("ok");
                if (disposition != null)
                {
                    response.Content.Headers.ContentDisposition = ContentDispositionHeaderValue.Parse(disposition);
                }

                return response;
            });

            await Subject.Download(GameWith("Game", url), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            var item = Subject.GetItems().Single();
            VerifyCompleted(item);
            Path.GetFileName(item.OutputPath.FullPath).Should().Be(expected);
            File.Exists(item.OutputPath.FullPath).Should().BeTrue();
        }

        // A ".bin" name (as RomsGames gives 7-Zip archives) or no extension at all is replaced by the file's signature.
        [TestCase("7z", "https://static.romsgames.net/abc/output.bin", "Game.7z")]
        [TestCase("rar", "https://dlpsgame.com/output.bin", "Game.rar")]
        [TestCase("iso", "https://dlpsgame.com/get", "Game.iso")]
        [TestCase("zip", "https://dlpsgame.com/output.bin", "Game.zip")]
        [TestCase("other", "https://dlpsgame.com/output.bin", "Game.bin")]
        public async Task download_should_name_file_from_its_signature(string kind, string url, string expected)
        {
            var content = new byte[0x9000];
            var signature = kind switch
            {
                "7z" => new byte[] { 0x37, 0x7A, 0xBC, 0xAF, 0x27, 0x1C, 0x00, 0x04 },
                "rar" => new byte[] { 0x52, 0x61, 0x72, 0x21, 0x1A, 0x07, 0x01, 0x00 },
                "zip" => new byte[] { 0x50, 0x4B, 0x03, 0x04 },
                _ => Array.Empty<byte>()
            };
            signature.CopyTo(content, 0);
            if (kind == "iso")
            {
                new byte[] { 0x01, 0x43, 0x44, 0x30, 0x30, 0x31 }.CopyTo(content, 0x8000);
            }

            Subject.TestMessageHandler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) });

            await Subject.Download(GameWith("Game", url), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            var item = Subject.GetItems().Single();
            VerifyCompleted(item);
            Path.GetFileName(item.OutputPath.FullPath).Should().Be(expected);
        }

        [Test]
        public async Task download_should_fail_when_fewer_bytes_arrive_than_announced()
        {
            Subject.TestMessageHandler = new StubHttpMessageHandler(_ =>
            {
                var response = BytesResponse("short");
                response.Content.Headers.ContentLength = 100;
                return response;
            });

            await Subject.Download(GameWith("Truncated", "https://dlpsgame.com/1.bin"), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            var item = Subject.GetItems().Single();
            VerifyFailed(item);
            item.Message.Should().Contain("incomplete");
            ExceptionVerification.ExpectedErrors(1);
        }

        [Test]
        public async Task download_should_follow_relative_and_allowed_redirects()
        {
            var stub = new StubHttpMessageHandler(req =>
            {
                if (req.RequestUri.AbsolutePath == "/start")
                {
                    return RedirectResponse(HttpStatusCode.Found, "/next");
                }

                if (req.RequestUri.AbsolutePath == "/next")
                {
                    return RedirectResponse(HttpStatusCode.PermanentRedirect, "https://archive.org/final");
                }

                return BytesResponse("final-bytes");
            });
            Subject.TestMessageHandler = stub;

            await Subject.Download(GameWith("Redirected", "https://dlpsgame.com/start"), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            var item = Subject.GetItems().Single();
            VerifyCompleted(item);
            File.ReadAllText(item.OutputPath.FullPath).Should().Be("final-bytes");
            stub.Requests.Should().HaveCount(3);
        }

        [Test]
        public async Task download_should_fail_on_missing_redirect_location_or_too_many_redirects_or_disallowed_redirect()
        {
            Subject.TestMessageHandler = new StubHttpMessageHandler(_ => RedirectResponse(HttpStatusCode.Found, null));
            await Subject.Download(GameWith("NoLoc", "https://dlpsgame.com/noloc"), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            Subject.TestMessageHandler = new StubHttpMessageHandler(_ => RedirectResponse(HttpStatusCode.Found, "https://blocked.example/file"));
            await Subject.Download(GameWith("BlockedRedir", "https://dlpsgame.com/blocked"), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            Subject.TestMessageHandler = new StubHttpMessageHandler(_ => RedirectResponse(HttpStatusCode.TemporaryRedirect, "https://dlpsgame.com/loop"));
            await Subject.Download(GameWith("Loop", "https://dlpsgame.com/loop"), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            var items = Subject.GetItems().ToList();
            items.Single(i => i.Title == "NoLoc").Message.Should().Contain("location");
            items.Single(i => i.Title == "BlockedRedir").Message.Should().Contain("not an allowed download host");
            items.Single(i => i.Title == "Loop").Message.Should().Contain("Too many redirects");
            items.Should().OnlyContain(i => i.Status == DownloadItemStatus.Failed);
            ExceptionVerification.ExpectedErrors(3);
        }

        [Test]
        public async Task download_should_resume_partial_content_with_range_header()
        {
            var id = Guid.NewGuid().ToString("N");
            var folder = Path.Combine(_downloadFolder, id);
            Directory.CreateDirectory(folder);
            await File.WriteAllTextAsync(Path.Combine(folder, "Game.part"), "hello ");
            await File.WriteAllTextAsync(
                Path.Combine(folder, "download.json"),
                JsonSerializer.Serialize(new
                {
                    Id = id,
                    Title = "Game",
                    Url = "https://dlpsgame.com/game.bin",
                    FileName = "Game",
                    TotalSize = 11L,
                    Status = DownloadItemStatus.Queued
                }));

            var stub = new StubHttpMessageHandler(req =>
            {
                req.Headers.Range.Ranges.Single().From.Should().Be(6);
                var response = BytesResponse("world", HttpStatusCode.PartialContent);
                response.Content.Headers.ContentRange = new ContentRangeHeaderValue(6, 10, 11);
                return response;
            });
            Subject.TestMessageHandler = stub;

            Subject.GetItems().ToList();
            await Subject.WaitForTransfersAsync();

            var item = Subject.GetItems().Single();
            VerifyCompleted(item);
            item.TotalSize.Should().Be(11);
            File.ReadAllText(item.OutputPath.FullPath).Should().Be("hello world");
        }

        [Test]
        public async Task download_should_overwrite_part_file_when_server_ignores_range()
        {
            var id = Guid.NewGuid().ToString("N");
            var folder = Path.Combine(_downloadFolder, id);
            Directory.CreateDirectory(folder);
            await File.WriteAllTextAsync(Path.Combine(folder, "Game.part"), "stale");
            await File.WriteAllTextAsync(
                Path.Combine(folder, "download.json"),
                JsonSerializer.Serialize(new
                {
                    Id = id,
                    Title = "Game",
                    Url = "https://dlpsgame.com/game.bin",
                    FileName = "Game",
                    TotalSize = 0L,
                    Status = DownloadItemStatus.Downloading
                }));

            Subject.TestMessageHandler = new StubHttpMessageHandler(_ => BytesResponse("fresh"));

            Subject.GetItems().ToList();
            await Subject.WaitForTransfersAsync();

            var item = Subject.GetItems().Single();
            VerifyCompleted(item);
            File.ReadAllText(item.OutputPath.FullPath).Should().Be("fresh");
        }

        [Test]
        public async Task download_should_resolve_archive_org_and_romsgames_urls()
        {
            Subject.TestMessageHandler = new StubHttpMessageHandler(req =>
            {
                if (req.RequestUri.Host == "archive.org" && req.RequestUri.AbsolutePath.StartsWith("/metadata/"))
                {
                    return JsonResponse(@"{ ""files"": [{ ""name"": ""meta.xml"" }, { ""name"": ""item.torrent"" }, { ""name"": ""My Game.zip"" }] }");
                }

                if (req.RequestUri.Host == "www.romsgames.net" && req.Method == HttpMethod.Get)
                {
                    return BytesResponse(@"<form id=""download-form"" action=""/api/dl""></form><button data-media-id=""99""></button>");
                }

                if (req.RequestUri.Host == "www.romsgames.net" && req.Method == HttpMethod.Post)
                {
                    return JsonResponse(@"{ ""downloadUrl"": ""https://dlpsgame.com/rom.zip"" }");
                }

                return BytesResponse("from-" + req.RequestUri.AbsolutePath);
            });

            await Subject.Download(GameWith("Arch", "https://archive.org/metadata/my-item"), CreateIndexer());
            await Subject.Download(GameWith("Rom", "https://www.romsgames.net/nintendo-rom-demo/"), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            var items = Subject.GetItems().ToList();
            items.Should().HaveCount(2);
            items.Should().OnlyContain(i => i.Status == DownloadItemStatus.Completed);
            File.ReadAllText(items.Single(i => i.Title == "Arch").OutputPath.FullPath).Should().Be("from-/download/my-item/My%20Game.zip");
            File.ReadAllText(items.Single(i => i.Title == "Rom").OutputPath.FullPath).Should().Be("from-/rom.zip");
        }

        private static HttpResponseMessage CloudflareChallenge()
        {
            var response = BytesResponse("<!DOCTYPE html><html><head><title>Just a moment...</title></head></html>", HttpStatusCode.Forbidden);
            response.Headers.TryAddWithoutValidation("cf-mitigated", "challenge");
            return response;
        }

        // The RomsFun pages and ticket responses, by request. Mirror pages are shown as the browser leaves them once the
        // page's script has fetched the link (rendered), or as served (not rendered).
        private static string RomsFunBody(Uri uri, string postData, bool rendered = false, bool membersOnly = false)
        {
            if (uri.AbsolutePath == "/download/zelda-1857")
            {
                return @"<a href=""https://romsfun.com/download/zelda-1857/1"">Mirror 1</a><a href=""https://romsfun.com/download/zelda-1857/2"">Mirror 2</a>";
            }

            if (uri.AbsolutePath.StartsWith("/download/zelda-1857/"))
            {
                var link = membersOnly
                    ? @"<a href=""#"" id=""download-link"" data-rf-download="""" data-post=""1857"">Sign in</a>"
                    : rendered ? @"<a href=""https://romsfast.com/zelda.nds?e=1&amp;s=sig"" id=""download-link"">Download Now</a>" : string.Empty;
                return @"<div id=""download-container"" data-countdown=""0"" data-ajax-url=""/wp-admin/admin-ajax.php"">" + link + "</div>";
            }

            return postData.Contains("ticket=t1")
                ? @"{ ""success"": true, ""data"": { ""download_url"": ""https://romsfast.com/zelda.nds"" } }"
                : @"{ ""success"": true, ""data"": { ""ticket"": ""t1"", ""wait"": 0 } }";
        }

        private static HttpResponseMessage FlareSolverrResponse(HttpRequestMessage req, List<JsonElement> commands, bool membersOnly = false)
        {
            req.RequestUri.AbsolutePath.Should().Be("/v1");
            var command = JsonDocument.Parse(req.Content.ReadAsStringAsync().Result).RootElement.Clone();
            commands.Add(command);
            var cmd = command.GetProperty("cmd").GetString();
            if (cmd == "sessions.create")
            {
                return JsonResponse(@"{ ""status"": ""ok"", ""session"": ""s1"" }");
            }

            if (cmd == "sessions.destroy")
            {
                return JsonResponse(@"{ ""status"": ""ok"" }");
            }

            cmd.Should().Be("request.get");
            command.GetProperty("session").GetString().Should().Be("s1");
            var url = new Uri(command.GetProperty("url").GetString());
            var rendered = command.TryGetProperty("waitInSeconds", out _);
            return JsonResponse(JsonSerializer.Serialize(new
            {
                status = "ok",
                solution = new
                {
                    url = url.AbsoluteUri,
                    status = 200,
                    response = RomsFunBody(url, string.Empty, rendered, membersOnly),
                    userAgent = "SolverAgent/1.0",
                    cookies = new[] { new { name = "cf_clearance", value = "solved", domain = ".romsfun.com", expiry = 1900000000 } }
                }
            }));
        }

        [Test]
        public async Task download_should_resolve_challenged_romsfun_in_flaresolverr_browser()
        {
            ClientSettings.FlareSolverrUrl = "http://flaresolverr:8191/";
            var commands = new List<JsonElement>();
            Subject.TestMessageHandler = new StubHttpMessageHandler(req =>
            {
                if (req.RequestUri.Host == "flaresolverr")
                {
                    return FlareSolverrResponse(req, commands);
                }

                if (req.RequestUri.Host == "romsfun.com")
                {
                    return CloudflareChallenge();
                }

                req.RequestUri.Host.Should().Be("romsfast.com");
                req.RequestUri.Query.Should().Be("?e=1&s=sig");
                req.Headers.Referrer.Should().Be(new Uri("https://romsfun.com/download/zelda-1857/1"));
                return BytesResponse("rom-bytes");
            });

            await Subject.Download(GameWith("Zelda", RomsFunPage), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            var item = Subject.GetItems().Single();
            item.Message.Should().BeNull();
            item.Status.Should().Be(DownloadItemStatus.Completed);
            File.ReadAllText(item.OutputPath.FullPath).Should().Be("rom-bytes");

            commands.Select(c => c.GetProperty("cmd").GetString()).Should().Equal("sessions.create", "request.get", "request.get", "sessions.destroy");
            commands[1].GetProperty("url").GetString().Should().Be(RomsFunPage);
            commands[1].TryGetProperty("waitInSeconds", out _).Should().BeFalse();
            commands.Where(c => c.GetProperty("cmd").GetString() == "request.get").Should().OnlyContain(c => c.GetProperty("emulateMobile").GetBoolean());
            commands[2].GetProperty("url").GetString().Should().Be(RomsFunPage + "/1");
            commands[2].GetProperty("waitInSeconds").GetInt32().Should().Be(10);
            commands[2].GetProperty("maxTimeout").GetInt32().Should().Be(70000);
        }

        [Test]
        public async Task download_should_move_to_flaresolverr_when_ticket_request_is_challenged()
        {
            ClientSettings.FlareSolverrUrl = "http://flaresolverr:8191";
            var commands = new List<JsonElement>();
            var stub = new StubHttpMessageHandler(req =>
            {
                if (req.RequestUri.Host == "flaresolverr")
                {
                    return FlareSolverrResponse(req, commands);
                }

                if (req.RequestUri.Host == "romsfun.com")
                {
                    return req.Method == HttpMethod.Post ? CloudflareChallenge() : BytesResponse(RomsFunBody(req.RequestUri, string.Empty));
                }

                return BytesResponse("rom-bytes");
            });
            Subject.TestMessageHandler = stub;

            await Subject.Download(GameWith("Zelda", RomsFunPage), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            Subject.GetItems().Single().Status.Should().Be(DownloadItemStatus.Completed);
            stub.Requests.Where(r => r.Method == HttpMethod.Post && r.RequestUri.Host == "romsfun.com").Should().ContainSingle()
                .Which.Headers.Referrer.Should().Be(new Uri(RomsFunPage + "/1"));
            commands.Where(c => c.GetProperty("cmd").GetString() == "request.get").Should().ContainSingle()
                .Which.GetProperty("url").GetString().Should().Be(RomsFunPage + "/1");
        }

        [Test]
        public async Task download_should_report_members_only_romsfun_rom_after_one_mirror()
        {
            ClientSettings.FlareSolverrUrl = "http://flaresolverr:8191";
            var commands = new List<JsonElement>();
            Subject.TestMessageHandler = new StubHttpMessageHandler(req => req.RequestUri.Host == "flaresolverr"
                ? FlareSolverrResponse(req, commands, membersOnly: true)
                : CloudflareChallenge());

            await Subject.Download(GameWith("Members", RomsFunPage), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            var item = Subject.GetItems().Single();
            item.Status.Should().Be(DownloadItemStatus.Failed);
            item.Message.Should().Contain("signed-in members").And.Contain("phones").And.Contain("gamarr-flaresolverr");
            commands.Count(c => c.TryGetProperty("waitInSeconds", out _)).Should().Be(1);
            ExceptionVerification.ExpectedErrors(1);
        }

        // RomsFun's mirror table, as on the Phantom Hourglass page.
        private static string MirrorTable(params (string Name, string Type)[] rows) =>
            "<table><tbody>" + string.Concat(rows.Select((r, i) =>
                $@"<tr class=""odd:bg-gray-100""><td><a target=""_blank"" href=""https://romsfun.com/download/zelda-1857/{i + 1}"">{r.Name} <svg><path d=""M0""/></svg></a></td><td>{r.Type}</td><td>50 M</td></tr>")) + "</tbody></table>";

        private static readonly (string Name, string Type)[] PhantomHourglassMirrors =
        {
            ("Legend of Zelda The - Phantom Hourglass (Europe) (EnFrDeEsIt) (Demo) (Kiosk)", ""),
            ("Legend of Zelda The - Phantom Hourglass (Europe) (EnFrDeEsIt)", ""),
            ("Legend of Zelda The - Phantom Hourglass (USA) (Demo) (Kiosk)", ""),
            ("Legend of Zelda The - Phantom Hourglass (USA) (EnFrEs)", ""),
            ("Legend of Zelda The - Phantom Hourglass", "Spanish Translate"),
            ("Zeldaui Jeonseol - Monghwanui Moraesigye (Korea)", ""),
            ("Zelda no Densetsu - Mugen no Sunadokei (Japan)", "")
        };

        // Downloads from a RomsFun page with these mirrors and returns the mirror number the file came from. Mirrors
        // listed in `broken` have no download endpoint.
        private async Task<string> DownloadFromMirrors((string Name, string Type)[] mirrors, List<Region> preferredRegions, params int[] broken)
        {
            Subject.TestMessageHandler = new StubHttpMessageHandler(req =>
            {
                if (req.RequestUri.Host == "romsfast.com")
                {
                    return BytesResponse("mirror-" + req.RequestUri.AbsolutePath.Trim('/'));
                }

                if (req.RequestUri.AbsolutePath == "/download/zelda-1857")
                {
                    return BytesResponse(MirrorTable(mirrors));
                }

                if (req.Method == HttpMethod.Get)
                {
                    var number = int.Parse(req.RequestUri.Segments.Last());
                    return BytesResponse(broken.Contains(number) ? "<div>gone</div>" : @"<div data-ajax-url=""/wp-admin/admin-ajax.php"" data-countdown=""0""></div>");
                }

                // Ticket flow: the file comes from the mirror page named by the Referer.
                var post = req.Content.ReadAsStringAsync().Result;
                var mirror = req.Headers.Referrer.Segments.Last();
                return BytesResponse(post.Contains("ticket=")
                    ? $@"{{ ""success"": true, ""data"": {{ ""download_url"": ""https://romsfast.com/{mirror}"" }} }}"
                    : @"{ ""success"": true, ""data"": { ""ticket"": ""t1"", ""wait"": 0 } }");
            });

            var game = GameWith("Zelda", RomsFunPage);
            game.PlatformRelease = new PlatformRelease { PlatformId = "nds", PreferredRegions = preferredRegions };
            await Subject.Download(game, CreateIndexer());
            await Subject.WaitForTransfersAsync();

            var item = Subject.GetItems().Single();
            item.Message.Should().BeNull();
            return File.ReadAllText(item.OutputPath.FullPath);
        }

        [Test]
        public async Task download_should_pick_retail_romsfun_mirror_in_preferred_region()
        {
            (await DownloadFromMirrors(PhantomHourglassMirrors, new List<Region> { Region.Europe, Region.Usa })).Should().Be("mirror-2");
        }

        [Test]
        public async Task download_should_use_default_regions_when_game_has_none()
        {
            // Gamarr's default order is USA, Europe, World, Japan.
            (await DownloadFromMirrors(PhantomHourglassMirrors, new List<Region>())).Should().Be("mirror-4");
        }

        [Test]
        public async Task download_should_take_next_best_mirror_when_one_fails()
        {
            (await DownloadFromMirrors(PhantomHourglassMirrors, new List<Region> { Region.Europe }, 2)).Should().Be("mirror-4");
        }

        [Test]
        public async Task download_should_rank_translations_by_type_and_regionless_retail_after_regional()
        {
            var mirrors = new[]
            {
                ("Some Game", "Spanish Translate"),
                ("Some Game (Beta)", ""),
                ("Some Game", ""),
                ("Some Game (Japan)", "")
            };

            // The untagged retail dump comes after one in a preferred region, and before the translation and the beta.
            (await DownloadFromMirrors(mirrors, new List<Region> { Region.Japan })).Should().Be("mirror-4");
        }

        [Test]
        public async Task download_should_still_use_hack_mirrors_when_page_has_nothing_else()
        {
            (await DownloadFromMirrors(new[] { ("Omega (S2 Hack)", ""), ("Omega (S2 Hack) (Alt)", "") }, new List<Region> { Region.Europe })).Should().Be("mirror-1");
        }

        [Test]
        public async Task download_should_explain_cloudflare_challenge_without_flaresolverr()
        {
            Subject.TestMessageHandler = new StubHttpMessageHandler(_ => CloudflareChallenge());

            await Subject.Download(GameWith("Blocked", RomsFunPage), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            var item = Subject.GetItems().Single();
            item.Status.Should().Be(DownloadItemStatus.Failed);
            item.Message.Should().Contain("403").And.Contain("FlareSolverr");
            ExceptionVerification.ExpectedErrors(1);
        }

        [Test]
        public async Task download_should_report_flaresolverr_errors()
        {
            ClientSettings.FlareSolverrUrl = "http://flaresolverr:8191";
            Subject.TestMessageHandler = new StubHttpMessageHandler(req => req.RequestUri.Host == "flaresolverr"
                ? JsonResponse(@"{ ""status"": ""error"", ""message"": ""Error: Challenge not solved"" }", HttpStatusCode.InternalServerError)
                : CloudflareChallenge());

            await Subject.Download(GameWith("Unsolved", RomsFunPage), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            var item = Subject.GetItems().Single();
            item.Status.Should().Be(DownloadItemStatus.Failed);
            item.Message.Should().Contain("Challenge not solved");
            ExceptionVerification.ExpectedErrors(1);
        }

        [Test]
        public async Task download_should_fail_when_provider_resolution_fails()
        {
            Subject.TestMessageHandler = new StubHttpMessageHandler(req =>
            {
                if (req.RequestUri.Host == "archive.org")
                {
                    return JsonResponse(@"{ ""files"": [{ ""name"": ""only.xml"" }] }");
                }

                return BytesResponse("<html>no form here</html>");
            });

            await Subject.Download(GameWith("BadArch", "https://archive.org/metadata/empty-item"), CreateIndexer());
            await Subject.Download(GameWith("BadRom", "https://www.romsgames.net/nintendo-rom-missing/"), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            var items = Subject.GetItems().ToList();
            items.Single(i => i.Title == "BadArch").Message.Should().Contain("no downloadable file");
            items.Single(i => i.Title == "BadRom").Message.Should().Contain("download form");
            ExceptionVerification.ExpectedErrors(2);
        }

        [Test]
        public async Task get_items_should_keep_downloading_status_while_transfer_is_active()
        {
            var started = new TaskCompletionSource();
            var release = new TaskCompletionSource();

            Subject.TestMessageHandler = new StubHttpMessageHandler(async (_, token) =>
            {
                started.TrySetResult();
                await release.Task.WaitAsync(token);
                return BytesResponse("done");
            });

            await Subject.Download(GameWith("Active", "https://dlpsgame.com/slow.bin", 100), CreateIndexer());
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

            var active = Subject.GetItems().Single();
            VerifyDownloading(active);

            release.SetResult();
            await Subject.WaitForTransfersAsync();

            VerifyCompleted(Subject.GetItems().Single());
        }

        [Test]
        public async Task get_items_should_handle_missing_folder_corrupt_state_and_partial_remaining_size()
        {
            var missing = Path.Combine(_downloadFolder, "does-not-exist");
            ClientSettings.DownloadFolder = missing;
            Subject.GetItems().Should().BeEmpty();

            ClientSettings.DownloadFolder = _downloadFolder;
            var badFolder = Path.Combine(_downloadFolder, "bad");
            Directory.CreateDirectory(badFolder);
            await File.WriteAllTextAsync(Path.Combine(badFolder, "download.json"), "{invalid json");

            var nullFolder = Path.Combine(_downloadFolder, "null");
            Directory.CreateDirectory(nullFolder);
            await File.WriteAllTextAsync(Path.Combine(nullFolder, "download.json"), "null");

            var failedFolder = Path.Combine(_downloadFolder, "failed");
            Directory.CreateDirectory(failedFolder);
            await File.WriteAllTextAsync(Path.Combine(failedFolder, "Game.part"), "1234");
            await File.WriteAllTextAsync(
                Path.Combine(failedFolder, "download.json"),
                JsonSerializer.Serialize(new
                {
                    Id = "failed",
                    Title = "FailedGame",
                    Url = "https://dlpsgame.com/fail.bin",
                    FileName = "Game",
                    Message = "boom",
                    TotalSize = 10L,
                    Status = DownloadItemStatus.Failed
                }));

            var items = Subject.GetItems().ToList();
            items.Should().ContainSingle();
            VerifyFailed(items[0]);
            items[0].RemainingSize.Should().Be(6);
            items[0].Message.Should().Be("boom");

            // The unreadable state file is skipped with a warning.
            ExceptionVerification.ExpectedWarns(1);
        }

        [Test]
        public async Task remove_item_should_delete_folder_or_state_file_and_block_traversal()
        {
            Subject.TestMessageHandler = new StubHttpMessageHandler(_ => BytesResponse("saved-content"));

            await Subject.Download(GameWith("KeepFile", "https://dlpsgame.com/1.bin"), CreateIndexer());
            await Subject.Download(GameWith("DeleteAll", "https://dlpsgame.com/2.bin"), CreateIndexer());
            await Subject.WaitForTransfersAsync();

            var items = Subject.GetItems().ToList();
            var keep = items.Single(i => i.Title == "KeepFile");
            var delete = items.Single(i => i.Title == "DeleteAll");

            Subject.RemoveItem(null, true);
            Subject.RemoveItem(new DownloadClientItem { DownloadId = "" }, true);

            Subject.RemoveItem(keep, false);
            File.Exists(keep.OutputPath.FullPath).Should().BeTrue();
            File.Exists(Path.Combine(Path.GetDirectoryName(keep.OutputPath.FullPath), "download.json")).Should().BeFalse();

            Subject.RemoveItem(delete, true);
            Directory.Exists(Path.GetDirectoryName(delete.OutputPath.FullPath)).Should().BeFalse();

            Assert.Throws<InvalidOperationException>(() => Subject.RemoveItem(new DownloadClientItem { DownloadId = "../escape" }, true));
        }
    }
}
