using System.Linq;
using Gamarr.Api.V1.Releases;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Parser.Model;
using Sonarr.Http;

namespace Gamarr.Api.V1.Parse
{
    // Shows how a release title is parsed, which library entry it matches and which custom formats it gets,
    // without searching an indexer. Used by "Test Parsing" in the custom format settings.
    [V1ApiController("parse")]
    public class ParseController : Controller
    {
        private readonly IGameReleaseParser _releaseParser;
        private readonly IGameReleaseMatcher _matcher;
        private readonly IGameService _gameService;
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly IRemoteGameBuilder _remoteGameBuilder;
        private readonly ICustomFormatCalculationService _formatCalculator;
        private readonly IConfigService _configService;

        public ParseController(IGameReleaseParser releaseParser,
                               IGameReleaseMatcher matcher,
                               IGameService gameService,
                               IPlatformReleaseService platformReleaseService,
                               IRemoteGameBuilder remoteGameBuilder,
                               ICustomFormatCalculationService formatCalculator,
                               IConfigService configService)
        {
            _releaseParser = releaseParser;
            _matcher = matcher;
            _gameService = gameService;
            _platformReleaseService = platformReleaseService;
            _remoteGameBuilder = remoteGameBuilder;
            _formatCalculator = formatCalculator;
            _configService = configService;
        }

        [HttpGet]
        [Produces("application/json")]
        public ActionResult<ReleaseResource> Parse(string title)
        {
            if (title.IsNullOrWhiteSpace())
            {
                return BadRequest("title is required");
            }

            var parsed = _releaseParser.Parse(title);

            var remoteGame = new RemoteGame
            {
                Release = new ReleaseInfo { Title = title },
                ParsedRelease = parsed,
                Languages = parsed.Languages,
                Quality = RomQualityParser.Parse(parsed, parsed.PlatformId)
            };

            if (parsed.Title.IsNullOrWhiteSpace())
            {
                var unparsed = new DownloadDecision(remoteGame, new DownloadRejection(DownloadRejectionReason.UnableToParse, "Unable to parse release"));

                return unparsed.ToResource(_configService.MatchConfidenceThreshold);
            }

            var games = _gameService.GetAllGames();
            var match = _matcher.Match(parsed, games, _platformReleaseService.GetAll());

            remoteGame.Match = match;

            if (match.IsMatch)
            {
                remoteGame.PlatformRelease = match.PlatformRelease;
                remoteGame.Game = games.FirstOrDefault(g => g.Id == match.PlatformRelease.GameId) ?? match.Game;

                // Quality and custom formats depend on the platform and profile of the matched release.
                _remoteGameBuilder.Augment(remoteGame);
            }
            else
            {
                // No profile to score against, but which formats the title matches is still worth showing.
                remoteGame.CustomFormats = _formatCalculator.ParseCustomFormat(remoteGame, 0);
            }

            var rejections = match.Rejections
                .Select(r => new DownloadRejection(match.IsAmbiguous ? DownloadRejectionReason.AmbiguousMatch : DownloadRejectionReason.UnknownGame, r))
                .ToArray();

            return new DownloadDecision(remoteGame, rejections).ToResource(_configService.MatchConfidenceThreshold);
        }
    }
}
