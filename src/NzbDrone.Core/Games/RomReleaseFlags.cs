using System;

namespace NzbDrone.Core.Games
{
    // Characteristics of a dump or release, as expressed by No-Intro, Redump, TOSEC and GoodTools tags.
    [Flags]
    public enum RomReleaseFlags
    {
        None = 0,
        Verified = 1 << 0,
        BadDump = 1 << 1,
        Overdump = 1 << 2,
        Alternate = 1 << 3,
        Hack = 1 << 4,
        Translation = 1 << 5,
        Prototype = 1 << 6,
        Beta = 1 << 7,
        Demo = 1 << 8,
        Sample = 1 << 9,
        Homebrew = 1 << 10,
        Unlicensed = 1 << 11,
        Pirate = 1 << 12,
        Trained = 1 << 13,
        Fixed = 1 << 14,
        Kiosk = 1 << 15,
        Aftermarket = 1 << 16,
        VirtualConsole = 1 << 17,
        Incomplete = 1 << 18
    }
}
