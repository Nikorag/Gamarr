import { Region } from './Game';

export type LibraryScanCandidateStatus =
  | 'matched'
  | 'ambiguous'
  | 'unmatched'
  | 'alreadyInLibrary'
  | 'lookupFailed'
  | 'imported'
  | 'importFailed';

export interface LibraryScanMatch {
  source: string;
  sourceId: string;
  title: string;
  year: number;
}

export interface LibraryScanFilePart {
  relativePath: string;
  size: number;
  role: string;
  discNumber: number;
}

export interface LibraryScanFileSet {
  name: string;
  relativePath: string;
  regions: Region[];
  revision?: string;
  flags: string;
  parts: LibraryScanFilePart[];
}

export interface LibraryScanCandidate {
  id: string;
  platformId: string;
  title: string;
  path: string;
  isGameFolder: boolean;
  status: LibraryScanCandidateStatus;
  message?: string;
  gameId?: number;
  match?: LibraryScanMatch;
  suggestions: LibraryScanMatch[];
  fileSets: LibraryScanFileSet[];
  size: number;
}

export interface LibraryScanReport {
  rootFolderPath: string;
  scanned: string;
  candidates: LibraryScanCandidate[];
  unrecognisedFolders: string[];
}

export interface LibraryImportItem {
  candidateId: string;
  source?: string;
  sourceId?: string;
}

export function matchKey(match: LibraryScanMatch) {
  return `${match.source}:${match.sourceId}`;
}

// Candidates that can be imported once a match is known.
export function isImportable(candidate: LibraryScanCandidate) {
  return (
    candidate.status === 'matched' ||
    candidate.status === 'ambiguous' ||
    candidate.status === 'unmatched' ||
    candidate.status === 'importFailed'
  );
}
