import ModelBase from 'App/ModelBase';

export interface UnmappedFolder {
  name: string;
  path: string;
  relativePath: string;
}

export type LibraryLayout = 'emuDeck' | 'romM' | 'combined' | 'custom';

interface RootFolder extends ModelBase {
  id: number;
  path: string;
  layout: LibraryLayout;
  customPlatformFolder?: string;
  accessible: boolean;
  freeSpace?: number;
  unmappedFolders: UnmappedFolder[];
}

export default RootFolder;
