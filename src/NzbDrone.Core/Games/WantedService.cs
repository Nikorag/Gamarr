using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.DecisionEngine.Specifications;
using NzbDrone.Core.Games.Components;

namespace NzbDrone.Core.Games
{
    // Monitored platform releases that still want a download: no copy yet (missing), or a copy below the
    // quality profile's cutoff (cutoff unmet).
    public interface IWantedService
    {
        List<PlatformRelease> Missing();
        List<PlatformRelease> CutoffUnmet();
    }

    public class WantedService : IWantedService
    {
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly IGameService _gameService;
        private readonly IGameFileRepository _gameFileRepository;
        private readonly IGameComponentService _componentService;
        private readonly IUpgradableSpecification _upgradableSpecification;
        private readonly ICustomFormatCalculationService _formatCalculator;

        public WantedService(IPlatformReleaseService platformReleaseService,
                             IGameService gameService,
                             IGameFileRepository gameFileRepository,
                             IGameComponentService componentService,
                             IUpgradableSpecification upgradableSpecification,
                             ICustomFormatCalculationService formatCalculator)
        {
            _platformReleaseService = platformReleaseService;
            _gameService = gameService;
            _gameFileRepository = gameFileRepository;
            _componentService = componentService;
            _upgradableSpecification = upgradableSpecification;
            _formatCalculator = formatCalculator;
        }

        public List<PlatformRelease> Missing()
        {
            var files = FilesByRelease();

            return Monitored().Where(r => !files.Contains(r.Id)).ToList();
        }

        public List<PlatformRelease> CutoffUnmet()
        {
            var files = FilesByRelease();

            return Monitored().Where(r => files.Contains(r.Id) && files[r.Id].All(f => CutoffNotMet(r, f))).ToList();
        }

        private bool CutoffNotMet(PlatformRelease release, GameFile file)
        {
            var profile = release.QualityProfile?.Value;

            if (profile == null || file.Quality == null)
            {
                return false;
            }

            return _upgradableSpecification.CutoffNotMet(profile, file.Quality, _formatCalculator.ParseCustomFormat(file));
        }

        private ILookup<int, GameFile> FilesByRelease()
        {
            // The base game's copies: a release with only an update or DLC is still missing.
            return _componentService.BaseFiles(_gameFileRepository.All()).ToLookup(f => f.PlatformReleaseId);
        }

        private IEnumerable<PlatformRelease> Monitored()
        {
            var monitoredGames = _gameService.GetAllGames().Where(g => g.Monitored).Select(g => g.Id).ToHashSet();

            return _platformReleaseService.GetAll().Where(r => r.Monitored && monitoredGames.Contains(r.GameId));
        }
    }
}
