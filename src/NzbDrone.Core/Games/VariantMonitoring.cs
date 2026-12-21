namespace NzbDrone.Core.Games
{
    // How many copies of a platform release Gamarr should try to hold.
    public enum VariantMonitoring
    {
        // Keep the single best copy according to the quality profile (upgrades replace it).
        BestOnly = 0,

        // Keep one copy per preferred region (e.g. USA and Europe).
        PreferredRegions = 1,

        // Keep every regional release, revision and edition that the profile allows.
        AllVariants = 2
    }
}
