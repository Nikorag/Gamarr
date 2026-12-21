using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using FluentValidation.Results;
using NLog;
using NzbDrone.Common.Http;
using NzbDrone.Core.ThingiProvider;

namespace NzbDrone.Core.GameMetadata
{
    // Shared plumbing for metadata sources: provider boilerplate, rate limiting, timeouts,
    // bounded retries for transient failures, and status (back-off) bookkeeping.
    public abstract class GameMetadataSourceBase<TSettings> : IGameMetadataSource
        where TSettings : IProviderConfig, new()
    {
        protected readonly IHttpClient _httpClient;
        protected readonly IGameMetadataSourceStatusService _statusService;
        protected readonly Logger _logger;

        protected GameMetadataSourceBase(IHttpClient httpClient, IGameMetadataSourceStatusService statusService, Logger logger)
        {
            _httpClient = httpClient;
            _statusService = statusService;
            _logger = logger;
        }

        public abstract string Name { get; }
        public abstract string SourceKey { get; }
        public virtual bool SupportsSearch => true;

        public Type ConfigContract => typeof(TSettings);
        public virtual ProviderMessage Message => null;
        public ProviderDefinition Definition { get; set; }
        protected TSettings Settings => (TSettings)Definition.Settings;

        // Minimum gap between requests to this source, shared by every Gamarr thread.
        protected abstract TimeSpan RateLimit { get; }
        protected virtual TimeSpan RequestTimeout => TimeSpan.FromSeconds(20);
        protected virtual int MaxAttempts => 3;

        // Overridable for tests so retries don't sleep.
        protected virtual Action<TimeSpan> Sleep { get; } = Thread.Sleep;

        public virtual IEnumerable<ProviderDefinition> DefaultDefinitions
        {
            get
            {
                yield return new GameMetadataSourceDefinition
                {
                    Name = Name,
                    EnableSearch = false,
                    EnableRefresh = false,
                    Implementation = GetType().Name,
                    Settings = new TSettings()
                };
            }
        }

        public abstract List<GameMetadataResult> Search(GameSearchRequest request);
        public abstract GameMetadataResult GetGame(string sourceId);

        public ValidationResult Test()
        {
            var failures = new List<ValidationFailure>();

            try
            {
                failures.AddRange(TestConnection());
            }
            catch (GameMetadataAuthenticationException ex)
            {
                _logger.Warn(ex, "Authentication failed for {0}", Name);
                failures.Add(new ValidationFailure(string.Empty, $"Authentication failed: {ex.Message}"));
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Unable to connect to {0}", Name);
                failures.Add(new ValidationFailure(string.Empty, $"Unable to connect to {Name}: {ex.Message}"));
            }

            return new ValidationResult(failures);
        }

        // Validate credentials and make a cheap real request.
        protected abstract IEnumerable<ValidationFailure> TestConnection();

        public virtual object RequestAction(string stage, IDictionary<string, string> query)
        {
            return null;
        }

        protected HttpResponse Execute(HttpRequest request)
        {
            request.RateLimitKey = SourceKey;
            request.RateLimit = RateLimit;
            request.RequestTimeout = RequestTimeout;
            request.SuppressHttpErrorStatusCodes = new[] { HttpStatusCode.NotFound };

            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    var response = _httpClient.Execute(request);
                    RecordSuccess();

                    return response;
                }
                catch (TooManyRequestsException ex)
                {
                    if (attempt >= MaxAttempts)
                    {
                        RecordFailure(ex.RetryAfter);
                        throw new GameMetadataSourceUnavailableException(Name, "rate limit exceeded", ex);
                    }

                    Backoff(attempt, ex.RetryAfter);
                }
                catch (HttpException ex) when (ex.Response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                {
                    RecordFailure();
                    throw new GameMetadataAuthenticationException(Name, $"HTTP {(int)ex.Response.StatusCode}", ex);
                }
                catch (HttpException ex) when ((int)ex.Response.StatusCode >= 500)
                {
                    if (attempt >= MaxAttempts)
                    {
                        RecordFailure();
                        throw new GameMetadataSourceUnavailableException(Name, $"HTTP {(int)ex.Response.StatusCode}", ex);
                    }

                    Backoff(attempt);
                }
                catch (Exception ex) when (ex is WebException or HttpRequestException or System.Threading.Tasks.TaskCanceledException or TimeoutException)
                {
                    if (attempt >= MaxAttempts)
                    {
                        RecordFailure();
                        throw new GameMetadataSourceUnavailableException(Name, ex.Message, ex);
                    }

                    Backoff(attempt);
                }
            }
        }

        private void Backoff(int attempt, TimeSpan retryAfter = default)
        {
            var delay = retryAfter > TimeSpan.Zero ? retryAfter : TimeSpan.FromSeconds(Math.Pow(2, attempt - 1));

            if (delay > TimeSpan.FromSeconds(30))
            {
                delay = TimeSpan.FromSeconds(30);
            }

            _logger.Debug("{0} request failed (attempt {1}/{2}), retrying in {3}", Name, attempt, MaxAttempts, delay);
            Sleep(delay);
        }

        private void RecordSuccess()
        {
            if (Definition?.Id > 0)
            {
                _statusService.RecordSuccess(Definition.Id);
            }
        }

        private void RecordFailure(TimeSpan minimumBackOff = default)
        {
            if (Definition?.Id > 0)
            {
                _statusService.RecordFailure(Definition.Id, minimumBackOff);
            }
        }

        public override string ToString()
        {
            return Definition?.Name ?? Name;
        }
    }
}
