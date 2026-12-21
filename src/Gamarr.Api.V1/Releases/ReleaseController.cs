using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using NLog;
using NzbDrone.Common.Cache;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.Download;
using NzbDrone.Core.Exceptions;
using NzbDrone.Core.Games;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.IndexerSearch;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Validation;
using Sonarr.Http;
using Sonarr.Http.REST;

namespace Gamarr.Api.V1.Releases
{
    [V1ApiController]
    public class ReleaseController : RestController<ReleaseResource>
    {
        private readonly IFetchAndParseRss _rssFetcherAndParser;
        private readonly ISearchForReleases _releaseSearchService;
        private readonly IMakeDownloadDecision _downloadDecisionMaker;
        private readonly IPrioritizeDownloadDecision _prioritizeDownloadDecision;
        private readonly IDownloadService _downloadService;
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly IQualityProfileService _qualityProfileService;
        private readonly IConfigService _configService;
        private readonly Logger _logger;
        private readonly ICached<RemoteGame> _remoteGameCache;

        public ReleaseController(IFetchAndParseRss rssFetcherAndParser,
                                 ISearchForReleases releaseSearchService,
                                 IMakeDownloadDecision downloadDecisionMaker,
                                 IPrioritizeDownloadDecision prioritizeDownloadDecision,
                                 IDownloadService downloadService,
                                 IPlatformReleaseService platformReleaseService,
                                 IQualityProfileService qualityProfileService,
                                 IConfigService configService,
                                 ICacheManager cacheManager,
                                 Logger logger)
        {
            _rssFetcherAndParser = rssFetcherAndParser;
            _releaseSearchService = releaseSearchService;
            _downloadDecisionMaker = downloadDecisionMaker;
            _prioritizeDownloadDecision = prioritizeDownloadDecision;
            _downloadService = downloadService;
            _platformReleaseService = platformReleaseService;
            _qualityProfileService = qualityProfileService;
            _configService = configService;
            _logger = logger;

            PostValidator.RuleFor(s => s.IndexerId).ValidId();
            PostValidator.RuleFor(s => s.Guid).NotEmpty();
            PostValidator.RuleFor(s => s.OverridePlatformReleaseId).NotNull().When(s => s.ShouldOverride == true);

            _remoteGameCache = cacheManager.GetCache<RemoteGame>(GetType(), "remoteGames");
        }

        [NonAction]
        public override ActionResult<ReleaseResource> GetResourceByIdWithErrorHandler(int id)
        {
            return base.GetResourceByIdWithErrorHandler(id);
        }

        protected override ReleaseResource GetResourceById(int id)
        {
            throw new NotImplementedException();
        }

        // Interactive search for one platform release, or the indexers' recent feeds when none is given.
        [HttpGet]
        [Produces("application/json")]
        public async Task<List<ReleaseResource>> GetReleases(int? platformReleaseId)
        {
            List<DownloadDecision> decisions;

            try
            {
                decisions = platformReleaseId.HasValue
                    ? await _releaseSearchService.PlatformReleaseSearch(platformReleaseId.Value, false, true, true)
                    : _downloadDecisionMaker.GetRssDecision(await _rssFetcherAndParser.Fetch());
            }
            catch (SearchFailedException ex)
            {
                throw new NzbDroneClientException(HttpStatusCode.BadRequest, ex.Message);
            }
            catch (Exception ex) when (ex is not NzbDroneClientException)
            {
                _logger.Error(ex, "Release search failed: " + ex.Message);
                throw new NzbDroneClientException(HttpStatusCode.InternalServerError, ex.Message);
            }

            return MapDecisions(_prioritizeDownloadDecision.PrioritizeDecisions(decisions));
        }

        // Grab a release from the last search. With ShouldOverride the release is grabbed for the platform release
        // the user picked, whatever it matched (or failed to match) on its own.
        [HttpPost]
        [Consumes("application/json")]
        public async Task<object> DownloadRelease([FromBody] ReleaseResource release)
        {
            var remoteGame = _remoteGameCache.Find(GetCacheKey(release));

            if (remoteGame == null)
            {
                _logger.Debug("Couldn't find requested release in cache, cache timeout probably expired.");
                throw new NzbDroneClientException(HttpStatusCode.NotFound, "Couldn't find requested release in cache, try searching again");
            }

            if (release.ShouldOverride == true)
            {
                var platformRelease = _platformReleaseService.Get(new[] { release.OverridePlatformReleaseId.Value }).FirstOrDefault();

                if (platformRelease == null)
                {
                    throw new NzbDroneClientException(HttpStatusCode.NotFound, "Platform release not found");
                }

                _logger.Info("Release '{0}' manually matched to platform release {1}", remoteGame.Release.Title, platformRelease.Id);
                remoteGame = _downloadDecisionMaker.Override(remoteGame.Release, platformRelease, remoteGame.ReleaseSource);
            }

            if (remoteGame.PlatformRelease == null)
            {
                throw new NzbDroneClientException(HttpStatusCode.NotFound, "The release didn't match a game in the library, pick the game it belongs to");
            }

            try
            {
                await _downloadService.DownloadReport(remoteGame, release.DownloadClientId);
            }
            catch (ReleaseDownloadException ex)
            {
                _logger.Error(ex, ex.Message);
                throw new NzbDroneClientException(HttpStatusCode.Conflict, "Getting release from indexer failed");
            }

            return release;
        }

        private List<ReleaseResource> MapDecisions(IEnumerable<DownloadDecision> decisions)
        {
            var result = new List<ReleaseResource>();
            var profiles = new Dictionary<int, QualityProfile>();

            foreach (var decision in decisions)
            {
                var resource = decision.ToResource(_configService.MatchConfidenceThreshold);
                resource.ReleaseWeight = result.Count;
                resource.QualityWeight = QualityWeight(decision.RemoteGame, profiles);

                _remoteGameCache.Set(GetCacheKey(resource), decision.RemoteGame, TimeSpan.FromMinutes(30));
                result.Add(resource);
            }

            return result;
        }

        private int QualityWeight(RemoteGame remoteGame, Dictionary<int, QualityProfile> profiles)
        {
            if (remoteGame.Quality == null || remoteGame.PlatformRelease == null)
            {
                return 0;
            }

            var profileId = remoteGame.PlatformRelease.QualityProfileId;

            if (!profiles.TryGetValue(profileId, out var profile))
            {
                profile = _qualityProfileService.Get(profileId);
                profiles[profileId] = profile;
            }

            var weight = profile.GetIndex(remoteGame.Quality.Quality).Index * 100;
            weight += remoteGame.Quality.Revision.Real * 10;
            weight += remoteGame.Quality.Revision.Version;

            return weight;
        }

        private static string GetCacheKey(ReleaseResource resource)
        {
            return string.Concat(resource.IndexerId, "_", resource.Guid);
        }
    }
}
