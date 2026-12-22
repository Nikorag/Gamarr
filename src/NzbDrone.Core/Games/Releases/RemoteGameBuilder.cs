using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.Games.Components;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.Games.Releases
{
    // Rebuilds what Gamarr knows about a release for a platform release that is already decided on (pending,
    // overridden by the user, or being tracked in a download client).
    public interface IRemoteGameBuilder
    {
        RemoteGame Build(ReleaseInfo release, PlatformRelease platformRelease, Game game, ReleaseSourceType releaseSource, bool matchOverridden);
        void Augment(RemoteGame remoteGame);
    }

    public class RemoteGameBuilder : IRemoteGameBuilder
    {
        private readonly IGameReleaseParser _releaseParser;
        private readonly IGameService _gameService;
        private readonly ICustomFormatCalculationService _formatCalculator;
        private readonly IGameComponentResolver _componentResolver;

        public RemoteGameBuilder(IGameReleaseParser releaseParser, IGameService gameService, ICustomFormatCalculationService formatCalculator, IGameComponentResolver componentResolver)
        {
            _componentResolver = componentResolver;
            _releaseParser = releaseParser;
            _gameService = gameService;
            _formatCalculator = formatCalculator;
        }

        public RemoteGame Build(ReleaseInfo release, PlatformRelease platformRelease, Game game, ReleaseSourceType releaseSource, bool matchOverridden)
        {
            var remoteGame = new RemoteGame
            {
                Release = release,
                ParsedRelease = _releaseParser.Parse(release.Title),
                Game = game ?? _gameService.GetGame(platformRelease.GameId),
                PlatformRelease = platformRelease,
                MatchOverridden = matchOverridden,
                ReleaseSource = releaseSource,
                DownloadAllowed = true
            };

            Augment(remoteGame);

            return remoteGame;
        }

        // Quality and custom formats depend on the platform the release is for.
        public void Augment(RemoteGame remoteGame)
        {
            var parsed = remoteGame.ParsedRelease;

            var component = _componentResolver.Resolve(parsed, remoteGame.Match, remoteGame.Game, remoteGame.PlatformRelease);

            remoteGame.Component = component.Component;
            remoteGame.ComponentProblem = component.Problem;
            remoteGame.Languages = parsed.Languages;
            remoteGame.Quality = RomQualityParser.Parse(parsed, remoteGame.PlatformRelease.PlatformId);
            remoteGame.CustomFormats = _formatCalculator.ParseCustomFormat(remoteGame, remoteGame.Release.Size);
            remoteGame.CustomFormatScore = remoteGame.PlatformRelease.QualityProfile?.Value?.CalculateCustomFormatScore(remoteGame.CustomFormats) ?? 0;
        }
    }
}
