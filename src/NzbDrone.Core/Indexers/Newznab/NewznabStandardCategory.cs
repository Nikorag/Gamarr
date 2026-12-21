namespace NzbDrone.Core.Indexers.Newznab
{
    // Standard Newznab categories used by Gamarr. Platform-specific console subcategories (1010 for Nintendo DS
    // and so on) live in the platform registry.
    public static class NewznabStandardCategory
    {
        public const int Console = 1000;
        public const int PcGames = 4050;
    }
}
