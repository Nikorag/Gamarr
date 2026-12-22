using System.Collections.Generic;
using System.Linq;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Games.Releases;

namespace NzbDrone.Core.Games.Components
{
    public class ResolvedComponent
    {
        // The component the release is of. A new update version is a component not yet saved (Id 0).
        public GameComponent Component { get; set; }

        // Why the release can't be given a component; null when it can.
        public string Problem { get; set; }
    }

    public interface IGameComponentResolver
    {
        // The component of a platform release a parsed release is: the base game, an update version or a DLC.
        // match: what the matcher read from the name, when the release was matched; null when the platform
        // release was chosen some other way (a person, or a tracked download).
        ResolvedComponent Resolve(ParsedGameRelease release, GameReleaseMatch match, Game game, PlatformRelease platformRelease);

        // A DLC already in the library, by its file or folder name: one the game is known to have, or a new
        // DLC of that name.
        GameComponent FindOrAddDlc(Game game, PlatformRelease platformRelease, string name);
    }

    public class GameComponentResolver : IGameComponentResolver
    {
        private readonly IGameComponentService _componentService;

        public GameComponentResolver(IGameComponentService componentService)
        {
            _componentService = componentService;
        }

        public ResolvedComponent Resolve(ParsedGameRelease release, GameReleaseMatch match, Game game, PlatformRelease platformRelease)
        {
            var type = match != null ? match.ComponentType : ComponentTypeOf(release, game);
            var components = _componentService.GetByPlatformReleaseId(platformRelease.Id);

            switch (type)
            {
                case GameReleaseContentType.Update:
                    return ResolveUpdate(release, platformRelease, components);

                case GameReleaseContentType.Dlc:
                    var name = match?.ComponentName ?? GameReleaseMatcher.DlcName(game, release.ComponentTitle);
                    return ResolveDlc(release, name, game, components);

                default:
                    return new ResolvedComponent { Component = components.FirstOrDefault(c => c.IsBase) ?? _componentService.GetBase(platformRelease) };
            }
        }

        public GameComponent FindOrAddDlc(Game game, PlatformRelease platformRelease, string name)
        {
            var parsed = new ParsedGameRelease { ReleaseTitle = name, ComponentTitle = name, ContentType = GameReleaseContentType.Dlc };
            var dlcName = GameReleaseMatcher.DlcName(game, name);
            var resolved = ResolveDlc(parsed, dlcName.IsNotNullOrWhiteSpace() ? dlcName : name, game, _componentService.GetByPlatformReleaseId(platformRelease.Id));

            return resolved.Component ?? _componentService.GetOrAddLocalDlc(platformRelease, dlcName.IsNotNullOrWhiteSpace() ? dlcName : name);
        }

        private static GameReleaseContentType? ComponentTypeOf(ParsedGameRelease release, Game game)
        {
            if (!release.IsComponent || game == null)
            {
                return null;
            }

            // A game whose own title has the word ("... Expansion") is the game.
            var marker = GameTitleNormalizer.Clean(release.ContentMarker);

            return marker.IsNotNullOrWhiteSpace() && game.CleanTitle.Contains(marker) ? null : release.ContentType;
        }

        private static ResolvedComponent ResolveUpdate(ParsedGameRelease release, PlatformRelease platformRelease, List<GameComponent> components)
        {
            if (release.UpdateVersion.IsNullOrWhiteSpace())
            {
                return new ResolvedComponent { Problem = "The update does not say which version it is" };
            }

            var key = UpdateVersion.Normalize(release.UpdateVersion);

            return new ResolvedComponent
            {
                Component = components.FirstOrDefault(c => c.Type == GameComponentType.Update && c.Key == key) ?? new GameComponent
                {
                    GameId = platformRelease.GameId,
                    PlatformReleaseId = platformRelease.Id,
                    Type = GameComponentType.Update,
                    Key = key,
                    Title = $"Update {key}",
                    Monitored = platformRelease.MonitorUpdates
                }
            };
        }

        // The DLC whose name is the one in the release, or whose full name ends with it ("The Witcher 3: Wild Hunt -
        // Hearts of Stone" for "Hearts of Stone").
        private static ResolvedComponent ResolveDlc(ParsedGameRelease release, string name, Game game, List<GameComponent> components)
        {
            var dlcs = components.Where(c => c.Type == GameComponentType.Dlc).ToList();
            var cleanName = GameTitleNormalizer.Clean(name);
            var cleanFull = GameTitleNormalizer.Clean(release.ComponentTitle);

            if (cleanName.IsNullOrWhiteSpace())
            {
                return new ResolvedComponent { Problem = $"The release is DLC of {game?.Title} but does not say which" };
            }

            var exact = dlcs.Where(c => GameTitleNormalizer.Clean(c.Title) == cleanName || GameTitleNormalizer.Clean(c.Title) == cleanFull).ToList();
            var matches = exact.Any() ? exact : dlcs.Where(c => cleanName.Length >= 4 && GameTitleNormalizer.Clean(c.Title).EndsWith(cleanName)).ToList();

            if (matches.Count == 1)
            {
                return new ResolvedComponent { Component = matches[0] };
            }

            return new ResolvedComponent
            {
                Problem = matches.Empty()
                    ? $"{game?.Title} has no DLC called '{name}' (refresh the game to update its DLC list)"
                    : $"'{name}' could be any of {matches.Count} DLC of {game?.Title}"
            };
        }
    }
}
