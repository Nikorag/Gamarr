using System.Collections.Generic;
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

    public class GameUpdatedEvent : IEvent
    {
        public Game Game { get; }

        public GameUpdatedEvent(Game game)
        {
            Game = game;
        }
    }

    public class GameRefreshedEvent : IEvent
    {
        public Game Game { get; }
        public List<PlatformRelease> AddedPlatformReleases { get; }

        public GameRefreshedEvent(Game game, List<PlatformRelease> addedPlatformReleases)
        {
            Game = game;
            AddedPlatformReleases = addedPlatformReleases;
        }
    }

    public class GameCoversUpdatedEvent : IEvent
    {
        public Game Game { get; }
        public bool Updated { get; }

        public GameCoversUpdatedEvent(Game game, bool updated)
        {
            Game = game;
            Updated = updated;
        }
    }

    public class PlatformReleaseUpdatedEvent : IEvent
    {
        public PlatformRelease PlatformRelease { get; }

        public PlatformReleaseUpdatedEvent(PlatformRelease platformRelease)
        {
            PlatformRelease = platformRelease;
        }
    }

    public class PlatformReleaseDeletedEvent : IEvent
    {
        public PlatformRelease PlatformRelease { get; }
        public bool DeleteFiles { get; }

        public PlatformReleaseDeletedEvent(PlatformRelease platformRelease, bool deleteFiles)
        {
            PlatformRelease = platformRelease;
            DeleteFiles = deleteFiles;
        }
    }
}
