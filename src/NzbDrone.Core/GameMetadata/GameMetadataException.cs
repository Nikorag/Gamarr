using System;
using NzbDrone.Common.Exceptions;

namespace NzbDrone.Core.GameMetadata
{
    public class GameMetadataException : NzbDroneException
    {
        public GameMetadataException(string message, params object[] args)
            : base(message, args)
        {
        }

        public GameMetadataException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }

    // The source could not be reached or refused the request (network, 5xx, 429, auth); the lookup service may fail over.
    public class GameMetadataSourceUnavailableException : GameMetadataException
    {
        public GameMetadataSourceUnavailableException(string source, string reason, Exception innerException = null)
            : base($"{source} is unavailable: {reason}", innerException)
        {
            SourceName = source;
        }

        public string SourceName { get; }
    }

    // The source rejected the configured credentials. Not retried.
    public class GameMetadataAuthenticationException : GameMetadataSourceUnavailableException
    {
        public GameMetadataAuthenticationException(string source, string reason, Exception innerException = null)
            : base(source, reason, innerException)
        {
        }
    }
}
