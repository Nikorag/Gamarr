import React, { useCallback, useMemo } from 'react';
import CheckInput from 'Components/Form/CheckInput';
import SelectInput from 'Components/Form/SelectInput';
import Label from 'Components/Label';
import Link from 'Components/Link/Link';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import TableRow from 'Components/Table/TableRow';
import {
  isImportable,
  LibraryScanCandidate,
  LibraryScanCandidateStatus,
  LibraryScanMatch,
  matchKey,
} from 'Game/LibraryScan';
import { getRegionName } from 'Game/regions';
import { CheckInputChanged, InputChanged } from 'typings/inputs';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import styles from './LibraryScan.css';

type StatusKind = 'default' | 'success' | 'warning' | 'danger' | 'info';

const statusKinds: Record<LibraryScanCandidateStatus, StatusKind> = {
  matched: 'success',
  ambiguous: 'warning',
  unmatched: 'warning',
  alreadyInLibrary: 'default',
  lookupFailed: 'danger',
  imported: 'info',
  importFailed: 'danger',
};

const statusKeys: Record<LibraryScanCandidateStatus, string> = {
  matched: 'LibraryScanStatusMatched',
  ambiguous: 'LibraryScanStatusAmbiguous',
  unmatched: 'LibraryScanStatusUnmatched',
  alreadyInLibrary: 'LibraryScanStatusAlreadyInLibrary',
  lookupFailed: 'LibraryScanStatusLookupFailed',
  imported: 'LibraryScanStatusImported',
  importFailed: 'LibraryScanStatusImportFailed',
};

function formatMatch(match: LibraryScanMatch) {
  return match.year ? `${match.title} (${match.year})` : match.title;
}

interface LibraryScanRowProps {
  candidate: LibraryScanCandidate;
  platformName: string;
  rootFolderPath: string;
  gameTitleSlug?: string;
  isSelected: boolean;
  chosenMatch?: string;
  onSelectedChange: (candidateId: string, isSelected: boolean) => void;
  onMatchChange: (candidateId: string, match: string) => void;
}

function LibraryScanRow({
  candidate,
  platformName,
  rootFolderPath,
  gameTitleSlug,
  isSelected,
  chosenMatch,
  onSelectedChange,
  onMatchChange,
}: LibraryScanRowProps) {
  const canImport = isImportable(candidate);
  const needsChoice = canImport && !candidate.match;

  const handleSelectedChange = useCallback(
    ({ value }: CheckInputChanged) => onSelectedChange(candidate.id, value),
    [candidate.id, onSelectedChange]
  );

  const handleMatchChange = useCallback(
    ({ value }: InputChanged<string>) => onMatchChange(candidate.id, value),
    [candidate.id, onMatchChange]
  );

  const matchOptions = useMemo(
    () => [
      { key: '', value: translate('LibraryScanChooseMatch') },
      ...candidate.suggestions.map((s) => ({
        key: matchKey(s),
        value: formatMatch(s),
      })),
    ],
    [candidate.suggestions]
  );

  const location = candidate.isGameFolder
    ? candidate.path
    : `${candidate.path} · ${candidate.fileSets
        .map((f) => f.relativePath)
        .join(', ')}`;

  const regions = [
    ...new Set(candidate.fileSets.flatMap((f) => f.regions)),
  ].map(getRegionName);

  return (
    <TableRow>
      <TableRowCell className={styles.select}>
        <CheckInput
          name={`select-${candidate.id}`}
          value={isSelected}
          isDisabled={!canImport || (needsChoice && !chosenMatch)}
          onChange={handleSelectedChange}
        />
      </TableRowCell>

      <TableRowCell>{platformName}</TableRowCell>

      <TableRowCell>
        <div className={styles.title}>{candidate.title}</div>
        <div className={styles.location} title={location}>
          {location.startsWith(rootFolderPath)
            ? location.substring(rootFolderPath.length).replace(/^[\\/]/, '')
            : location}
        </div>
      </TableRowCell>

      <TableRowCell>
        {translate('LibraryScanFileSets', {
          count: candidate.fileSets.length,
        })}
        {regions.length ? (
          <div className={styles.location}>{regions.join(', ')}</div>
        ) : null}
      </TableRowCell>

      <TableRowCell>{formatBytes(candidate.size)}</TableRowCell>

      <TableRowCell>
        <Label kind={statusKinds[candidate.status]}>
          {translate(statusKeys[candidate.status])}
        </Label>
      </TableRowCell>

      <TableRowCell>
        {candidate.match ? formatMatch(candidate.match) : null}

        {needsChoice && candidate.suggestions.length ? (
          <SelectInput
            name={`match-${candidate.id}`}
            value={chosenMatch ?? ''}
            values={matchOptions}
            onChange={handleMatchChange}
          />
        ) : null}

        {needsChoice && !candidate.suggestions.length ? (
          <span className={styles.location}>
            {translate('LibraryScanNoSuggestions')}
          </span>
        ) : null}

        {gameTitleSlug &&
        (candidate.status === 'alreadyInLibrary' ||
          candidate.status === 'imported') ? (
          <Link to={`/game/${gameTitleSlug}`}>
            {translate('LibraryScanViewGame')}
          </Link>
        ) : null}

        {candidate.message ? (
          <div className={styles.message}>{candidate.message}</div>
        ) : null}
      </TableRowCell>
    </TableRow>
  );
}

export default LibraryScanRow;
