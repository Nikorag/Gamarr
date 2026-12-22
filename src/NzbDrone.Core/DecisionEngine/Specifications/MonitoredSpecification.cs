using NLog;
using NzbDrone.Core.Games.Components;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.DecisionEngine.Specifications
{
    // RSS and automatic searches only grab for monitored platform releases; a user's own search grabs regardless.
    public class MonitoredSpecification : IDownloadDecisionEngineSpecification
    {
        private readonly Logger _logger;

        public MonitoredSpecification(Logger logger)
        {
            _logger = logger;
        }

        public SpecificationPriority Priority => SpecificationPriority.Database;
        public RejectionType Type => RejectionType.Permanent;

        public DownloadSpecDecision IsSatisfiedBy(RemoteGame subject, ReleaseDecisionInformation information)
        {
            var searchCriteria = information.SearchCriteria;

            if (searchCriteria != null && !searchCriteria.MonitoredOnly)
            {
                _logger.Debug("Skipping monitored check during search");
                return DownloadSpecDecision.Accept();
            }

            if (!subject.Game.Monitored)
            {
                _logger.Debug("{0} is present in the library but not monitored, skipping.", subject.Game);
                return DownloadSpecDecision.Reject(DownloadRejectionReason.PlatformReleaseNotMonitored, "Game is not monitored");
            }

            if (!subject.PlatformRelease.Monitored)
            {
                _logger.Debug("{0} on {1} is not monitored, skipping.", subject.Game, subject.PlatformRelease.PlatformId);
                return DownloadSpecDecision.Reject(DownloadRejectionReason.PlatformReleaseNotMonitored, "Platform release is not monitored");
            }

            var component = subject.Component;

            if (component?.Type == GameComponentType.Dlc && !component.Monitored)
            {
                _logger.Debug("{0} DLC {1} is not monitored, skipping.", subject.Game, component.Title);
                return DownloadSpecDecision.Reject(DownloadRejectionReason.ComponentNotMonitored, "DLC is not monitored");
            }

            if (component?.Type == GameComponentType.Update && !subject.PlatformRelease.MonitorUpdates && !component.Monitored)
            {
                _logger.Debug("Updates of {0} on {1} are not monitored, skipping.", subject.Game, subject.PlatformRelease.PlatformId);
                return DownloadSpecDecision.Reject(DownloadRejectionReason.ComponentNotMonitored, "Updates are not monitored");
            }

            return DownloadSpecDecision.Accept();
        }
    }
}
