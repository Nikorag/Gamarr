using NLog;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.DecisionEngine.Specifications
{
    // With preferred-region monitoring, a release from another region is only wanted while there is no copy at all.
    public class UnwantedRegionSpecification : IDownloadDecisionEngineSpecification
    {
        private readonly IGameFileService _gameFileService;
        private readonly Logger _logger;

        public UnwantedRegionSpecification(IGameFileService gameFileService, Logger logger)
        {
            _gameFileService = gameFileService;
            _logger = logger;
        }

        public SpecificationPriority Priority => SpecificationPriority.Database;
        public RejectionType Type => RejectionType.Permanent;

        public DownloadSpecDecision IsSatisfiedBy(RemoteGame subject, ReleaseDecisionInformation information)
        {
            var files = _gameFileService.GetByPlatformReleaseId(subject.PlatformRelease.Id);

            if (!GameVariants.IsUnwantedRegion(subject.PlatformRelease, subject.ParsedRelease, files))
            {
                return DownloadSpecDecision.Accept();
            }

            _logger.Debug("Release regions [{0}] are not preferred and a copy is already held", string.Join(", ", subject.ParsedRelease.Regions));

            return DownloadSpecDecision.Reject(DownloadRejectionReason.UnwantedRegion, "Not a preferred region, and a copy is already in the library");
        }
    }
}
