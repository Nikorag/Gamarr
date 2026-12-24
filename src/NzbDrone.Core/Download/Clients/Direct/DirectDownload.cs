using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using FluentValidation.Results;
using NLog;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Http.FlareSolverr;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Localization;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.RemotePathMappings;

namespace NzbDrone.Core.Download.Clients.Direct
{
    public class DirectDownload : DownloadClientBase<DirectDownloadSettings>
    {
        public const string Category = "gamarr";
        private const string StateFile = "download.json";
        private const string RomsFunMembersOnly = "RomsFun restricts this ROM on desktop browsers to signed-in members (phones can download it as guests), and this FlareSolverr's browser counts as desktop. Gamarr's FlareSolverr image, ghcr.io/nikorag/gamarr-flaresolverr, can load it as a phone.";

        // Mirrors that aren't the retail game: tried only after every clean one.
        private const RomReleaseFlags UnwantedMirrorFlags = RomReleaseFlags.Demo | RomReleaseFlags.Kiosk | RomReleaseFlags.Sample |
            RomReleaseFlags.Beta | RomReleaseFlags.Prototype | RomReleaseFlags.Hack | RomReleaseFlags.Translation | RomReleaseFlags.Pirate |
            RomReleaseFlags.Trained | RomReleaseFlags.BadDump | RomReleaseFlags.Overdump | RomReleaseFlags.Incomplete;

        private static readonly Uri RomsGamesReferer = new("https://www.romsgames.net/");
        private static readonly string[] AllowedHosts =
        {
            "romsgames.net",
            "romsfun.com",
            "romsfast.com",
            "archive.org",
            "nopaystation.com",
            "dlpsgame.com"
        };
        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        // Shared by all instances, as a new client can be created while transfers are still running.
        private static readonly ConcurrentDictionary<string, ActiveTransfer> Running = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<int, SemaphoreSlim> Limits = new();

        internal HttpMessageHandler TestMessageHandler { get; set; }

        // One RomsFun resolve. Once Cloudflare challenges it, the rest runs in one FlareSolverr browser session.
        private sealed class RomsFunContext
        {
            public System.Net.Http.HttpClient SolverHttp { get; init; }
            public FlareSolverrClient Solver { get; init; }
            public string Session { get; set; }
            public bool InBrowser { get; set; }
        }

        private sealed class CloudflareChallengeException : Exception
        {
            public CloudflareChallengeException(Uri uri)
                : base($"Cloudflare challenged the request to '{uri}'.")
            {
            }
        }

        private sealed class ActiveTransfer
        {
            public CancellationTokenSource Cancellation { get; init; }
            public Task Task { get; set; }
        }

        private sealed class State
        {
            public string Id { get; set; }
            public string Title { get; set; }
            public string Url { get; set; }
            public string FileName { get; set; }
            public string Message { get; set; }
            public long TotalSize { get; set; }
            public DownloadItemStatus Status { get; set; }

            // The game's preferred regions, for choosing between a page's mirrors.
            public List<Region> PreferredRegions { get; set; }
        }

        // Gamarr's default when a game has no preferred regions (as for library scans).
        private static readonly List<Region> DefaultRegions = new() { Region.Usa, Region.Europe, Region.World, Region.Japan };

        private static readonly Regex UnwantedMirrorType = new("translat|hack|patch|\\bmods?\\b|demo|beta|proto", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private readonly IGameReleaseParser _releaseParser;

        public DirectDownload(IConfigService configService, IDiskProvider diskProvider, IRemotePathMappingService remotePathMappingService, Logger logger, ILocalizationService localizationService, IGameReleaseParser releaseParser)
            : base(configService, diskProvider, remotePathMappingService, logger, localizationService)
        {
            _releaseParser = releaseParser;
        }

        public override string Name => "Direct Download";
        public override DownloadProtocol Protocol => DownloadProtocol.Direct;

        public override async Task<string> Download(RemoteGame remoteGame, IIndexer indexer)
        {
            var release = remoteGame.Release;
            if (!Uri.TryCreate(release.DownloadUrl, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new InvalidOperationException("Direct release URL must be an absolute HTTP or HTTPS URL.");
            }

            EnsureAllowed(uri);
            var id = Guid.NewGuid().ToString("N");
            var folder = GetFolder(id);
            Directory.CreateDirectory(folder);
            var state = new State
            {
                Id = id,
                Title = release.Title,
                Url = release.DownloadUrl,
                FileName = SafeFileName(release.Title),
                Status = DownloadItemStatus.Queued,
                TotalSize = Math.Max(0, release.Size),
                PreferredRegions = remoteGame.PlatformRelease?.PreferredRegions?.ToList() ?? new List<Region>()
            };
            await SaveState(folder, state).ConfigureAwait(false);
            StartTransfer(folder, state);
            return id;
        }

        public override IEnumerable<DownloadClientItem> GetItems()
        {
            if (!Directory.Exists(Settings.DownloadFolder))
            {
                yield break;
            }

            foreach (var file in Directory.EnumerateFiles(Settings.DownloadFolder, StateFile, SearchOption.AllDirectories))
            {
                State state;
                try
                {
                    state = JsonSerializer.Deserialize<State>(File.ReadAllText(file));
                }
                catch (Exception ex)
                {
                    _logger.Warn(ex, "Unable to read Direct download state {0}", file);
                    continue;
                }

                if (state == null)
                {
                    continue;
                }

                var folder = Path.GetDirectoryName(file);
                if ((state.Status == DownloadItemStatus.Queued || state.Status == DownloadItemStatus.Downloading) && !Running.ContainsKey(state.Id))
                {
                    state.Status = DownloadItemStatus.Queued;
                    StartTransfer(folder, state);
                }

                var part = Path.Combine(folder, state.FileName + ".part");
                var completed = Path.Combine(folder, state.FileName);
                var remaining = state.Status == DownloadItemStatus.Completed ? 0 : Math.Max(0, state.TotalSize - (File.Exists(part) ? new FileInfo(part).Length : 0));
                yield return new DownloadClientItem
                {
                    DownloadClientInfo = DownloadClientItemClientInfo.FromDownloadClient(this, false),
                    DownloadId = state.Id,
                    Category = Category,
                    Title = state.Title,
                    TotalSize = state.TotalSize,
                    RemainingSize = remaining,
                    RemainingTime = state.Status == DownloadItemStatus.Completed ? TimeSpan.Zero : null,
                    Status = state.Status,
                    Message = state.Message,
                    OutputPath = state.Status == DownloadItemStatus.Completed ? new OsPath(completed) : default,
                    CanMoveFiles = true,
                    CanBeRemoved = true
                };
            }
        }

        private void StartTransfer(string folder, State state)
        {
            if (Running.ContainsKey(state.Id))
            {
                return;
            }

            var cancellation = new CancellationTokenSource();
            var transfer = new ActiveTransfer { Cancellation = cancellation };
            if (!Running.TryAdd(state.Id, transfer))
            {
                cancellation.Dispose();
                return;
            }

            transfer.Task = Task.Run(async () =>
            {
                var semaphore = Limits.GetOrAdd(Math.Max(1, Settings.MaxParallelDownloads), max => new SemaphoreSlim(max));
                var acquired = false;
                try
                {
                    await semaphore.WaitAsync(cancellation.Token).ConfigureAwait(false);
                    acquired = true;
                    state.Status = DownloadItemStatus.Downloading;
                    await SaveState(folder, state).ConfigureAwait(false);
                    await Transfer(folder, state, cancellation.Token).ConfigureAwait(false);
                    state.Status = DownloadItemStatus.Completed;
                    state.Message = null;
                    await SaveState(folder, state).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    if (Directory.Exists(folder))
                    {
                        state.Status = DownloadItemStatus.Queued;
                        await SaveState(folder, state).ConfigureAwait(false);
                    }
                }
                catch (Exception ex)
                {
                    state.Status = DownloadItemStatus.Failed;
                    state.Message = ex.Message;
                    _logger.Error(ex, "Direct download failed: {0}", state.Title);
                    if (Directory.Exists(folder))
                    {
                        await SaveState(folder, state).ConfigureAwait(false);
                    }
                }
                finally
                {
                    if (acquired)
                    {
                        semaphore.Release();
                    }

                    Running.TryRemove(state.Id, out _);
                    cancellation.Dispose();
                }
            });
        }

        internal Task WaitForTransfersAsync() => Task.WhenAll(Running.Values.Select(v => v.Task ?? Task.CompletedTask).ToArray());

        private System.Net.Http.HttpClient CreateHttpClient(bool allowAutoRedirect = true)
        {
            return TestMessageHandler != null
                ? new System.Net.Http.HttpClient(TestMessageHandler, disposeHandler: false)
                : new System.Net.Http.HttpClient(new HttpClientHandler
                {
                    AllowAutoRedirect = allowAutoRedirect,
                    CheckCertificateRevocationList = true
                });
        }

        private async Task Transfer(string folder, State state, CancellationToken token)
        {
            var (url, referer) = await Resolve(state, token).ConfigureAwait(false);
            EnsureAllowed(url);
            var destination = Path.Combine(folder, state.FileName);
            var part = destination + ".part";
            var offset = File.Exists(part) ? new FileInfo(part).Length : 0;
            using var client = CreateHttpClient(allowAutoRedirect: false);
            client.Timeout = TimeSpan.FromMinutes(30);
            HttpResponseMessage response = null;
            for (var redirects = 0; ; redirects++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                if (offset > 0)
                {
                    request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(offset, null);
                }

                if (referer != null)
                {
                    request.Headers.Referrer = referer;
                }
                else if (IsHostOrSubdomain(url, "romsgames.net"))
                {
                    request.Headers.Referrer = RomsGamesReferer;
                }

                response = await Send(client, request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
                if (!IsRedirect(response.StatusCode))
                {
                    break;
                }

                var location = response.Headers.Location;
                response.Dispose();
                if (redirects >= 7)
                {
                    throw new InvalidOperationException("Too many redirects.");
                }

                if (location == null)
                {
                    throw new InvalidOperationException("Redirect did not include a location.");
                }

                url = location.IsAbsoluteUri ? location : new Uri(url, location);
                EnsureAllowed(url);
            }

            long? expectedSize;
            string extension;
            using (response)
            {
                response.EnsureSuccessStatusCode();
                var append = offset > 0 && response.StatusCode == HttpStatusCode.PartialContent;
                if (!append)
                {
                    offset = 0;
                }

                expectedSize = response.Content.Headers.ContentRange?.Length ?? (offset + response.Content.Headers.ContentLength);
                extension = GetExtension(response.Content.Headers.ContentDisposition, url);
                state.TotalSize = response.Content.Headers.ContentRange?.Length ?? (response.Content.Headers.ContentLength.HasValue ? offset + response.Content.Headers.ContentLength.Value : state.TotalSize);
                await SaveState(folder, state).ConfigureAwait(false);
                await using var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
                await using var output = new FileStream(part, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 131072, true);
                await input.CopyToAsync(output, 131072, token).ConfigureAwait(false);
            }

            var actualSize = new FileInfo(part).Length;
            if (expectedSize.HasValue && actualSize < expectedSize.Value)
            {
                throw new InvalidOperationException($"Download is incomplete (expected {expectedSize.Value} bytes, got {actualSize}).");
            }

            var detectedExtension = await DetectExtension(part, token).ConfigureAwait(false);
            if (extension == null || (extension.Equals(".bin", StringComparison.OrdinalIgnoreCase) && detectedExtension != null))
            {
                extension = detectedExtension;
            }

            var fileName = AddExtension(state.FileName, extension);
            destination = Path.Combine(folder, fileName);
            if (File.Exists(destination))
            {
                File.Delete(destination);
            }

            File.Move(part, destination);
            state.FileName = fileName;
        }

        // The server's file name is preferred, then the URL; script and page extensions say nothing about the file.
        private static string GetExtension(ContentDispositionHeaderValue disposition, Uri url)
        {
            var names = new[] { disposition?.FileNameStar, disposition?.FileName?.Trim('"'), Uri.UnescapeDataString(url.AbsolutePath) };

            return names.Select(n => Path.GetExtension(n ?? string.Empty))
                .FirstOrDefault(e => Regex.IsMatch(e, "^\\.[A-Za-z0-9]{1,8}$") && !Regex.IsMatch(e, "^\\.(php|aspx?|html?)$", RegexOptions.IgnoreCase));
        }

        private static string AddExtension(string fileName, string extension)
        {
            if (extension == null || fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            {
                return fileName;
            }

            var name = string.Concat(fileName.AsSpan(0, Math.Min(fileName.Length, 140 - extension.Length)), extension);

            return name.Equals(StateFile, StringComparison.OrdinalIgnoreCase) ? fileName : name;
        }

        private static readonly byte[] SevenZipSignature = { 0x37, 0x7A, 0xBC, 0xAF, 0x27, 0x1C };
        private static readonly byte[] RarSignature = { 0x52, 0x61, 0x72, 0x21, 0x1A, 0x07 };
        private static readonly byte[] Iso9660Signature = { 0x43, 0x44, 0x30, 0x30, 0x31 };

        // Some hosts return a generic download URL, omit Content-Disposition or name every file ".bin" (RomsGames
        // sends 7-Zip archives that way), so the file's own signature decides. ZIP files may also have a small
        // self-extracting stub before the archive header, so scan the first 64 KiB for one.
        private static async Task<string> DetectExtension(string path, CancellationToken token)
        {
            var header = new byte[64 * 1024];
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, header.Length, true);
            var length = await stream.ReadAsync(header.AsMemory(), token).ConfigureAwait(false);

            return DetectExtension(header, length);
        }

        private static string DetectExtension(byte[] header, int length)
        {
            var read = header.AsSpan(0, length);
            if (read.StartsWith(SevenZipSignature))
            {
                return ".7z";
            }

            if (read.StartsWith(RarSignature))
            {
                return ".rar";
            }

            // An ISO 9660 disc image names its format at the start of sector 16 (byte 0x8001).
            if (length >= 0x8001 + Iso9660Signature.Length && read.Slice(0x8001, Iso9660Signature.Length).SequenceEqual(Iso9660Signature))
            {
                return ".iso";
            }

            for (var i = 0; i <= length - 4; i++)
            {
                if (header[i] == 0x50 && header[i + 1] == 0x4B &&
                    ((header[i + 2] == 0x03 && header[i + 3] == 0x04) ||
                     (header[i + 2] == 0x05 && header[i + 3] == 0x06) ||
                     (header[i + 2] == 0x07 && header[i + 3] == 0x08)))
                {
                    return ".zip";
                }
            }

            return null;
        }

        private async Task<(Uri Url, Uri Referer)> Resolve(State state, CancellationToken token)
        {
            var uri = new Uri(state.Url);
            Uri referer = null;
            EnsureAllowed(uri);
            if (uri.Host.Equals("archive.org", StringComparison.OrdinalIgnoreCase) && uri.AbsolutePath.StartsWith("/metadata/", StringComparison.OrdinalIgnoreCase))
            {
                using var client = CreateHttpClient();
                using var doc = JsonDocument.Parse(await GetString(client, uri, token).ConfigureAwait(false));
                var files = doc.RootElement.GetProperty("files").EnumerateArray();
                var file = files.FirstOrDefault(f => f.TryGetProperty("name", out var n) && !n.GetString().EndsWith(".xml", StringComparison.OrdinalIgnoreCase) && !n.GetString().EndsWith(".torrent", StringComparison.OrdinalIgnoreCase));
                if (file.ValueKind == JsonValueKind.Undefined)
                {
                    throw new InvalidOperationException("Archive.org item contains no downloadable file.");
                }

                var name = file.GetProperty("name").GetString();
                uri = new Uri("https://archive.org/download/" + uri.Segments.Last().TrimEnd('/') + "/" + Uri.EscapeDataString(name));
            }
            else if (uri.Host.Equals("www.romsgames.net", StringComparison.OrdinalIgnoreCase))
            {
                using var client = CreateHttpClient();
                var html = await GetString(client, uri, token).ConfigureAwait(false);
                var action = Regex.Match(html, "<form[^>]*id=\\\"download-form\\\"[^>]*action=\\\"([^\\\"]+)", RegexOptions.IgnoreCase);
                var media = Regex.Match(html, "data-media-id=\\\"(\\d+)\\\"", RegexOptions.IgnoreCase);
                if (!action.Success || !media.Success)
                {
                    throw new InvalidOperationException("RomsGames download form was not found.");
                }

                var form = new Uri(uri, action.Groups[1].Value);
                using var content = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("mediaId", media.Groups[1].Value), new KeyValuePair<string, string>("g-recaptcha-response", string.Empty) });
                using var request = new HttpRequestMessage(HttpMethod.Post, form + "?download") { Content = content };
                using var response = await Send(client, request, HttpCompletionOption.ResponseContentRead, token).ConfigureAwait(false);
                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
                referer = uri;
                uri = new Uri(doc.RootElement.GetProperty("downloadUrl").GetString());
            }
            else if (IsHostOrSubdomain(uri, "romsfun.com"))
            {
                return await ResolveRomsFun(uri, state.PreferredRegions, token).ConfigureAwait(false);
            }

            return (uri, referer);
        }

        private async Task<(Uri Url, Uri Referer)> ResolveRomsFun(Uri page, List<Region> preferredRegions, CancellationToken token)
        {
            var context = CreateRomsFunContext();
            try
            {
                return await ResolveRomsFun(page, preferredRegions, context, token).ConfigureAwait(false);
            }
            finally
            {
                await CloseRomsFunContext(context).ConfigureAwait(false);
            }
        }

        // RomsFun is tried direct first. When Cloudflare challenges it and a FlareSolverr URL is set, the rest of the
        // resolve runs in FlareSolverr's browser: Cloudflare also fingerprints the TLS client, so its clearance cookie
        // doesn't get .NET's own requests through, at least on Linux. The browser is asked to be a phone, since RomsFun's
        // "Restricted PC" ROMs are open to guests only on phones; Gamarr's FlareSolverr image does that.
        private async Task<(Uri Url, Uri Referer)> ResolveRomsFun(Uri page, List<Region> preferredRegions, RomsFunContext context, CancellationToken token)
        {
            using var client = CreateHttpClient();
            var html = await GetRomsFunPage(client, context, page, null, token).ConfigureAwait(false);
            var filePages = RankRomsFunMirrors(ReadRomsFunMirrors(html, page), preferredRegions);

            var failure = "No RomsFun download mirrors were listed.";
            foreach (var filePage in filePages)
            {
                try
                {
                    var (download, problem) = context.InBrowser
                        ? await ResolveRomsFunMirrorInBrowser(context, filePage, token).ConfigureAwait(false)
                        : await ResolveRomsFunMirror(client, context, page, filePage, token).ConfigureAwait(false);

                    if (download == null)
                    {
                        failure = problem;

                        // The restriction is per ROM, so other mirrors won't help.
                        if (problem == RomsFunMembersOnly)
                        {
                            break;
                        }

                        continue;
                    }

                    if (!download.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException("RomsFun returned a non-HTTPS file URL.");
                    }

                    EnsureAllowed(download);
                    _logger.Info("RomsFun download from mirror {0}", filePage);
                    return (download, filePage);
                }
                catch (HttpRequestException ex)
                {
                    failure = ex.Message;
                }
                catch (JsonException ex)
                {
                    failure = ex.Message;
                }
            }

            throw new InvalidOperationException(string.IsNullOrWhiteSpace(failure) ? "RomsFun download was unavailable." : $"RomsFun download was unavailable: {failure}");
        }

        // The ticket flow the download page runs: ask for a ticket, wait out the countdown, trade the ticket for the link.
        // RomsFun works out the file from the Referer, so both posts carry the mirror page.
        private async Task<(Uri Download, string Failure)> ResolveRomsFunMirror(System.Net.Http.HttpClient client, RomsFunContext context, Uri page, Uri filePage, CancellationToken token)
        {
            string fileHtml;
            try
            {
                fileHtml = await GetRomsFunPage(client, context, filePage, page, token).ConfigureAwait(false);
                if (context.InBrowser)
                {
                    // Challenged just now: the page came from FlareSolverr without its script having run; let the browser do it.
                    return await ResolveRomsFunMirrorInBrowser(context, filePage, token).ConfigureAwait(false);
                }

                var ajaxMatch = Regex.Match(fileHtml, "data-ajax-url=[\\\"']([^\\\"']+)", RegexOptions.IgnoreCase);
                if (!ajaxMatch.Success)
                {
                    return (null, "RomsFun download page did not include its download endpoint.");
                }

                var ajaxUrl = new Uri(filePage, WebUtility.HtmlDecode(ajaxMatch.Groups[1].Value));
                EnsureAllowed(ajaxUrl);
                var countdown = GetRomsFunCountdown(fileHtml);
                var ticketBody = await PostRomsFun(client, ajaxUrl, filePage, new[] { new KeyValuePair<string, string>("action", "k_get_download") }, token).ConfigureAwait(false);
                using var ticketDoc = JsonDocument.Parse(ticketBody);
                var ticketData = ticketDoc.RootElement.TryGetProperty("data", out var data) ? data : default;
                if (!ticketDoc.RootElement.TryGetProperty("success", out var success) || !success.GetBoolean())
                {
                    return (null, GetJsonString(ticketData, "message"));
                }

                var ticket = GetJsonString(ticketData, "ticket");
                if (string.IsNullOrWhiteSpace(ticket))
                {
                    return (null, "RomsFun did not issue a download ticket.");
                }

                if (ticketData.TryGetProperty("wait", out var wait) && wait.TryGetInt32(out var waitSeconds))
                {
                    countdown = waitSeconds;
                }

                if (countdown > 0)
                {
                    await Task.Delay(TimeSpan.FromSeconds(countdown), token).ConfigureAwait(false);
                }

                var linkBody = await PostRomsFun(
                    client,
                    ajaxUrl,
                    filePage,
                    new[]
                    {
                        new KeyValuePair<string, string>("action", "k_get_download"),
                        new KeyValuePair<string, string>("ticket", ticket)
                    },
                    token).ConfigureAwait(false);
                using var linkDoc = JsonDocument.Parse(linkBody);
                var linkData = linkDoc.RootElement.TryGetProperty("data", out data) ? data : default;
                if (!linkDoc.RootElement.TryGetProperty("success", out success) || !success.GetBoolean())
                {
                    return (null, GetJsonString(linkData, "message"));
                }

                var downloadUrl = GetJsonString(linkData, "download_url");
                if (Uri.TryCreate(downloadUrl, UriKind.Absolute, out var download))
                {
                    return (download, null);
                }

                var href = Regex.Match(GetJsonString(linkData, "html"), "href=[\\\"']([^\\\"']+)[\\\"']", RegexOptions.IgnoreCase);
                return href.Success && Uri.TryCreate(filePage, WebUtility.HtmlDecode(href.Groups[1].Value), out var parsed)
                    ? (parsed, null)
                    : (null, "RomsFun did not return a file URL.");
            }
            catch (CloudflareChallengeException) when (context.Solver != null)
            {
                // Challenged part-way through the ticket flow: start this mirror again in the browser.
                context.InBrowser = true;
                _logger.Info("Cloudflare challenged RomsFun; continuing in FlareSolverr");
                return await ResolveRomsFunMirrorInBrowser(context, filePage, token).ConfigureAwait(false);
            }
        }

        // FlareSolverr loads the mirror page and waits while the page's own script runs the ticket flow, then the link
        // it put on the page is read back.
        private async Task<(Uri Download, string Failure)> ResolveRomsFunMirrorInBrowser(RomsFunContext context, Uri filePage, CancellationToken token)
        {
            var wait = 10;
            for (var attempt = 0; attempt < 2; attempt++)
            {
                context.Session ??= await context.Solver.CreateSession(token).ConfigureAwait(false);
                var solution = await context.Solver.Get(filePage, context.Session, token, wait, emulateMobile: true).ConfigureAwait(false);
                if (solution.Status >= 400)
                {
                    return (null, $"RomsFun download page '{filePage}' returned {solution.Status} through FlareSolverr.");
                }

                var html = solution.Body;
                var link = Regex.Match(html, "<a\\b[^>]*\\bid=[\\\"']download-link[\\\"'][^>]*>", RegexOptions.IgnoreCase);

                // RomsFun's "Restricted PC" ROMs: phones download them as guests, desktops must sign in. The ticket was
                // refused, so the page still shows its members' button (href="#") instead of a link.
                if (link.Success && link.Value.Contains("data-rf-download", StringComparison.OrdinalIgnoreCase))
                {
                    return (null, RomsFunMembersOnly);
                }

                var href = link.Success ? Regex.Match(link.Value, "\\bhref=[\\\"']([^\\\"'#][^\\\"']*)[\\\"']", RegexOptions.IgnoreCase) : Match.Empty;
                if (href.Success && Uri.TryCreate(filePage, WebUtility.HtmlDecode(href.Groups[1].Value), out var download) &&
                    (download.Scheme == Uri.UriSchemeHttps || download.Scheme == Uri.UriSchemeHttp))
                {
                    return (download, null);
                }

                // A longer countdown than waited for: wait it out once.
                var countdown = GetRomsFunCountdown(html);
                if (countdown + 3 <= wait)
                {
                    break;
                }

                wait = countdown + 3;
            }

            return (null, "RomsFun's download page did not show a file link in FlareSolverr.");
        }

        private sealed class RomsFunMirror
        {
            public Uri Page { get; init; }
            public string Name { get; init; }
            public string Type { get; init; }
        }

        // The game page's mirror table: one row per file, with its file name and a Type ("Spanish Translate" and the
        // like, empty for the game itself). Links outside the table are kept too, after it, without names.
        private static List<RomsFunMirror> ReadRomsFunMirrors(string html, Uri page)
        {
            static string Text(string cell) =>
                Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(Regex.Replace(cell, "<svg\\b.*?</svg>", " ", RegexOptions.Singleline | RegexOptions.IgnoreCase), "<[^>]+>", " ")), "\\s+", " ").Trim();

            Uri MirrorUri(string link) =>
                Uri.TryCreate(page, WebUtility.HtmlDecode(link), out var candidate) && IsHostOrSubdomain(candidate, "romsfun.com") ? candidate : null;

            var mirrors = new List<RomsFunMirror>();
            foreach (Match row in Regex.Matches(html, "<tr\\b[^>]*>(.*?)</tr>", RegexOptions.Singleline | RegexOptions.IgnoreCase))
            {
                var href = Regex.Match(row.Groups[1].Value, "href=[\\\"']([^\\\"']+/download/[^\\\"']+/\\d+)[\\\"']", RegexOptions.IgnoreCase);
                var uri = href.Success ? MirrorUri(href.Groups[1].Value) : null;
                if (uri == null || mirrors.Any(m => m.Page == uri))
                {
                    continue;
                }

                var cells = Regex.Matches(row.Groups[1].Value, "<td\\b[^>]*>(.*?)</td>", RegexOptions.Singleline | RegexOptions.IgnoreCase).Select(c => Text(c.Groups[1].Value)).ToList();
                mirrors.Add(new RomsFunMirror { Page = uri, Name = cells.ElementAtOrDefault(0) ?? string.Empty, Type = cells.ElementAtOrDefault(1) ?? string.Empty });
            }

            foreach (Match link in Regex.Matches(html, "href=[\\\"']([^\\\"']+/download/[^\\\"']+/\\d+)[\\\"']", RegexOptions.IgnoreCase))
            {
                var uri = MirrorUri(link.Groups[1].Value);
                if (uri != null && mirrors.All(m => m.Page != uri))
                {
                    mirrors.Add(new RomsFunMirror { Page = uri, Name = string.Empty, Type = string.Empty });
                }
            }

            return mirrors;
        }

        // Retail dumps before demos, kiosk builds, betas, hacks and translations; then the game's preferred regions,
        // earliest first; then page order. Nothing is dropped: a page may hold only hacks (a hack's own page) or demos.
        private List<Uri> RankRomsFunMirrors(List<RomsFunMirror> mirrors, List<Region> preferredRegions)
        {
            var preferred = preferredRegions != null && preferredRegions.Any() ? preferredRegions : DefaultRegions;
            var ranked = mirrors
                .Select((mirror, index) =>
                {
                    var parsed = mirror.Name.IsNullOrWhiteSpace() ? null : _releaseParser?.Parse(mirror.Name);
                    var unwanted = (parsed != null && (parsed.Flags & UnwantedMirrorFlags) != 0) || UnwantedMirrorType.IsMatch(mirror.Type);
                    var regionRank = preferred.FindIndex(r => parsed?.Regions != null && parsed.Regions.Contains(r));
                    return new { mirror, index, unwanted, regionRank = regionRank < 0 ? preferred.Count : regionRank };
                })
                .OrderBy(m => m.unwanted)
                .ThenBy(m => m.regionRank)
                .ThenBy(m => m.index)
                .ToList();

            if (ranked.Count > 1)
            {
                _logger.Debug("RomsFun mirrors, best first: {0}", string.Join(" | ", ranked.Select(m => $"{m.mirror.Name}{(m.mirror.Type.IsNullOrWhiteSpace() ? string.Empty : $" [{m.mirror.Type}]")}")));
            }

            return ranked.Select(m => m.mirror.Page).ToList();
        }

        private static int GetRomsFunCountdown(string html)
        {
            var match = Regex.Match(html, "data-countdown=[\\\"'](\\d+)", RegexOptions.IgnoreCase);
            return match.Success && int.TryParse(match.Groups[1].Value, out var seconds) ? seconds : 7;
        }

        // A RomsFun page, direct or (once challenged) through FlareSolverr.
        private async Task<string> GetRomsFunPage(System.Net.Http.HttpClient client, RomsFunContext context, Uri uri, Uri referer, CancellationToken token)
        {
            if (!context.InBrowser)
            {
                try
                {
                    return await SendRomsFun(client, HttpMethod.Get, uri, referer, null, token).ConfigureAwait(false);
                }
                catch (CloudflareChallengeException) when (context.Solver != null)
                {
                    context.InBrowser = true;
                    _logger.Info("Cloudflare challenged RomsFun {0}; continuing in FlareSolverr", uri);
                }
            }

            context.Session ??= await context.Solver.CreateSession(token).ConfigureAwait(false);
            var solution = await context.Solver.Get(uri, context.Session, token, emulateMobile: true).ConfigureAwait(false);
            if (solution.Status >= 400)
            {
                throw new HttpRequestException($"RomsFun GET request to '{uri}' through FlareSolverr returned {solution.Status}.", null, (HttpStatusCode)solution.Status);
            }

            return solution.Body;
        }

        private Task<string> PostRomsFun(System.Net.Http.HttpClient client, Uri uri, Uri referer, IEnumerable<KeyValuePair<string, string>> fields, CancellationToken token) =>
            SendRomsFun(client, HttpMethod.Post, uri, referer, fields, token);

        private async Task<string> SendRomsFun(System.Net.Http.HttpClient client, HttpMethod method, Uri uri, Uri referer, IEnumerable<KeyValuePair<string, string>> fields, CancellationToken token)
        {
            using var request = CreateRomsFunRequest(method, uri, referer);
            if (fields != null)
            {
                request.Content = new FormUrlEncodedContent(fields);
            }

            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, token).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                return body;
            }

            if (FlareSolverrClient.IsChallenge(response, body))
            {
                if (Settings.FlareSolverrUrl.IsNotNullOrWhiteSpace())
                {
                    throw new CloudflareChallengeException(uri);
                }

                throw new HttpRequestException(
                    $"RomsFun {method} request to '{uri}' returned {(int)response.StatusCode} ({response.ReasonPhrase}). Cloudflare challenged the request: set a FlareSolverr URL, or a browser cookie and its User-Agent.",
                    null,
                    response.StatusCode);
            }

            throw new HttpRequestException($"RomsFun {method} request to '{uri}' returned {(int)response.StatusCode} ({response.ReasonPhrase}).", null, response.StatusCode);
        }

        private RomsFunContext CreateRomsFunContext()
        {
            if (Settings.FlareSolverrUrl.IsNullOrWhiteSpace())
            {
                return new RomsFunContext();
            }

            var http = CreateHttpClient();
            http.Timeout = Timeout.InfiniteTimeSpan;
            return new RomsFunContext { SolverHttp = http, Solver = new FlareSolverrClient(http, Settings.FlareSolverrUrl, Settings.FlareSolverrTimeout) };
        }

        private async Task CloseRomsFunContext(RomsFunContext context)
        {
            try
            {
                if (context.Session != null)
                {
                    await context.Solver.DestroySession(context.Session, CancellationToken.None).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                _logger.Debug(ex, "Unable to close FlareSolverr session {0}", context.Session);
            }
            finally
            {
                context.SolverHttp?.Dispose();
            }
        }

        private HttpRequestMessage CreateRomsFunRequest(HttpMethod method, Uri uri, Uri referer)
        {
            var request = new HttpRequestMessage(method, uri);
            var userAgent = Settings.RomsFunUserAgent.IsNotNullOrWhiteSpace()
                ? Settings.RomsFunUserAgent
                : "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
            request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
            if (Settings.RomsFunCookie.IsNotNullOrWhiteSpace())
            {
                request.Headers.TryAddWithoutValidation("Cookie", Settings.RomsFunCookie);
            }

            if (referer != null)
            {
                request.Headers.Referrer = referer;
            }

            return request;
        }

        private static string GetJsonString(JsonElement item, string name) =>
            item.ValueKind == JsonValueKind.Object && item.TryGetProperty(name, out var value) ? value.ToString() : string.Empty;

        private async Task<string> GetString(System.Net.Http.HttpClient client, Uri uri, CancellationToken token)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            using var response = await Send(client, request, HttpCompletionOption.ResponseContentRead, token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
        }

        // Successful exchanges are logged at Debug; failures at Warn, with the response body, so they show by default.
        private async Task<HttpResponseMessage> Send(System.Net.Http.HttpClient client, HttpRequestMessage request, HttpCompletionOption completion, CancellationToken token)
        {
            var requestLog = $"{request.Method} {request.RequestUri}{FormatHeaders(request.Headers)}{FormatHeaders(request.Content?.Headers)}";
            if (request.Content != null)
            {
                requestLog += Environment.NewLine + await request.Content.ReadAsStringAsync(token).ConfigureAwait(false);
            }

            _logger.Debug("Direct download request: {0}", requestLog);

            var response = await client.SendAsync(request, completion, token).ConfigureAwait(false);
            var responseLog = $"{(int)response.StatusCode} {response.ReasonPhrase}{FormatHeaders(response.Headers)}{FormatHeaders(response.Content.Headers)}";

            if (response.IsSuccessStatusCode || IsRedirect(response.StatusCode))
            {
                _logger.Debug("Direct download response: {0}", responseLog);
            }
            else
            {
                var body = await ReadErrorBody(response, token).ConfigureAwait(false);
                _logger.Warn("Direct download request failed.\nRequest: {0}\nResponse: {1}\nBody: {2}", requestLog, responseLog, body);
            }

            return response;
        }

        private static async Task<string> ReadErrorBody(HttpResponseMessage response, CancellationToken token)
        {
            try
            {
                await response.Content.LoadIntoBufferAsync(65536).ConfigureAwait(false);
                var body = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                return body.Length > 4000 ? string.Concat(body.AsSpan(0, 4000), "...") : body;
            }
            catch (HttpRequestException ex)
            {
                return $"<unable to read body: {ex.Message}>";
            }
        }

        private static string FormatHeaders(HttpHeaders headers)
        {
            if (headers == null)
            {
                return string.Empty;
            }

            return string.Concat(headers.Select(h =>
            {
                var sensitive = h.Key.Contains("Cookie", StringComparison.OrdinalIgnoreCase) || h.Key.Contains("Authorization", StringComparison.OrdinalIgnoreCase);
                return $"{Environment.NewLine}{h.Key}: {(sensitive ? "(removed)" : string.Join(", ", h.Value))}";
            }));
        }

        private static bool IsHostOrSubdomain(Uri uri, string host) =>
            uri.Host.Equals(host, StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith("." + host, StringComparison.OrdinalIgnoreCase);

        private static void EnsureAllowed(Uri uri)
        {
            if (!AllowedHosts.Any(host => IsHostOrSubdomain(uri, host)))
            {
                throw new InvalidOperationException($"Download host '{uri.Host}' is not an allowed download host.");
            }
        }

        private string GetFolder(string id)
        {
            var root = Path.GetFullPath(Settings.DownloadFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var folder = Path.GetFullPath(Path.Combine(root, id));
            if (!folder.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Invalid download id '{id}'.");
            }

            return folder;
        }

        private static string SafeFileName(string title)
        {
            var name = Regex.Replace(title ?? "default", "[\\\\/:*?\"<>|\\x00-\\x1F]", " ").Trim();
            if (string.IsNullOrWhiteSpace(name.Trim('.')) || name.Equals(StateFile, StringComparison.OrdinalIgnoreCase))
            {
                name = "default";
            }

            return name.Length > 140 ? name.Substring(0, 140) : name;
        }

        private static bool IsRedirect(HttpStatusCode status) => status == HttpStatusCode.Moved || status == HttpStatusCode.Redirect || status == HttpStatusCode.RedirectMethod || status == HttpStatusCode.TemporaryRedirect || (int)status == 308;
        private static Task SaveState(string folder, State state) => File.WriteAllTextAsync(Path.Combine(folder, StateFile), JsonSerializer.Serialize(state, JsonOptions));

        public override void RemoveItem(DownloadClientItem item, bool deleteData)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.DownloadId))
            {
                return;
            }

            if (Running.TryRemove(item.DownloadId, out var transfer))
            {
                transfer.Cancellation.Cancel();
            }

            var folder = GetFolder(item.DownloadId);
            if (deleteData && Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
            else if (Directory.Exists(folder))
            {
                File.Delete(Path.Combine(folder, StateFile));
            }
        }

        public override DownloadClientInfo GetStatus() => new() { IsLocalhost = true, OutputRootFolders = new List<OsPath> { new(Settings.DownloadFolder) } };

        protected override void Test(List<ValidationFailure> failures)
        {
            failures.AddIfNotNull(TestFolder(Settings.DownloadFolder, "DownloadFolder"));
        }
    }
}
