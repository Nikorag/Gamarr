using NzbDrone.Common.Exceptions;

namespace NzbDrone.Core.Games.Components
{
    // A set can't be imported because it isn't clear which component (base game, update or DLC) it is.
    public class ImportComponentException : NzbDroneException
    {
        public ImportComponentException(string message)
            : base(message)
        {
        }
    }
}
