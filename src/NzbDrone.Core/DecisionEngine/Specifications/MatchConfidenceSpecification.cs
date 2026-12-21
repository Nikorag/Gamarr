using NLog;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.DecisionEngine.Specifications
{
    // A match the engine isn't sure of is shown in interactive search but never grabbed automatically.
    public class MatchConfidenceSpecification : IDownloadDecisionEngineSpecification
    {
        private readonly IConfigService _configService;
        private readonly Logger _logger;

        public MatchConfidenceSpecification(IConfigService configService, Logger logger)
        {
            _configService = configService;
            _logger = logger;
        }

        public SpecificationPriority Priority => SpecificationPriority.Parsing;
        public RejectionType Type => RejectionType.Permanent;

        public DownloadSpecDecision IsSatisfiedBy(RemoteGame subject, ReleaseDecisionInformation information)
        {
            var threshold = _configService.MatchConfidenceThreshold;

            if (subject.MatchConfidence >= threshold)
            {
                return DownloadSpecDecision.Accept();
            }

            _logger.Debug("Match confidence {0} for '{1}' is below the threshold of {2}", subject.MatchConfidence, subject.Release.Title, threshold);

            return DownloadSpecDecision.Reject(DownloadRejectionReason.LowMatchConfidence,
                "Match confidence {0}% is below the {1}% needed to grab automatically",
                subject.MatchConfidence,
                threshold);
        }
    }
}
