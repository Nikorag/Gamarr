using System.Collections.Generic;
using NzbDrone.Core.ThingiProvider;

namespace NzbDrone.Core.GameMetadata
{
    public interface IGameMetadataSource : IProvider
    {
        // Stable key used for ExternalIds and the platform registry's providerIds ("igdb").
        string SourceKey { get; }
        bool SupportsSearch { get; }

        List<GameMetadataResult> Search(GameSearchRequest request);

        // Returns null when the source has no game with this id.
        GameMetadataResult GetGame(string sourceId);
    }
}
