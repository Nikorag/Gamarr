import { useQueryClient } from '@tanstack/react-query';
import React, {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import { useDispatch, useSelector } from 'react-redux';
import AppState from 'App/State/AppState';
import * as commandNames from 'Commands/commandNames';
import Alert from 'Components/Alert';
import Form from 'Components/Form/Form';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import SpinnerButton from 'Components/Link/SpinnerButton';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import {
  isImportable,
  LibraryImportItem,
  LibraryScanCandidate,
} from 'Game/LibraryScan';
import {
  GAMES_KEY,
  LIBRARY_SCAN_KEY,
  useGames,
  useLibraryScanReport,
  usePlatforms,
} from 'Game/useGames';
import { inputTypes, kinds } from 'Helpers/Props';
import { executeCommand } from 'Store/Actions/commandActions';
import createCommandExecutingSelector from 'Store/Selectors/createCommandExecutingSelector';
import createCommandSelector from 'Store/Selectors/createCommandSelector';
import { InputChanged } from 'typings/inputs';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import LibraryScanRow from './LibraryScanRow';
import styles from './LibraryScan.css';

const columns: Column[] = [
  { name: 'select', label: '', isVisible: true },
  { name: 'platform', label: () => translate('Platform'), isVisible: true },
  {
    name: 'title',
    label: () => translate('LibraryScanFound'),
    isVisible: true,
  },
  { name: 'files', label: () => translate('Files'), isVisible: true },
  { name: 'size', label: () => translate('Size'), isVisible: true },
  { name: 'status', label: () => translate('Status'), isVisible: true },
  {
    name: 'match',
    label: () => translate('LibraryScanMatch'),
    isVisible: true,
  },
];

// Runs a command and calls onDone when it stops running.
function useOnCommandFinished(isExecuting: boolean, onDone: () => void) {
  const wasExecuting = useRef(isExecuting);

  useEffect(() => {
    if (wasExecuting.current && !isExecuting) {
      onDone();
    }

    wasExecuting.current = isExecuting;
  }, [isExecuting, onDone]);
}

function LibraryScan() {
  const dispatch = useDispatch();
  const queryClient = useQueryClient();

  const firstRootFolderPath = useSelector(
    (state: AppState) => state.rootFolders.items[0]?.path ?? ''
  );
  const firstQualityProfileId = useSelector(
    (state: AppState) => state.settings.qualityProfiles.items[0]?.id ?? 0
  );

  const [rootFolderPath, setRootFolderPath] = useState('');
  const [qualityProfileId, setQualityProfileId] = useState(0);
  const [monitored, setMonitored] = useState(true);
  const [selected, setSelected] = useState<Record<string, boolean>>({});
  const [chosen, setChosen] = useState<Record<string, string>>({});

  const effectiveRootFolderPath = rootFolderPath || firstRootFolderPath;
  const effectiveQualityProfileId = qualityProfileId || firstQualityProfileId;

  const {
    data: report,
    isFetching,
    error,
  } = useLibraryScanReport(effectiveRootFolderPath);
  const { data: platforms = [] } = usePlatforms();
  const { data: games = [] } = useGames();

  const isScanning = useSelector(
    createCommandExecutingSelector(commandNames.LIBRARY_SCAN)
  );
  const isImporting = useSelector(
    createCommandExecutingSelector(commandNames.LIBRARY_IMPORT)
  );
  const lastScan = useSelector(
    createCommandSelector(commandNames.LIBRARY_SCAN)
  );
  const lastImport = useSelector(
    createCommandSelector(commandNames.LIBRARY_IMPORT)
  );

  const refresh = useCallback(() => {
    queryClient.invalidateQueries({ queryKey: [LIBRARY_SCAN_KEY] });
    queryClient.invalidateQueries({ queryKey: [GAMES_KEY] });
  }, [queryClient]);

  useOnCommandFinished(isScanning, refresh);
  useOnCommandFinished(isImporting, refresh);

  // Matched candidates start selected; the rest wait for a choice.
  useEffect(() => {
    setSelected(
      Object.fromEntries(
        (report?.candidates ?? [])
          .filter((c) => c.status === 'matched')
          .map((c) => [c.id, true])
      )
    );
    setChosen({});
  }, [report]);

  const platformNames = useMemo(
    () => Object.fromEntries(platforms.map((p) => [p.id, p.name])),
    [platforms]
  );

  const gameSlugs = useMemo(
    () => Object.fromEntries(games.map((g) => [g.id, g.titleSlug])),
    [games]
  );

  const candidates = useMemo(
    () =>
      [...(report?.candidates ?? [])].sort(
        (a, b) =>
          (platformNames[a.platformId] ?? a.platformId).localeCompare(
            platformNames[b.platformId] ?? b.platformId
          ) || a.title.localeCompare(b.title)
      ),
    [report, platformNames]
  );

  const counts = useMemo(() => {
    const result: Record<string, number> = {};

    candidates.forEach((c) => {
      result[c.status] = (result[c.status] ?? 0) + 1;
    });

    return result;
  }, [candidates]);

  const importItems: LibraryImportItem[] = useMemo(
    () =>
      candidates
        .filter((c) => selected[c.id] && isImportable(c))
        .filter((c) => c.match || chosen[c.id])
        .map((c: LibraryScanCandidate) => {
          if (chosen[c.id]) {
            const [source, ...rest] = chosen[c.id].split(':');

            return { candidateId: c.id, source, sourceId: rest.join(':') };
          }

          return { candidateId: c.id };
        }),
    [candidates, selected, chosen]
  );

  const handleInputChange = useCallback(
    ({ name, value }: InputChanged<unknown>) => {
      if (name === 'rootFolderPath') {
        setRootFolderPath(value as string);
      } else if (name === 'qualityProfileId') {
        setQualityProfileId(value as number);
      } else if (name === 'monitored') {
        setMonitored(value as boolean);
      }
    },
    []
  );

  const handleSelectedChange = useCallback(
    (candidateId: string, isSelected: boolean) => {
      setSelected((current) => ({ ...current, [candidateId]: isSelected }));
    },
    []
  );

  const handleMatchChange = useCallback(
    (candidateId: string, match: string) => {
      setChosen((current) => ({ ...current, [candidateId]: match }));
      setSelected((current) => ({ ...current, [candidateId]: !!match }));
    },
    []
  );

  const handleScanPress = useCallback(() => {
    dispatch(
      executeCommand({
        name: commandNames.LIBRARY_SCAN,
        rootFolderPath: effectiveRootFolderPath,
      })
    );
  }, [dispatch, effectiveRootFolderPath]);

  const handleImportPress = useCallback(() => {
    dispatch(
      executeCommand({
        name: commandNames.LIBRARY_IMPORT,
        rootFolderPath: effectiveRootFolderPath,
        qualityProfileId: effectiveQualityProfileId,
        monitored,
        items: importItems,
      })
    );
  }, [
    dispatch,
    effectiveRootFolderPath,
    effectiveQualityProfileId,
    monitored,
    importItems,
  ]);

  const failedCommand = [lastScan, lastImport].find(
    (command) => command?.status === 'failed'
  );

  return (
    <PageContent title={translate('LibraryScan')}>
      <PageContentBody>
        <Alert kind={kinds.INFO}>{translate('LibraryScanHelpText')}</Alert>

        <div className={styles.form}>
          <Form>
            <FormGroup>
              <FormLabel>{translate('RootFolder')}</FormLabel>
              <FormInputGroup
                type={inputTypes.ROOT_FOLDER_SELECT}
                name="rootFolderPath"
                value={effectiveRootFolderPath}
                onChange={handleInputChange}
              />
            </FormGroup>

            <FormGroup>
              <FormLabel>{translate('QualityProfile')}</FormLabel>
              <FormInputGroup
                type={inputTypes.QUALITY_PROFILE_SELECT}
                name="qualityProfileId"
                value={effectiveQualityProfileId}
                helpText={translate('LibraryScanQualityProfileHelpText')}
                onChange={handleInputChange}
              />
            </FormGroup>

            <FormGroup>
              <FormLabel>{translate('Monitored')}</FormLabel>
              <FormInputGroup
                type={inputTypes.CHECK}
                name="monitored"
                value={monitored}
                helpText={translate('LibraryScanMonitoredHelpText')}
                onChange={handleInputChange}
              />
            </FormGroup>
          </Form>
        </div>

        <div className={styles.actions}>
          <SpinnerButton
            kind={kinds.PRIMARY}
            isSpinning={isScanning}
            isDisabled={!effectiveRootFolderPath || isImporting}
            onPress={handleScanPress}
          >
            {translate('LibraryScanStart')}
          </SpinnerButton>

          <SpinnerButton
            kind={kinds.SUCCESS}
            isSpinning={isImporting}
            isDisabled={!importItems.length || isScanning}
            onPress={handleImportPress}
          >
            {translate('LibraryScanImportSelected', {
              count: importItems.length,
            })}
          </SpinnerButton>
        </div>

        {failedCommand ? (
          <Alert kind={kinds.DANGER}>{failedCommand.message}</Alert>
        ) : null}

        {error ? (
          <Alert kind={kinds.DANGER}>{getErrorMessage(error)}</Alert>
        ) : null}

        {isFetching && !report ? <LoadingIndicator /> : null}

        {!isFetching && !report && !error && effectiveRootFolderPath ? (
          <div className={styles.empty}>
            {translate('LibraryScanNotScanned')}
          </div>
        ) : null}

        {report ? (
          <>
            <div className={styles.summary}>
              {translate('LibraryScanSummary', {
                count: candidates.length,
                matched: counts.matched ?? 0,
                choice: (counts.ambiguous ?? 0) + (counts.unmatched ?? 0),
                existing: counts.alreadyInLibrary ?? 0,
                scanned: new Date(report.scanned).toLocaleString(),
              })}
            </div>

            {report.unrecognisedFolders.length ? (
              <Alert kind={kinds.WARNING}>
                {translate('LibraryScanUnrecognisedFolders', {
                  folders: report.unrecognisedFolders.join(', '),
                })}
              </Alert>
            ) : null}

            {candidates.length ? (
              <Table columns={columns}>
                <TableBody>
                  {candidates.map((candidate) => (
                    <LibraryScanRow
                      key={candidate.id}
                      candidate={candidate}
                      platformName={
                        platformNames[candidate.platformId] ??
                        candidate.platformId
                      }
                      rootFolderPath={report.rootFolderPath}
                      gameTitleSlug={
                        candidate.gameId
                          ? gameSlugs[candidate.gameId]
                          : undefined
                      }
                      isSelected={!!selected[candidate.id]}
                      chosenMatch={chosen[candidate.id]}
                      onSelectedChange={handleSelectedChange}
                      onMatchChange={handleMatchChange}
                    />
                  ))}
                </TableBody>
              </Table>
            ) : null}
          </>
        ) : null}
      </PageContentBody>
    </PageContent>
  );
}

export default LibraryScan;
