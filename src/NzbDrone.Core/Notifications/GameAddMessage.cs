using NzbDrone.Core.Games;

namespace NzbDrone.Core.Notifications
{
    public class GameAddMessage
    {
        public string Message { get; set; }
        public Game Game { get; set; }

        public override string ToString()
        {
            return Message;
        }
    }
}
