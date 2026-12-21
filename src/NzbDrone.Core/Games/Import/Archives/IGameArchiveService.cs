using System.Collections.Generic;

namespace NzbDrone.Core.Games.Import.Archives
{
    public interface IGameArchiveService
    {
        // True for .zip, .7z, .rar and the first volume of a multi-volume rar (x.part1.rar / x.part01.rar, or x.rar).
        // False for later volumes (x.part2.rar, x.r00 ...) and anything else. Decided by name only.
        bool IsArchive(string path);

        // All volume paths that belong to this archive (just [path] for a single-volume archive).
        List<string> GetVolumes(string path);

        // Reads the archive's directory only; writes nothing and never throws.
        ArchiveInspection Inspect(string path, ArchiveLimits limits);

        // Extracts into destinationFolder (created if missing; must be empty or not exist). Every rule is checked again while
        // streaming. On failure whatever was written is deleted and ArchiveRejectedException is thrown.
        List<string> Extract(string path, string destinationFolder, ArchiveLimits limits);
    }
}
