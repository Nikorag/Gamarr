namespace NzbDrone.Core.Games.Import.Archives
{
    public class ArchiveLimits
    {
        public const long GiB = 1024L * 1024 * 1024;

        public ArchiveLimits()
        {
            MaxUncompressedBytes = 64 * GiB;
            MaxEntries = 10000;
            MaxCompressionRatio = 200;
            RatioCheckMinBytes = 1 * GiB;
        }

        public static ArchiveLimits Default => new ArchiveLimits();

        public long MaxUncompressedBytes { get; set; }
        public int MaxEntries { get; set; }
        public double MaxCompressionRatio { get; set; }
        public long RatioCheckMinBytes { get; set; }
    }
}
