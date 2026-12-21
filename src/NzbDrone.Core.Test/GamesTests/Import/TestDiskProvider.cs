using System.Collections.Generic;
using System.IO;
using NzbDrone.Common.Disk;

namespace NzbDrone.Core.Test.GamesTests.Import
{
    // The real disk provider without the platform specific parts, recording what the import asks of them.
    public class TestDiskProvider : DiskProviderBase
    {
        public TestDiskProvider()
        {
            HardLinkAttempts = new List<string>();
            PermissionsSet = new List<string>();
        }

        // Null reads the free space of the real drive.
        public long? AvailableSpace { get; set; }
        public bool FreeSpaceUnknown { get; set; }
        public List<string> HardLinkAttempts { get; }
        public List<string> PermissionsSet { get; }

        public override long? GetAvailableSpace(string path)
        {
            if (FreeSpaceUnknown)
            {
                return null;
            }

            return AvailableSpace ?? new DriveInfo(Path.GetPathRoot(Path.GetFullPath(path))).AvailableFreeSpace;
        }

        public override void InheritFolderPermissions(string filename)
        {
        }

        public override void SetEveryonePermissions(string filename)
        {
        }

        public override void SetFilePermissions(string path, string mask, string group)
        {
        }

        public override void SetPermissions(string path, string mask, string group)
        {
            PermissionsSet.Add(path);
        }

        public override void CopyPermissions(string sourcePath, string targetPath)
        {
        }

        public override long? GetTotalSize(string path)
        {
            return null;
        }

        // Hardlinks are not available in .NET without native calls: record the attempt, and fall back to a copy.
        public override bool TryCreateHardLink(string source, string destination)
        {
            HardLinkAttempts.Add(destination);
            return false;
        }
    }
}
