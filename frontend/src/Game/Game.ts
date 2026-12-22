import ModelBase from 'App/ModelBase';
import Language from 'Language/Language';
import { QualityModel } from 'Quality/Quality';
import { Image } from 'Series/Series';

export type GameType =
  | 'unknown'
  | 'mainGame'
  | 'remake'
  | 'remaster'
  | 'port'
  | 'expansion'
  | 'standaloneExpansion'
  | 'dlc'
  | 'bundle'
  | 'mod'
  | 'episode'
  | 'season'
  | 'expanded'
  | 'homebrew';

export type GameStatus =
  | 'missing'
  | 'searching'
  | 'downloading'
  | 'importing'
  | 'available'
  | 'upgradeAvailable'
  | 'unmonitored'
  | 'importFailed'
  | 'downloadFailed'
  | 'needsReview';

export type VariantMonitoring = 'bestOnly' | 'preferredRegions' | 'allVariants';

export type Region = string;

export interface AlternativeTitle {
  title: string;
  region: Region;
}

export interface ExternalId {
  source: string;
  externalId: string;
  url?: string;
}

export interface RegionalRelease {
  region: Region;
  releaseDate?: string;
  title?: string;
}

export type VerificationStatus =
  | 'notChecked'
  | 'matched'
  | 'mismatch'
  | 'noReference';

// A copy of a platform release in the library.
export interface GameFile extends ModelBase {
  relativePath: string;
  size: number;
  fileCount: number;
  discCount: number;
  quality: QualityModel;
  regions: Region[];
  revision?: string;
  releaseName?: string;
  verification: VerificationStatus;
  verifiedAgainst?: string;
  dateAdded: string;
  componentId?: number;
}

export type ComponentType = 'base' | 'update' | 'dlc';

// The base game, an update or a DLC of a platform release.
export interface GameComponent extends ModelBase {
  gameId: number;
  platformReleaseId: number;
  type: ComponentType;
  key: string;
  title?: string;
  monitored: boolean;
  added: string;
  fileCount: number;
  sizeOnDisk: number;
  files: GameFile[];
}

export interface PlatformRelease extends ModelBase {
  gameId: number;
  platformId: string;
  platformName: string;
  platformShortName: string;
  title?: string;
  edition?: string;
  releaseDate?: string;
  regionalReleases: RegionalRelease[];
  monitored: boolean;
  monitorUpdates: boolean;
  variantMonitoring: VariantMonitoring;
  preferredRegions: Region[];
  preferredLanguages: Language[];
  qualityProfileId: number;
  rootFolderPath: string;
  path?: string;
  status: GameStatus;
  tags: number[];
  added: string;
  lastSearchTime?: string;
  // Whether the game itself is held, not only its updates or DLC.
  hasGame: boolean;
  fileCount: number;
  sizeOnDisk: number;
  files: GameFile[];
}

export interface GameStatistics {
  platformCount: number;
  monitoredPlatformCount: number;
  availablePlatformCount: number;
  fileCount: number;
  sizeOnDisk: number;
}

interface Game extends ModelBase {
  title: string;
  sortTitle: string;
  titleSlug: string;
  overview?: string;
  gameType: GameType;
  year: number;
  firstReleaseDate?: string;
  alternativeTitles: AlternativeTitle[];
  developers: string[];
  publishers: string[];
  genres: string[];
  gameModes: string[];
  franchises: string[];
  images: Image[];
  metadataSource: string;
  metadataId: string;
  externalIds: ExternalId[];
  monitored: boolean;
  tags: number[];
  added: string;
  lastInfoSync?: string;
  platformReleases: PlatformRelease[];
  statistics: GameStatistics;
}

export interface GameLookupPlatform {
  platformId: string;
  platformName: string;
  sourcePlatformName?: string;
  releaseDate?: string;
  regions: Region[];
  inLibrary: boolean;
}

export interface GameLookup {
  source: string;
  sourceId: string;
  url?: string;
  title: string;
  overview?: string;
  gameType: GameType;
  year: number;
  firstReleaseDate?: string;
  developers: string[];
  publishers: string[];
  genres: string[];
  alternativeTitles: AlternativeTitle[];
  images: Image[];
  remotePoster?: string;
  platforms: GameLookupPlatform[];
  gameId?: number;
  titleSlug?: string;
}

export interface Platform {
  id: string;
  name: string;
  shortName: string;
  manufacturer: string;
  category: string;
  releaseYear?: number;
  alternativeNames: string[];
  emuDeckFolder: string;
  romMSlug: string;
  defaultEmuDeckFolder: string;
  defaultRomMSlug: string;
  fileExtensions: string[];
  multiDisc: string;
  gameCount: number;
}

export interface AddGamePlatform {
  platformId: string;
  edition?: string;
}

export interface AddGamePayload {
  source: string;
  sourceId: string;
  platforms: AddGamePlatform[];
  monitored: boolean;
  qualityProfileId: number;
  rootFolderPath: string;
  variantMonitoring: VariantMonitoring;
  preferredRegions: Region[];
  tags: number[];
  searchOnAdd: boolean;
}

export default Game;
