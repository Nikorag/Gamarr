export type ArchiveHandling = 'auto' | 'alwaysExtract' | 'neverExtract';

export type VirusScanMethod = 'stream' | 'path';
export type VirusScanFailureAction = 'hold' | 'importAnyway';

export default interface MediaManagement {
  archiveHandling: ArchiveHandling;
  recycleBin: string;
  recycleBinCleanupDays: number;
  updatesToKeep: number;
  virusScanEnabled: boolean;
  virusScanHost: string;
  virusScanPort: number;
  virusScanMethod: VirusScanMethod;
  virusScanFailureAction: VirusScanFailureAction;
  downloadPropersAndRepacks: string;
  setPermissionsLinux: boolean;
  chmodFolder: string;
  chownGroup: string;
  skipFreeSpaceCheckWhenImporting: boolean;
  minimumFreeSpaceWhenImporting: number;
  copyUsingHardlinks: boolean;
}
