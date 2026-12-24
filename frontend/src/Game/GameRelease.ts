import DownloadProtocol from 'DownloadClient/DownloadProtocol';
import Language from 'Language/Language';
import { QualityModel } from 'Quality/Quality';
import CustomFormat from 'typings/CustomFormat';
import { Region } from './Game';

export type GameReleaseContentType =
  | 'game'
  | 'pack'
  | 'soundtrack'
  | 'manual'
  | 'artwork'
  | 'guide'
  | 'video'
  | 'bios'
  | 'emulator'
  | 'cheats'
  | 'save'
  | 'update'
  | 'dlc'
  | 'patch';

export interface ReleaseMatchCandidate {
  platformReleaseId: number;
  gameId: number;
  platformId: string;
  edition?: string;
}

// A release from an indexer, as parsed and matched by /api/v1/release.
export default interface GameRelease {
  guid: string;
  title: string;
  size: number;
  age: number;
  ageHours: number;
  ageMinutes: number;
  publishDate: string;
  indexerId: number;
  indexer: string;
  // The site a Direct release comes from, such as RomsGames or RomsFun.
  origin?: string;
  indexerFlags: number;
  categories: number[];
  protocol: DownloadProtocol;
  infoUrl?: string;
  seeders?: number;
  leechers?: number;

  parsedTitle?: string;
  parsedPlatformId?: string;
  regions: Region[];
  languages: Language[];
  revision?: string;
  version?: string;
  discNumber: number;
  edition?: string;
  flags: string;
  contentType: GameReleaseContentType;
  format: string;
  convention: string;
  releaseGroup?: string;
  quality: QualityModel;
  qualityWeight: number;

  gameId?: number;
  gameTitle?: string;
  platformReleaseId?: number;
  platformId?: string;
  matchConfidence: number;
  matchAmbiguous: boolean;
  matchOverridden: boolean;
  automaticMatch: boolean;
  matchRejections: string[];
  matchCandidates: ReleaseMatchCandidate[];

  customFormats: CustomFormat[];
  customFormatScore: number;

  approved: boolean;
  temporarilyRejected: boolean;
  rejected: boolean;
  rejections: string[];
  downloadAllowed: boolean;
  releaseWeight: number;
}

export interface GrabReleasePayload {
  guid: string;
  indexerId: number;
  shouldOverride?: boolean;
  overridePlatformReleaseId?: number;
}
