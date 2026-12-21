namespace NzbDrone.Core.Games.Import
{
    // Where a root folder keeps each platform's games (ADR 0007).
    public enum LibraryLayout
    {
        // <root>/<EmuDeck folder>/ : the root folder is EmuDeck's Emulation/roms.
        EmuDeck = 0,

        // <root>/roms/<RomM slug>/ : the root folder is RomM's library (Structure A).
        RomM = 1,

        // <root>/roms/<EmuDeck folder>/ : the root folder is EmuDeck's Emulation folder, also mounted as RomM's library.
        Combined = 2,

        // <root>/<template>/ with platform tokens.
        Custom = 3
    }
}
