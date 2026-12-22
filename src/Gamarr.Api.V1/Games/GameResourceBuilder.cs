using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Components;
using NzbDrone.Core.Platforms;

namespace Gamarr.Api.V1.Games
{
    public interface IGameResourceBuilder
    {
        GameResource Build(Game game);
        List<GameResource> Build(List<Game> games);
        PlatformReleaseResource Build(PlatformRelease release);
    }

    // Assembles game resources with their platform releases, file statistics and local artwork URLs,
    // loading related rows in bulk so the library endpoint stays one query per table.
    public class GameResourceBuilder : IGameResourceBuilder
    {
        private readonly IPlatformReleaseRepository _releaseRepository;
        private readonly IGameFileRepository _fileRepository;
        private readonly IGameExternalIdRepository _externalIdRepository;
        private readonly IPlatformRegistry _platformRegistry;
        private readonly IMapGameCoversToLocal _coverMapper;
        private readonly IGameComponentRepository _componentRepository;

        public GameResourceBuilder(IPlatformReleaseRepository releaseRepository,
                                   IGameFileRepository fileRepository,
                                   IGameComponentRepository componentRepository,
                                   IGameExternalIdRepository externalIdRepository,
                                   IPlatformRegistry platformRegistry,
                                   IMapGameCoversToLocal coverMapper)
        {
            _releaseRepository = releaseRepository;
            _fileRepository = fileRepository;
            _componentRepository = componentRepository;
            _externalIdRepository = externalIdRepository;
            _platformRegistry = platformRegistry;
            _coverMapper = coverMapper;
        }

        public GameResource Build(Game game)
        {
            var releases = _releaseRepository.GetByGameId(game.Id);
            var files = _fileRepository.GetByGameId(game.Id);

            return Map(game, releases, files, _externalIdRepository.GetByGameId(game.Id), _componentRepository.GetNonBaseIds());
        }

        public List<GameResource> Build(List<Game> games)
        {
            var releases = _releaseRepository.All().ToLookup(r => r.GameId);
            var files = _fileRepository.All().ToLookup(f => f.GameId);
            var externalIds = _externalIdRepository.All().ToLookup(e => e.GameId);
            var nonBase = _componentRepository.GetNonBaseIds();

            return games.Select(g => Map(g, releases[g.Id].ToList(), files[g.Id].ToList(), externalIds[g.Id].ToList(), nonBase)).ToList();
        }

        public PlatformReleaseResource Build(PlatformRelease release)
        {
            return release.ToResource(_platformRegistry.Find(release.PlatformId), _fileRepository.GetByPlatformReleaseId(release.Id), _componentRepository.GetNonBaseIds());
        }

        private GameResource Map(Game game, List<PlatformRelease> releases, List<GameFile> files, List<GameExternalId> externalIds, HashSet<int> nonBase)
        {
            var filesByRelease = files.ToLookup(f => f.PlatformReleaseId);

            var releaseResources = releases
                .Select(r => r.ToResource(_platformRegistry.Find(r.PlatformId), filesByRelease[r.Id].ToList(), nonBase))
                .OrderBy(r => r.ReleaseDate ?? System.DateTime.MaxValue)
                .ThenBy(r => r.PlatformName)
                .ToList();

            var resource = game.ToResource(releaseResources, externalIds);
            _coverMapper.ConvertToLocalUrls(game.Id, resource.Images);

            return resource;
        }
    }
}
