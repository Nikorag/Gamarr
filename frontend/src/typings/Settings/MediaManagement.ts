export type ArchiveHandling = 'auto' | 'alwaysExtract' | 'neverExtract';

export default interface MediaManagement {
  archiveHandling: ArchiveHandling;
  recycleBin: string;
  recycleBinCleanupDays: number;
  updatesToKeep: number;
  downloadPropersAndRepacks: string;
  setPermissionsLinux: boolean;
  chmodFolder: string;
  chownGroup: string;
  skipFreeSpaceCheckWhenImporting: boolean;
  minimumFreeSpaceWhenImporting: number;
  copyUsingHardlinks: boolean;
}
