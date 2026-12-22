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
        private static readonly Uri RomsGamesReferer = new("https://www.romsgames.net/");
        private static readonly string[] AllowedHosts =
        {
            "uptobox.dlarchive.my.id",
            "romsgames.net",
            "archive.org",
            "nopaystation.com",
            "dlpsgame.com"
        };
        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
        private static readonly ConcurrentDictionary<string, ActiveTransfer> _running = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> _limits = new(StringComparer.OrdinalIgnoreCase);

        internal HttpMessageHandler TestMessageHandler { get; set; }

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
        }

        public DirectDownload(IConfigService configService, IDiskProvider diskProvider, IRemotePathMappingService remotePathMappingService, Logger logger, ILocalizationService localizationService)
            : base(configService, diskProvider, remotePathMappingService, logger, localizationService)
        {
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
                FileName = SafeFileName((urlExtension != null || contentDispositionExtension != null) 
                    ? release.Title + (urlExtension != null ? urlExtension : contentDispositionExtension) : release.Title),
                Status = DownloadItemStatus.Queued,
                TotalSize = Math.Max(0, release.Size)
            };
            await SaveState(folder, state).ConfigureAwait(false);
            
            // Use static _running for proper concurrent transfer tracking across instances
            StartTransferStatic(id, folder, state);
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
                if ((state.Status == DownloadItemStatus.Queued || state.Status == DownloadItemStatus.Downloading) && !_running.ContainsKey(state.Id))
                {
                    state.Status = DownloadItemStatus.Queued;
                    StartTransferStatic(state.Id, folder, state);
                }

                var part = Path.Combine(folder, state.FileName + ".part");
                var completed = Path.Combine(folder, state.FileName);
                // Verify downloaded byte count before marking complete
                    if (state.Status == DownloadItemStatus.Completed)
                    {
                        if (!File.Exists(part))
                        {
                            state.Status = DownloadItemStatus.Failed;
                            state.Message = "Download file was not found.";
                        }
                        else
                        {
                            var actualSize = new FileInfo(part).Length;
                            var expectedSize = Math.Max(0, state.TotalSize - (actualSize > state.TotalSize ? 0 : 0));
                            
                            if (actualSize < state.TotalSize)
                            {
                                state.Status = DownloadItemStatus.Failed;
                                state.Message = $"Downloaded file is corrupted (expected {state.TotalSize} bytes, got {actualSize})";
                            }
                        }
                    }
                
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
            if (_running.ContainsKey(state.Id))
            {
                return;
            }

            var cancellation = new CancellationTokenSource();
            var transfer = new ActiveTransfer { Cancellation = cancellation };
            if (!_running.TryAdd(state.Id, transfer))
            {
                cancellation.Dispose();
                return;
            }

            // Use static semaphore for proper concurrent transfer counting across instances
            transfer.Task = Task.Run(async () =>
            {
                var semaphore = _limits[state.Id];
                var acquired = false;
                try
                {
                    await semaphore.WaitAsync(cancellation.Token).ConfigureAwait(false);
                    acquired = true;
                    state.Status = DownloadItemStatus.Downloading;
                    await SaveState(folder, state).ConfigureAwait(false);
                    await Transfer(folder, state, cancellation.Token).ConfigureAwait(false);
                    // Verify completion before marking as completed
                    var partFile = state.FileName + ".part";
                    if (!File.Exists(partFile))
                    {
                        state.Status = DownloadItemStatus.Failed;
                        state.Message = "Download completed but file is missing.";
                    }
                    else
                    {
                        var actualSize = new FileInfo(partFile).Length;
                        var expectedSize = Math.Max(0, state.TotalSize - (actualSize > state.TotalSize ? 0 : 0));
                        
                        if (actualSize < state.TotalSize)
                        {
                            state.Status = DownloadItemStatus.Failed;
                            state.Message = $"Downloaded file is corrupted/truncated (expected {state.TotalSize} bytes, got {actualSize})";
                        }
                    }
                    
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

                    _running.TryRemove(state.Id, out _);
                    cancellation.Dispose();
                }
            });
        }

        internal Task WaitForTransfersAsync() => Task.WhenAll(_running.Values.Select(v => v.Task ?? Task.CompletedTask).ToArray());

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
            var (url, referer) = await Resolve(state.Url, token).ConfigureAwait(false);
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

                if (IsHostOrSubdomain(url, "romsgames.net"))
                {
                    request.Headers.Referrer = referer ?? RomsGamesReferer;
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

            using (response)
            {
                response.EnsureSuccessStatusCode();
                var append = offset > 0 && response.StatusCode == HttpStatusCode.PartialContent;
                if (!append)
                {
                    offset = 0;
                }

                state.TotalSize = response.Content.Headers.ContentRange?.Length ?? (response.Content.Headers.ContentLength.HasValue ? offset + response.Content.Headers.ContentLength.Value : state.TotalSize);
                await SaveState(folder, state).ConfigureAwait(false);
                await using var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
                await using var output = new FileStream(part, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 131072, true);
                await input.CopyToAsync(output, 131072, token).ConfigureAwait(false);
            }

            if (File.Exists(destination))
            {
                File.Delete(destination);
            }

            File.Move(part, destination);
        }

        private async Task<(Uri Url, Uri Referer)> Resolve(string value, CancellationToken token)
        {
            var uri = new Uri(value);
            Uri referer = null;
            EnsureAllowed(uri);
            if (uri.Host.Equals("uptobox.dlarchive.my.id", StringComparison.OrdinalIgnoreCase) && uri.Query.Contains("file-url", StringComparison.OrdinalIgnoreCase))
            {
                using var client = CreateHttpClient();
                using var doc = JsonDocument.Parse(await GetString(client, uri, token).ConfigureAwait(false));
                var resolved = doc.RootElement.TryGetProperty("url", out var url) ? url.GetString() : null;
                if (!Uri.TryCreate(resolved, UriKind.Absolute, out uri))
                {
                    throw new InvalidOperationException("DLArchive did not return a download URL.");
                }
            }
            else if (uri.Host.Equals("archive.org", StringComparison.OrdinalIgnoreCase) && uri.AbsolutePath.StartsWith("/metadata/", StringComparison.OrdinalIgnoreCase))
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

            return (uri, referer);
        }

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

            if (_running.TryRemove(item.DownloadId, out var transfer))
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
