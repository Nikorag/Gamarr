using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.DecisionEngine.Specifications;
using NzbDrone.Core.Download;
using NzbDrone.Core.Games;
using NzbDrone.Core.History;
using NzbDrone.Core.Profiles.Qualities;
using Sonarr.Api.V3.CustomFormats;
using Sonarr.Http;
using Sonarr.Http.Extensions;

namespace Gamarr.Api.V1.History
{
    [V1ApiController]
    public class HistoryController : Controller
    {
        private readonly IHistoryService _historyService;
        private readonly ICustomFormatCalculationService _formatCalculator;
        private readonly IUpgradableSpecification _upgradableSpecification;
        private readonly IFailedDownloadService _failedDownloadService;
        private readonly IGameService _gameService;
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly IQualityProfileService _qualityProfileService;

        public HistoryController(IHistoryService historyService,
                                 ICustomFormatCalculationService formatCalculator,
                                 IUpgradableSpecification upgradableSpecification,
                                 IFailedDownloadService failedDownloadService,
                                 IGameService gameService,
                                 IPlatformReleaseService platformReleaseService,
                                 IQualityProfileService qualityProfileService)
        {
            _historyService = historyService;
            _formatCalculator = formatCalculator;
            _upgradableSpecification = upgradableSpecification;
            _failedDownloadService = failedDownloadService;
            _gameService = gameService;
            _platformReleaseService = platformReleaseService;
            _qualityProfileService = qualityProfileService;
        }

        [HttpGet]
        [Produces("application/json")]
        public PagingResource<HistoryResource> GetHistory([FromQuery] PagingRequestResource paging,
                                                          [FromQuery(Name = "eventType")] int[] eventTypes,
                                                          int? platformReleaseId,
                                                          string downloadId,
                                                          [FromQuery] int[] gameIds = null,
                                                          [FromQuery] int[] languages = null,
                                                          [FromQuery] int[] quality = null)
        {
            var pagingResource = new PagingResource<HistoryResource>(paging);
            var pagingSpec = pagingResource.MapToPagingSpec<HistoryResource, GameHistory>(
                new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "date",
                    "games.sortTitle"
                },
                "date",
                SortDirection.Descending);

            if (eventTypes != null && eventTypes.Any())
            {
                pagingSpec.FilterExpressions.Add(v => eventTypes.Contains((int)v.EventType));
            }

            if (platformReleaseId.HasValue)
            {
                pagingSpec.FilterExpressions.Add(h => h.PlatformReleaseId == platformReleaseId);
            }

            if (downloadId.IsNotNullOrWhiteSpace())
            {
                pagingSpec.FilterExpressions.Add(h => h.DownloadId == downloadId);
            }

            if (gameIds != null && gameIds.Any())
            {
                pagingSpec.FilterExpressions.Add(h => gameIds.Contains(h.GameId));
            }

            var profiles = new Dictionary<int, QualityProfile>();

            return pagingSpec.ApplyToPage(h => _historyService.Paged(pagingSpec, languages, quality), h => MapToResource(h, profiles));
        }

        [HttpGet("since")]
        [Produces("application/json")]
        public List<HistoryResource> GetHistorySince(DateTime date, GameHistoryEventType? eventType = null)
        {
            var profiles = new Dictionary<int, QualityProfile>();

            return _historyService.Since(date, eventType).Select(h => MapToResource(h, profiles)).ToList();
        }

        [HttpGet("game")]
        [Produces("application/json")]
        public List<HistoryResource> GetGameHistory(int gameId, int? platformReleaseId, GameHistoryEventType? eventType = null)
        {
            var game = _gameService.GetGame(gameId);
            var platformReleases = _platformReleaseService.GetByGameId(gameId).ToDictionary(r => r.Id);
            var profiles = new Dictionary<int, QualityProfile>();

            return _historyService.GetByGame(gameId, eventType)
                                  .Where(h => !platformReleaseId.HasValue || h.PlatformReleaseId == platformReleaseId)
                                  .Select(h =>
                                  {
                                      h.Game = game;
                                      h.PlatformRelease = platformReleases.GetValueOrDefault(h.PlatformReleaseId);

                                      return MapToResource(h, profiles);
                                  })
                                  .ToList();
        }

        [HttpPost("failed/{id}")]
        public object MarkAsFailed([FromRoute] int id)
        {
            _failedDownloadService.MarkAsFailed(id);
            return new { };
        }

        private HistoryResource MapToResource(GameHistory model, Dictionary<int, QualityProfile> profiles)
        {
            var resource = model.ToResource();
            var customFormats = _formatCalculator.ParseCustomFormat(model);

            resource.CustomFormats = customFormats.ToResource(false);

            if (model.PlatformRelease != null)
            {
                var profileId = model.PlatformRelease.QualityProfileId;

                if (!profiles.TryGetValue(profileId, out var profile))
                {
                    profile = _qualityProfileService.Get(profileId);
                    profiles[profileId] = profile;
                }

                resource.CustomFormatScore = profile.CalculateCustomFormatScore(customFormats);
                resource.QualityCutoffNotMet = _upgradableSpecification.QualityCutoffNotMet(profile, model.Quality);
            }

            return resource;
        }
    }
}
