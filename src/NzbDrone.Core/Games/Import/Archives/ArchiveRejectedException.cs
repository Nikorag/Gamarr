using System;
using NzbDrone.Common.Exceptions;

namespace NzbDrone.Core.Games.Import.Archives
{
    public class ArchiveRejectedException : NzbDroneException
    {
        public ArchiveRejectedException(string message)
            : base(message)
        {
        }

        public ArchiveRejectedException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
