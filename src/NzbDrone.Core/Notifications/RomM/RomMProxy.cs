using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using Newtonsoft.Json;
using NLog;
using NzbDrone.Common.Http;
using NzbDrone.Common.Serializer;

namespace NzbDrone.Core.Notifications.RomM
{
    public class RomMException : Exception
    {
        public RomMException(string message, Exception inner = null)
            : base(message, inner)
        {
        }
    }

    public class RomMHeartbeat
    {
        [JsonProperty("SYSTEM")]
        public RomMSystem System { get; set; }
    }

    public class RomMSystem
    {
        [JsonProperty("VERSION")]
        public string Version { get; set; }
    }

    public class RomMPlatform
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("slug")]
        public string Slug { get; set; }

        [JsonProperty("fs_slug")]
        public string FsSlug { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }
    }

    public class RomMRom
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("platform_id")]
        public int PlatformId { get; set; }

        [JsonProperty("fs_name")]
        public string FsName { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("sha1_hash")]
        public string Sha1Hash { get; set; }
    }

    public class RomMRomPage
    {
        [JsonProperty("items")]
        public List<RomMRom> Items { get; set; }
    }

    public enum RomMScanResult
    {
        Started,
        AlreadyRunning
    }

    // RomM's REST API (romm 5.4 or later): client API tokens are sent as a bearer token.
    public interface IRomMProxy
    {
        string GetVersion(RomMSettings settings);
        void CheckToken(RomMSettings settings);
        void CheckCanScan(RomMSettings settings);
        RomMScanResult Scan(RomMSettings settings, IReadOnlyCollection<string> platformFolders);
        List<RomMPlatform> GetPlatforms(RomMSettings settings);
        List<RomMRom> SearchRoms(RomMSettings settings, int platformId, string searchTerm);
    }

    public class RomMProxy : IRomMProxy
    {
        private readonly IHttpClient _httpClient;
        private readonly Logger _logger;

        public RomMProxy(IHttpClient httpClient, Logger logger)
        {
            _httpClient = httpClient;
            _logger = logger;
        }

        public string GetVersion(RomMSettings settings)
        {
            // Needs no token.
            var request = Builder(settings, "api/heartbeat", false).Build();

            return Execute<RomMHeartbeat>(request)?.System?.Version;
        }

        public void CheckToken(RomMSettings settings)
        {
            Execute(Builder(settings, "api/users/me").Build());
        }

        public void CheckCanScan(RomMSettings settings)
        {
            Execute(Builder(settings, "api/tasks/status").Build());
        }

        public RomMScanResult Scan(RomMSettings settings, IReadOnlyCollection<string> platformFolders)
        {
            var request = Builder(settings, "api/tasks/scan").Post().Build();
            request.Headers.ContentType = "application/json";

            // A quick scan adds new files and reconciles known ones with disk, without rescanning everything.
            var body = new Dictionary<string, object> { ["type"] = "quick" };

            if (platformFolders.Any())
            {
                body["platform_fs_slugs"] = platformFolders;
            }

            request.SetContent(body.ToJson());

            try
            {
                Execute(request);

                return RomMScanResult.Started;
            }
            catch (RomMException ex) when (ex.InnerException is HttpException http && http.Response.StatusCode == HttpStatusCode.Conflict)
            {
                return RomMScanResult.AlreadyRunning;
            }
        }

        public List<RomMPlatform> GetPlatforms(RomMSettings settings)
        {
            return Execute<List<RomMPlatform>>(Builder(settings, "api/platforms").Build()) ?? new List<RomMPlatform>();
        }

        public List<RomMRom> SearchRoms(RomMSettings settings, int platformId, string searchTerm)
        {
            var request = Builder(settings, "api/roms")
                .AddQueryParam("platform_ids", platformId)
                .AddQueryParam("search_term", searchTerm)
                .AddQueryParam("limit", 50)
                .AddQueryParam("with_char_index", "false")
                .AddQueryParam("with_rom_id_index", "false")
                .Build();

            return Execute<RomMRomPage>(request)?.Items ?? new List<RomMRom>();
        }

        private static HttpRequestBuilder Builder(RomMSettings settings, string resource, bool authenticated = true)
        {
            var builder = new HttpRequestBuilder(settings.Url.TrimEnd('/'))
                .Resource(resource)
                .Accept(HttpAccept.Json);

            if (authenticated)
            {
                builder.SetHeader("Authorization", $"Bearer {settings.ApiToken}");
            }

            return builder;
        }

        private T Execute<T>(HttpRequest request)
            where T : class, new()
        {
            var response = Execute(request);

            try
            {
                return Json.Deserialize<T>(response.Content);
            }
            catch (JsonException ex)
            {
                throw new RomMException("RomM sent a response Gamarr couldn't read. Is this the RomM address?", ex);
            }
        }

        private HttpResponse Execute(HttpRequest request)
        {
            try
            {
                return _httpClient.Execute(request);
            }
            catch (HttpException ex)
            {
                var message = ex.Response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized => "RomM rejected the API token",
                    HttpStatusCode.Forbidden => "The API token isn't allowed to do this; it needs the tasks.run, platforms.read and roms.read scopes",
                    HttpStatusCode.NotFound => "RomM doesn't have this endpoint; Gamarr needs RomM 5.4 or later",
                    HttpStatusCode.Conflict => "RomM is already scanning",
                    HttpStatusCode.ServiceUnavailable => "RomM's scan worker isn't running",
                    _ => $"RomM returned {(int)ex.Response.StatusCode}"
                };

                _logger.Debug(ex, "RomM request failed: {0}", request.Url);

                throw new RomMException(message, ex);
            }
            catch (WebException ex)
            {
                throw new RomMException($"Couldn't connect to RomM: {ex.Message}", ex);
            }
        }
    }
}
