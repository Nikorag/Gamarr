using System;
using Equ;
using NzbDrone.Core.ThingiProvider;

namespace NzbDrone.Core.GameMetadata
{
    public class GameMetadataSourceDefinition : ProviderDefinition, IEquatable<GameMetadataSourceDefinition>
    {
        private static readonly MemberwiseEqualityComparer<GameMetadataSourceDefinition> Comparer = MemberwiseEqualityComparer<GameMetadataSourceDefinition>.ByProperties;

        public GameMetadataSourceDefinition()
        {
            Priority = 25;
        }

        public bool EnableSearch { get; set; }
        public bool EnableRefresh { get; set; }

        // Lower runs first, as for indexers.
        public int Priority { get; set; }

        [MemberwiseEqualityIgnore]
        public bool SupportsSearch { get; set; }

        [MemberwiseEqualityIgnore]
        public override bool Enable => EnableSearch || EnableRefresh;

        [MemberwiseEqualityIgnore]
        public GameMetadataSourceStatus Status { get; set; }

        public bool Equals(GameMetadataSourceDefinition other)
        {
            return Comparer.Equals(this, other);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as GameMetadataSourceDefinition);
        }

        public override int GetHashCode()
        {
            return Comparer.GetHashCode(this);
        }
    }
}
