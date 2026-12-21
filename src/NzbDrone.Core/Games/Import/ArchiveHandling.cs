namespace NzbDrone.Core.Games.Import
{
    public enum ArchiveHandling
    {
        // Keep an archive when the platform's emulators load it and it holds one ROM; extract anything else.
        Auto = 0,
        AlwaysExtract = 1,

        // Archives the platform cannot load are left for manual handling.
        NeverExtract = 2
    }
}
