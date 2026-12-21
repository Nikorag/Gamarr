using NzbDrone.Core.IndexerSearch.Definitions;

namespace NzbDrone.Core.DecisionEngine;

public class ReleaseDecisionInformation
{
    public ReleaseDecisionInformation()
    {
    }

    public ReleaseDecisionInformation(bool pushedRelease, GameSearchCriteria searchCriteria)
    {
        PushedRelease = pushedRelease;
        SearchCriteria = searchCriteria;
    }

    public bool PushedRelease { get; set; }
    public GameSearchCriteria SearchCriteria { get; set; }
}
