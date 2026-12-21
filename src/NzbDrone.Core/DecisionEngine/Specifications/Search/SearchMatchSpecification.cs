using NLog;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.DecisionEngine.Specifications.Search
{
    // A search for one platform release can find releases for other games in the library; those are not grabbed
    // by it (RSS sync grabs them if they are wanted).
    public class SearchMatchSpecification : IDownloadDecisionEngineSpecification
    {
        private readonly Logger _logger;

        public SearchMatchSpecification(Logger logger)
        {
            _logger = logger;
        }

        public SpecificationPriority Priority => SpecificationPriority.Default;
        public RejectionType Type => RejectionType.Permanent;

        public DownloadSpecDecision IsSatisfiedBy(RemoteGame subject, ReleaseDecisionInformation information)
        {
            var searched = information.SearchCriteria?.PlatformRelease;

            if (searched == null || subject.PlatformRelease.Id == searched.Id)
            {
                return DownloadSpecDecision.Accept();
            }

            _logger.Debug("Release is for {0} ({1}), not the searched platform release", subject.Game, subject.PlatformRelease.PlatformId);

            return DownloadSpecDecision.Reject(DownloadRejectionReason.WrongGame,
                "Release is for {0} on {1}, not the game searched for",
                subject.Game.Title,
                subject.PlatformRelease.PlatformId);
        }
    }
}
