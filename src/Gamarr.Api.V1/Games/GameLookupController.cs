using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Core.GameMetadata;
using NzbDrone.Core.Games;
using NzbDrone.Core.MediaCover;
using NzbDrone.Core.Platforms;
using Sonarr.Http;

namespace Gamarr.Api.V1.Games
{
    [V1ApiController("game/lookup")]
    public class GameLookupController : Controller
    {
        private readonly IGameLookupService _lookupService;
        private readonly IGameService _gameService;
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly IPlatformRegistry _platformRegistry;
        private readonly IMediaCoverProxy _mediaCoverProxy;

        public GameLookupController(IGameLookupService lookupService,
                                    IGameService gameService,
                                    IPlatformReleaseService platformReleaseService,
                                    IPlatformRegistry platformRegistry,
                                    IMediaCoverProxy mediaCoverProxy)
        {
            _lookupService = lookupService;
            _gameService = gameService;
            _platformReleaseService = platformReleaseService;
            _platformRegistry = platformRegistry;
            _mediaCoverProxy = mediaCoverProxy;
        }

        // term may be a title, a title with a platform ("mario kart n64"), or "igdb:1074".
        [HttpGet]
        [Produces("application/json")]
        public IEnumerable<GameLookupResource> Search([FromQuery] string term)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return Enumerable.Empty<GameLookupResource>();
            }

            return _lookupService.Search(term.Trim()).Select(Map).ToList();
        }

        private GameLookupResource Map(GameMetadataResult result)
        {
            var resource = result.ToLookupResource(_platformRegistry);

            foreach (var image in resource.Images)
            {
                image.Url = _mediaCoverProxy.RegisterUrl(image.RemoteUrl);
            }

            var existing = _gameService.FindByMetadataId(result.Source, result.SourceId)
                ?? result.ExternalIds.Select(e => _gameService.FindByExternalId(e.Source, e.ExternalId)).FirstOrDefault(g => g != null);

            if (existing != null)
            {
                resource.GameId = existing.Id;
                resource.TitleSlug = existing.TitleSlug;

                var owned = _platformReleaseService.GetByGameId(existing.Id).Select(r => r.PlatformId).ToHashSet();
                resource.Platforms.ForEach(p => p.InLibrary = owned.Contains(p.PlatformId));
            }

            return resource;
        }
    }
}
