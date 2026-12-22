using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Components;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.DecisionEngine.Specifications
{
    // A DLC release must be a DLC the game is known to have, and an update must be newer than the newest update
    // already in the library.
    public class GameComponentSpecification : IDownloadDecisionEngineSpecification
    {
        private readonly IGameFileService _gameFileService;
        private readonly IGameComponentService _componentService;
        private readonly Logger _logger;

        public GameComponentSpecification(IGameFileService gameFileService, IGameComponentService componentService, Logger logger)
        {
            _gameFileService = gameFileService;
            _componentService = componentService;
            _logger = logger;
        }

        public SpecificationPriority Priority => SpecificationPriority.Database;
        public RejectionType Type => RejectionType.Permanent;

        public DownloadSpecDecision IsSatisfiedBy(RemoteGame subject, ReleaseDecisionInformation information)
        {
            if (subject.ComponentProblem != null)
            {
                _logger.Debug(subject.ComponentProblem);
                return DownloadSpecDecision.Reject(DownloadRejectionReason.UnknownComponent, subject.ComponentProblem);
            }

            var component = subject.Component;
            var criteria = information.SearchCriteria;

            // A search takes only what it searched for: the base game, that DLC, or an update.
            if (criteria != null)
            {
                var wanted = criteria.ComponentType ?? GameComponentType.Base;
                var type = component?.Type ?? GameComponentType.Base;

                if (type != wanted)
                {
                    return DownloadSpecDecision.Reject(DownloadRejectionReason.UnknownComponent, "Not the {0} searched for", Describe(wanted));
                }

                if (criteria.Component != null && component?.Key != criteria.Component.Key)
                {
                    return DownloadSpecDecision.Reject(DownloadRejectionReason.UnknownComponent, "Not the DLC searched for ({0})", criteria.Component.Title);
                }
            }

            if (component?.Type != GameComponentType.Update)
            {
                return DownloadSpecDecision.Accept();
            }

            var held = _gameFileService.GetByPlatformReleaseId(subject.PlatformRelease.Id).Select(f => f.ComponentId).ToHashSet();
            var newest = _componentService.GetByPlatformReleaseId(subject.PlatformRelease.Id)
                .Where(c => c.Type == GameComponentType.Update && held.Contains(c.Id))
                .OrderByDescending(c => c.Key, Comparer<string>.Create(UpdateVersion.Compare))
                .FirstOrDefault();

            // The same version can still be upgraded to a better copy; an older one is never wanted.
            if (newest != null && UpdateVersion.Compare(component.Key, newest.Key) < 0)
            {
                _logger.Debug("Update {0} is older than {1}, already in the library", component.Key, newest.Key);
                return DownloadSpecDecision.Reject(DownloadRejectionReason.UpdateNotNewer, "Update {0} is older than {1}, already in the library", component.Key, newest.Key);
            }

            return DownloadSpecDecision.Accept();
        }

        private static string Describe(GameComponentType type)
        {
            return type switch
            {
                GameComponentType.Update => "update",
                GameComponentType.Dlc => "DLC",
                _ => "game"
            };
        }
    }
}
