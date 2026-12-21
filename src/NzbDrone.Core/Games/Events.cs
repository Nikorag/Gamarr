using NzbDrone.Common.Messaging;

namespace NzbDrone.Core.Games
{
    public class GameAddedEvent : IEvent
    {
        public Game Game { get; }

        public GameAddedEvent(Game game)
        {
            Game = game;
        }
    }

    public class GameDeletedEvent : IEvent
    {
        public Game Game { get; }
        public bool DeleteFiles { get; }

        public GameDeletedEvent(Game game, bool deleteFiles)
        {
            Game = game;
            DeleteFiles = deleteFiles;
        }
    }

    public class PlatformReleaseAddedEvent : IEvent
    {
        public PlatformRelease PlatformRelease { get; }
        public bool SearchForRelease { get; }

        public PlatformReleaseAddedEvent(PlatformRelease platformRelease, bool searchForRelease)
        {
            PlatformRelease = platformRelease;
            SearchForRelease = searchForRelease;
        }
    }
}
