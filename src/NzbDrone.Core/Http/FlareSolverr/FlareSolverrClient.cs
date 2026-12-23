using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace NzbDrone.Core.Http.FlareSolverr
{
    // Talks to a FlareSolverr server (https://github.com/FlareSolverr/FlareSolverr), which loads a page in a real
    // browser to get through a Cloudflare challenge and hands back the page, its cookies and the browser's User-Agent.
    public class FlareSolverrClient
    {
        private static readonly Regex PreBlock = new("^\\s*<html[^>]*>.*?<body[^>]*>\\s*<pre[^>]*>(.*?)</pre>", RegexOptions.IgnoreCase | RegexOptions.Singleline);

        private readonly System.Net.Http.HttpClient _client;
        private readonly Uri _endpoint;
        private readonly int _maxTimeoutMs;

        public FlareSolverrClient(System.Net.Http.HttpClient client, string baseUrl, int maxTimeoutSeconds = 60)
        {
            if (!Uri.TryCreate(baseUrl?.Trim(), UriKind.Absolute, out var root) || (root.Scheme != Uri.UriSchemeHttp && root.Scheme != Uri.UriSchemeHttps))
            {
                throw new ArgumentException($"FlareSolverr URL '{baseUrl}' must be an absolute HTTP or HTTPS URL.", nameof(baseUrl));
            }

            _client = client;
            _endpoint = new Uri(root.AbsoluteUri.TrimEnd('/') + "/v1");
            _maxTimeoutMs = Math.Max(10, maxTimeoutSeconds) * 1000;
        }

        // True when a response is a Cloudflare challenge rather than an ordinary error.
        public static bool IsChallenge(HttpResponseMessage response, string body)
        {
            if (response.StatusCode != HttpStatusCode.Forbidden && response.StatusCode != HttpStatusCode.ServiceUnavailable)
            {
                return false;
            }

            if (response.Headers.TryGetValues("cf-mitigated", out var mitigated) && mitigated.Any(v => v.Equals("challenge", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            return body != null && (body.Contains("<title>Just a moment...</title>", StringComparison.OrdinalIgnoreCase) ||
                                    body.Contains("challenges.cloudflare.com", StringComparison.OrdinalIgnoreCase) ||
                                    body.Contains("cf-chl-", StringComparison.OrdinalIgnoreCase));
        }

        // A browser session keeps cookies between requests, which multi-step flows (such as download tickets) need.
        public async Task<string> CreateSession(CancellationToken token)
        {
            using var doc = await Command(new Dictionary<string, object> { ["cmd"] = "sessions.create" }, token).ConfigureAwait(false);
            return doc.RootElement.TryGetProperty("session", out var session) ? session.GetString() : null;
        }

        public async Task DestroySession(string session, CancellationToken token)
        {
            if (string.IsNullOrEmpty(session))
            {
                return;
            }

            using var doc = await Command(new Dictionary<string, object> { ["cmd"] = "sessions.destroy", ["session"] = session }, token).ConfigureAwait(false);
        }

        // waitInSeconds keeps the page open after the challenge, so its scripts can run before the page is returned.
        // emulateMobile asks Gamarr's FlareSolverr image (docker/flaresolverr) to load the page as a phone; stock
        // FlareSolverr ignores it and stays a desktop browser.
        // (FlareSolverr's request.post sends no Referer, which sites such as RomsFun need, so only GET is offered.)
        public async Task<FlareSolverrSolution> Get(Uri url, string session, CancellationToken token, int waitInSeconds = 0, bool emulateMobile = false)
        {
            var command = new Dictionary<string, object>
            {
                ["cmd"] = "request.get",
                ["url"] = url.AbsoluteUri,
                ["maxTimeout"] = _maxTimeoutMs + (waitInSeconds * 1000)
            };

            if (waitInSeconds > 0)
            {
                command["waitInSeconds"] = waitInSeconds;
            }

            if (emulateMobile)
            {
                command["emulateMobile"] = true;
            }

            if (!string.IsNullOrEmpty(session))
            {
                command["session"] = session;
            }

            using var doc = await Command(command, token).ConfigureAwait(false);
            if (!doc.RootElement.TryGetProperty("solution", out var solution) || solution.ValueKind != JsonValueKind.Object)
            {
                throw new FlareSolverrException($"FlareSolverr returned no solution for {url}.");
            }

            var cookies = new List<FlareSolverrCookie>();
            if (solution.TryGetProperty("cookies", out var cookieArray) && cookieArray.ValueKind == JsonValueKind.Array)
            {
                foreach (var cookie in cookieArray.EnumerateArray())
                {
                    var expires = (cookie.TryGetProperty("expiry", out var e) || cookie.TryGetProperty("expires", out e)) && e.TryGetDouble(out var seconds) && seconds > 0
                        ? DateTimeOffset.FromUnixTimeMilliseconds((long)(seconds * 1000)).UtcDateTime
                        : (DateTime?)null;
                    cookies.Add(new FlareSolverrCookie
                    {
                        Name = GetString(cookie, "name"),
                        Value = GetString(cookie, "value"),
                        Domain = GetString(cookie, "domain"),
                        Expires = expires
                    });
                }
            }

            return new FlareSolverrSolution
            {
                Url = Uri.TryCreate(GetString(solution, "url"), UriKind.Absolute, out var final) ? final : url,
                Status = solution.TryGetProperty("status", out var status) && status.TryGetInt32(out var code) ? code : 0,
                Body = UnwrapBrowserText(GetString(solution, "response")),
                UserAgent = GetString(solution, "userAgent"),
                Cookies = cookies
            };
        }

        private async Task<JsonDocument> Command(Dictionary<string, object> command, CancellationToken token)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, _endpoint)
            {
                Content = new StringContent(JsonSerializer.Serialize(command), Encoding.UTF8, "application/json")
            };

            // FlareSolverr's own timeout covers solving; allow a margin on top for the round trip.
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter((command.TryGetValue("maxTimeout", out var max) ? (int)max : _maxTimeoutMs) + 30000);

            HttpResponseMessage response;
            try
            {
                response = await _client.SendAsync(request, HttpCompletionOption.ResponseContentRead, timeout.Token).ConfigureAwait(false);
            }
            catch (HttpRequestException ex)
            {
                throw new FlareSolverrException($"Unable to reach FlareSolverr at {_endpoint}: {ex.Message}", ex);
            }

            using (response)
            {
                var body = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                JsonDocument doc;
                try
                {
                    doc = JsonDocument.Parse(body);
                }
                catch (JsonException)
                {
                    throw new FlareSolverrException($"FlareSolverr at {_endpoint} returned {(int)response.StatusCode} with a non-JSON body.");
                }

                var ok = doc.RootElement.TryGetProperty("status", out var status) && status.GetString() == "ok";
                if (!ok || !response.IsSuccessStatusCode)
                {
                    var message = GetString(doc.RootElement, "message");
                    doc.Dispose();
                    throw new FlareSolverrException($"FlareSolverr failed: {(string.IsNullOrEmpty(message) ? $"HTTP {(int)response.StatusCode}" : message)}");
                }

                return doc;
            }
        }

        // The browser shows a JSON or text response as <html><body><pre>…</pre></body></html>; return the text itself.
        internal static string UnwrapBrowserText(string body)
        {
            if (string.IsNullOrEmpty(body))
            {
                return body ?? string.Empty;
            }

            var match = PreBlock.Match(body);
            return match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value) : body;
        }

        private static string GetString(JsonElement item, string name) =>
            item.ValueKind == JsonValueKind.Object && item.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value.ToString() : string.Empty;
    }

    public class FlareSolverrSolution
    {
        public Uri Url { get; set; }
        public int Status { get; set; }
        public string Body { get; set; }
        public string UserAgent { get; set; }
        public List<FlareSolverrCookie> Cookies { get; set; } = new();
    }

    public class FlareSolverrCookie
    {
        public string Name { get; set; }
        public string Value { get; set; }
        public string Domain { get; set; }
        public DateTime? Expires { get; set; }
    }

    public class FlareSolverrException : Exception
    {
        public FlareSolverrException(string message, Exception inner = null)
            : base(message, inner)
        {
        }
    }
}
