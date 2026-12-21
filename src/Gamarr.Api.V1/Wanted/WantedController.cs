using System.Collections.Generic;
using System.Linq;
using Gamarr.Api.V1.Games;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Core.Games;
using Sonarr.Http;

namespace Gamarr.Api.V1.Wanted
{
    // Monitored platform releases with no files (missing) or whose files are all below the profile's cutoff.
    // Searching them is done with the MissingGameSearch, CutoffUnmetGameSearch and GameSearch commands.
    [V1ApiController("wanted")]
    public class WantedController : Controller
    {
        private readonly IWantedService _wantedService;
        private readonly IGameService _gameService;
        private readonly IGameResourceBuilder _resourceBuilder;

        public WantedController(IWantedService wantedService, IGameService gameService, IGameResourceBuilder resourceBuilder)
        {
            _wantedService = wantedService;
            _gameService = gameService;
            _resourceBuilder = resourceBuilder;
        }

        [HttpGet("missing")]
        [Produces("application/json")]
        public List<WantedResource> GetMissing()
        {
            return Map(_wantedService.Missing());
        }

        [HttpGet("cutoff")]
        [Produces("application/json")]
        public List<WantedResource> GetCutoffUnmet()
        {
            return Map(_wantedService.CutoffUnmet());
        }

        private List<WantedResource> Map(List<PlatformRelease> releases)
        {
            var games = _gameService.GetGames(releases.Select(r => r.GameId).Distinct()).ToDictionary(g => g.Id);

            return releases.Where(r => games.ContainsKey(r.GameId))
                           .Select(r => new WantedResource
                           {
                               GameId = r.GameId,
                               GameTitle = games[r.GameId].Title,
                               SortTitle = games[r.GameId].SortTitle,
                               Year = games[r.GameId].Year,
                               PlatformRelease = _resourceBuilder.Build(r)
                           })
                           .OrderBy(w => w.SortTitle)
                           .ThenBy(w => w.PlatformRelease.PlatformId)
                           .ToList();
        }
    }

    public class WantedResource
    {
        public int GameId { get; set; }
        public string GameTitle { get; set; }
        public string SortTitle { get; set; }
        public int Year { get; set; }
        public PlatformReleaseResource PlatformRelease { get; set; }
    }
}
