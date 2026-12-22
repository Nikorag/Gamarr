import { Region } from 'Game/Game';

export type ImportTransfer = 'auto' | 'move' | 'copy';

export interface ManualImportSet {
  name: string;
  title: string;
  relativePath: string;
  fromArchive?: string;
  size: number;
  fileCount: number;
  discs: number;
  regions: Region[];
  matchesGame: boolean;
  problems: string[];
  replaces: string[];
  // What the set imports as when no component is chosen: the game, an update or a DLC.
  importsAs?: string;
}

export interface ManualImportSource {
  sourcePath: string;
  downloadId?: string;
  title: string;
  platformReleaseId?: number;
  gameId?: number;
  platformId?: string;
  sets: ManualImportSet[];
  problems: string[];
  ignoredFiles: string[];
}

export interface ManualImportPayload {
  downloadId?: string;
  sourcePath?: string;
  platformReleaseId: number;
  setNames: string[];
  componentId?: number;
  transfer: ImportTransfer;
}
