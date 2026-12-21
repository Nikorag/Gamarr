namespace NzbDrone.Core.Games.Import.Archives
{
    public class ArchiveEntryInfo
    {
        public string Path { get; set; }
        public long Size { get; set; }
        public long? Crc32 { get; set; }

        public override string ToString()
        {
            return Path;
        }
    }
}
