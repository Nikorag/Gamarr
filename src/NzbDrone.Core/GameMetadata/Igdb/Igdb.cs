using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using FluentValidation.Results;
using NLog;
using NzbDrone.Common.Cache;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Http;
using NzbDrone.Core.Games;
using NzbDrone.Core.Platforms;

namespace NzbDrone.Core.GameMetadata.Igdb
{
    // IGDB (api.igdb.com v4), authenticated with a Twitch application's client credentials.
    public class Igdb : GameMetadataSourceBase<IgdbSettings>
    {
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        private readonly IPlatformRegistry _platformRegistry;
        private readonly ICached<IgdbAccessToken> _tokenCache;

        public Igdb(IHttpClient httpClient,
                    IGameMetadataSourceStatusService statusService,
                    IPlatformRegistry platformRegistry,
                    ICacheManager cacheManager,
                    Logger logger)
            : base(httpClient, statusService, logger)
        {
            _platformRegistry = platformRegistry;
            _tokenCache = cacheManager.GetCache<IgdbAccessToken>(GetType(), "tokens");
        }

        public override string Name => "IGDB";
        public override string SourceKey => ExternalIdSources.Igdb;

        // IGDB allows 4 requests per second per client.
        protected override TimeSpan RateLimit => TimeSpan.FromMilliseconds(260);

        public override List<GameMetadataResult> Search(GameSearchRequest request)
        {
            var where = new List<string>();
            var igdbPlatformIds = IgdbPlatformIds(request.PlatformId);

            if (igdbPlatformIds.Any())
            {
                where.Add($"platforms = ({string.Join(",", igdbPlatformIds)})");
            }

            var query = $"search \"{Escape(request.Term)}\"; fields {IgdbMapper.Fields};" +
                        (where.Any() ? $" where {string.Join(" & ", where)};" : string.Empty) +
                        $" limit {Math.Clamp(request.Limit, 1, 50)};";

            return Query(query).Select(IgdbMapper.Map).ToList();
        }

        public override GameMetadataResult GetGame(string sourceId)
        {
            if (!long.TryParse(sourceId, out var id))
            {
                return null;
            }

            var game = Query($"fields {IgdbMapper.Fields},{IgdbMapper.DlcFields}; where id = {id}; limit 1;").FirstOrDefault(g => g.Id == id);

            return game == null ? null : IgdbMapper.Map(game);
        }

        protected override IEnumerable<ValidationFailure> TestConnection()
        {
            var validation = Settings.Validate();

            if (!validation.IsValid)
            {
                return validation.Errors;
            }

            _tokenCache.Remove(Settings.ClientId);
            Query("fields id; where id = 1074; limit 1;");

            return Enumerable.Empty<ValidationFailure>();
        }

        private List<IgdbGameResource> Query(string body)
        {
            try
            {
                return Post(body, GetToken());
            }
            catch (GameMetadataAuthenticationException)
            {
                // Token revoked or expired early: fetch a new one once before giving up.
                _tokenCache.Remove(Settings.ClientId);
                return Post(body, GetToken());
            }
        }

        private List<IgdbGameResource> Post(string body, string token)
        {
            var request = new HttpRequest($"{Settings.ApiUrl.TrimEnd('/')}/games")
            {
                Method = HttpMethod.Post
            };

            request.Headers.Set("Client-ID", Settings.ClientId);
            request.Headers.Set("Authorization", $"Bearer {token}");
            request.Headers.Accept = "application/json";
            request.Headers.ContentType = "text/plain";
            request.SetContent(body);
            request.ContentSummary = body;

            var response = Execute(request);

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound || response.Content.IsNullOrWhiteSpace())
            {
                return new List<IgdbGameResource>();
            }

            try
            {
                return JsonSerializer.Deserialize<List<IgdbGameResource>>(response.Content, JsonOptions) ?? new List<IgdbGameResource>();
            }
            catch (JsonException ex)
            {
                throw new GameMetadataException("IGDB returned an unexpected response", ex);
            }
        }

        private string GetToken()
        {
            var cached = _tokenCache.Find(Settings.ClientId);

            if (cached != null && cached.ExpiresAt > DateTime.UtcNow.AddMinutes(5))
            {
                return cached.AccessToken;
            }

            var request = new HttpRequestBuilder(Settings.TokenUrl)
                .Post()
                .AddQueryParam("client_id", Settings.ClientId)
                .AddQueryParam("client_secret", Settings.ClientSecret)
                .AddQueryParam("grant_type", "client_credentials")
                .Build();

            HttpResponse response;

            try
            {
                response = Execute(request);
            }
            catch (HttpException ex) when (ex.Response.StatusCode == System.Net.HttpStatusCode.BadRequest)
            {
                throw new GameMetadataAuthenticationException(Name, "Twitch rejected the client ID or secret", ex);
            }

            if (!response.HasHttpError && response.Content.IsNotNullOrWhiteSpace())
            {
                var token = JsonSerializer.Deserialize<IgdbTokenResource>(response.Content, JsonOptions);

                if (token?.AccessToken.IsNotNullOrWhiteSpace() == true)
                {
                    var accessToken = new IgdbAccessToken { AccessToken = token.AccessToken, ExpiresAt = DateTime.UtcNow.AddSeconds(token.ExpiresIn) };
                    _tokenCache.Set(Settings.ClientId, accessToken, TimeSpan.FromSeconds(Math.Max(60, token.ExpiresIn)));

                    return accessToken.AccessToken;
                }
            }

            throw new GameMetadataAuthenticationException(Name, "Twitch did not return an access token");
        }

        private List<string> IgdbPlatformIds(string platformId)
        {
            var platform = _platformRegistry.Find(platformId);

            if (platform == null || !platform.ProviderIds.TryGetValue(ExternalIdSources.Igdb, out var ids))
            {
                return new List<string>();
            }

            return ids;
        }

        private static string Escape(string term)
        {
            return (term ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }

    public class IgdbAccessToken
    {
        public string AccessToken { get; set; }
        public DateTime ExpiresAt { get; set; }
    }
}
