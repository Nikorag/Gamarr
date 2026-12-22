using System;
using System.Collections.Generic;
using NzbDrone.Core.Datastore;

namespace NzbDrone.Core.Games.Components
{
    // A part of a platform release that is monitored, searched for and held on its own: the base game, an
    // update or a DLC. Every platform release has a base component; its files are the game itself.
    public class GameComponent : ModelBase
    {
        public const string BaseKey = "base";

        public GameComponent()
        {
            ExternalIds = new Dictionary<string, string>();
        }

        public int GameId { get; set; }
        public int PlatformReleaseId { get; set; }
        public GameComponentType Type { get; set; }

        // Unique within the platform release: "base", an update's version ("1.2.3"), or "igdb:<id>" for a DLC.
        public string Key { get; set; }
        public string Title { get; set; }
        public bool Monitored { get; set; }

        // Ids of the DLC at metadata providers, by source ("igdb").
        public Dictionary<string, string> ExternalIds { get; set; }

        // Null: the platform release's quality profile applies.
        public int? QualityProfileId { get; set; }
        public DateTime Added { get; set; }

        public bool IsBase => Type == GameComponentType.Base;

        // Files from before components existed have none, and are the base game.
        public bool Holds(GameFile file)
        {
            return file.ComponentId == Id || (IsBase && file.ComponentId == null);
        }

        public override string ToString()
        {
            return $"[{Id}][{PlatformReleaseId}][{Type} {Key}]";
        }
    }

    public enum GameComponentType
    {
        Base = 1,
        Update = 2,
        Dlc = 3
    }
}
