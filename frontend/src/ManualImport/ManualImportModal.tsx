import React, { useCallback, useEffect, useMemo, useState } from 'react';
import Alert from 'Components/Alert';
import CheckInput from 'Components/Form/CheckInput';
import Form from 'Components/Form/Form';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import Label from 'Components/Label';
import Button from 'Components/Link/Button';
import SpinnerButton from 'Components/Link/SpinnerButton';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import TableRow from 'Components/Table/TableRow';
import { getRegionName } from 'Game/regions';
import { useComponents, useGames } from 'Game/useGames';
import { inputTypes, kinds, sizes } from 'Helpers/Props';
import { CheckInputChanged, InputChanged } from 'typings/inputs';
import formatBytes from 'Utilities/Number/formatBytes';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import { ImportTransfer, ManualImportSet } from './ManualImport';
import { useManualImport, useManualImportSource } from './useManualImport';
import styles from './ManualImportModal.css';

const columns: Column[] = [
  { name: 'select', label: '', isVisible: true },
  { name: 'name', label: () => translate('Name'), isVisible: true },
  { name: 'files', label: () => translate('Files'), isVisible: true },
  { name: 'size', label: () => translate('Size'), isVisible: true },
  { name: 'status', label: () => translate('Status'), isVisible: true },
];

function getTransferOptions() {
  return [
    { key: 'auto', value: translate('ManualImportTransferAuto') },
    { key: 'move', value: translate('MoveFiles') },
    { key: 'copy', value: translate('HardlinkCopyFiles') },
  ];
}

interface SetRowProps {
  set: ManualImportSet;
  isSelected: boolean;
  onSelectedChange: (name: string, value: boolean) => void;
}

function SetRow({ set, isSelected, onSelectedChange }: SetRowProps) {
  const hasProblems = set.problems.length > 0;

  const handleChange = useCallback(
    ({ value }: CheckInputChanged) => {
      onSelectedChange(set.name, value);
    },
    [set.name, onSelectedChange]
  );

  let status = (
    <Label kind={kinds.WARNING} title={translate('NamedDifferentlyTooltip')}>
      {translate('NamedDifferently')}
    </Label>
  );

  if (hasProblems) {
    status = (
      <ul className={styles.problems}>
        {set.problems.map((problem) => (
          <li key={problem}>{problem}</li>
        ))}
      </ul>
    );
  } else if (set.matchesGame) {
    status = <Label kind={kinds.SUCCESS}>{translate('MatchesGame')}</Label>;
  }

  return (
    <TableRow>
      <TableRowCell className={styles.select}>
        <CheckInput
          name={set.name}
          value={isSelected}
          isDisabled={hasProblems}
          onChange={handleChange}
        />
      </TableRowCell>

      <TableRowCell>
        <div>{set.name}</div>
        <div className={styles.details}>
          {set.fromArchive
            ? translate('ExtractedFrom', { archive: set.fromArchive })
            : set.relativePath}
          {set.regions.length
            ? ` · ${set.regions.map(getRegionName).join(', ')}`
            : ''}
        </div>
        {set.importsAs ? (
          <div className={styles.details}>
            {translate('ManualImportImportsAs', { component: set.importsAs })}
          </div>
        ) : null}
      </TableRowCell>

      <TableRowCell>
        {set.discs > 1
          ? translate('DiscsAndFiles', {
              discs: set.discs,
              files: set.fileCount,
            })
          : set.fileCount}
      </TableRowCell>

      <TableRowCell>{formatBytes(set.size)}</TableRowCell>

      <TableRowCell>
        {status}
        {!hasProblems && set.replaces.length ? (
          <div className={styles.replaces}>
            {translate('ManualImportReplaces', {
              files: set.replaces.join(', '),
            })}
          </div>
        ) : null}
      </TableRowCell>
    </TableRow>
  );
}

interface ManualImportModalContentProps {
  downloadId?: string;
  folder?: string;
  title: string;
  platformReleaseId?: number;
  onModalClose: () => void;
}

function ManualImportModalContent({
  downloadId,
  folder,
  title,
  platformReleaseId: initialPlatformReleaseId,
  onModalClose,
}: ManualImportModalContentProps) {
  const { data: games = [] } = useGames();
  const [platformReleaseId, setPlatformReleaseId] = useState<
    number | undefined
  >(initialPlatformReleaseId);
  const [transfer, setTransfer] = useState<ImportTransfer>('auto');
  const [componentId, setComponentId] = useState(0);
  const { data: components = [] } = useComponents(
    platformReleaseId ?? 0,
    !!platformReleaseId
  );
  const [selected, setSelected] = useState<Record<string, boolean>>({});

  const {
    data: source,
    error: sourceError,
    isFetching,
  } = useManualImportSource(downloadId, folder, platformReleaseId, true);

  const {
    mutate: importFiles,
    isPending: isImporting,
    error: importError,
  } = useManualImport();

  // Copies named like the game start selected; others wait for the person to choose them.
  useEffect(() => {
    setSelected(
      (source?.sets ?? []).reduce<Record<string, boolean>>((acc, set) => {
        acc[set.name] = set.problems.length === 0 && set.matchesGame;
        return acc;
      }, {})
    );
  }, [source]);

  const platformReleaseOptions = useMemo(() => {
    return [...games]
      .sort((a, b) => a.sortTitle.localeCompare(b.sortTitle))
      .flatMap((game) =>
        game.platformReleases.map((release) => ({
          key: release.id,
          value: release.edition
            ? `${game.title} — ${release.platformName} (${release.edition})`
            : `${game.title} — ${release.platformName}`,
        }))
      );
  }, [games]);

  const handlePlatformReleaseChange = useCallback(
    ({ value }: InputChanged<number>) => {
      setPlatformReleaseId(value);
      setComponentId(0);
    },
    []
  );

  const componentOptions = useMemo(
    () => [
      { key: 0, value: translate('ManualImportDetectComponent') },
      ...components
        .filter((c) => c.type !== 'update')
        .map((c) => ({
          key: c.id,
          value:
            c.type === 'base'
              ? translate('BaseGame')
              : translate('DlcName', { name: c.title ?? c.key }),
        })),
    ],
    [components]
  );

  const handleComponentChange = useCallback(
    ({ value }: InputChanged<number>) => {
      setComponentId(value);
    },
    []
  );

  const handleTransferChange = useCallback(
    ({ value }: InputChanged<ImportTransfer>) => {
      setTransfer(value);
    },
    []
  );

  const handleSelectedChange = useCallback((name: string, value: boolean) => {
    setSelected((current) => ({ ...current, [name]: value }));
  }, []);

  const selectedNames = useMemo(
    () => Object.keys(selected).filter((name) => selected[name]),
    [selected]
  );

  const handleImportPress = useCallback(() => {
    if (!platformReleaseId) {
      return;
    }

    importFiles(
      {
        downloadId,
        sourcePath: downloadId ? undefined : source?.sourcePath,
        platformReleaseId,
        setNames: selectedNames,
        componentId: componentId || undefined,
        transfer,
      },
      { onSuccess: onModalClose }
    );
  }, [
    importFiles,
    downloadId,
    source,
    platformReleaseId,
    selectedNames,
    componentId,
    transfer,
    onModalClose,
  ]);

  return (
    <ModalContent onModalClose={onModalClose}>
      <ModalHeader>{translate('ManualImportTitle', { title })}</ModalHeader>

      <ModalBody>
        {source?.sourcePath ? (
          <div className={styles.sourcePath}>{source.sourcePath}</div>
        ) : null}

        <Form>
          <FormGroup size={sizes.MEDIUM}>
            <FormLabel>{translate('PlatformRelease')}</FormLabel>
            <FormInputGroup
              type={inputTypes.SELECT}
              name="platformReleaseId"
              value={platformReleaseId ?? 0}
              values={[
                {
                  key: 0,
                  value: translate('ManualImportSelectPlatformRelease'),
                  isDisabled: true,
                },
                ...platformReleaseOptions,
              ]}
              helpText={translate('ManualImportPlatformReleaseHelpText')}
              onChange={handlePlatformReleaseChange}
            />
          </FormGroup>

          {platformReleaseId && components.length > 1 ? (
            <FormGroup size={sizes.MEDIUM}>
              <FormLabel>{translate('ImportAs')}</FormLabel>
              <FormInputGroup
                type={inputTypes.SELECT}
                name="componentId"
                value={componentId}
                values={componentOptions}
                helpText={translate('ManualImportComponentHelpText')}
                onChange={handleComponentChange}
              />
            </FormGroup>
          ) : null}

          <FormGroup size={sizes.MEDIUM}>
            <FormLabel>{translate('ImportMode')}</FormLabel>
            <FormInputGroup
              type={inputTypes.SELECT}
              name="transfer"
              value={transfer}
              values={getTransferOptions()}
              helpText={translate('ManualImportTransferHelpText')}
              onChange={handleTransferChange}
            />
          </FormGroup>
        </Form>

        {sourceError ? (
          <Alert kind={kinds.DANGER}>{getErrorMessage(sourceError)}</Alert>
        ) : null}

        {importError ? (
          <Alert kind={kinds.DANGER}>{getErrorMessage(importError)}</Alert>
        ) : null}

        {isFetching ? <LoadingIndicator /> : null}

        {!isFetching && source && !platformReleaseId ? (
          <Alert kind={kinds.INFO}>
            {translate('ManualImportChoosePlatformRelease')}
          </Alert>
        ) : null}

        {!isFetching && source?.problems.length ? (
          <Alert kind={kinds.WARNING}>
            <ul>
              {source.problems.map((problem) => (
                <li key={problem}>{problem}</li>
              ))}
            </ul>
          </Alert>
        ) : null}

        {!isFetching && source?.sets.length ? (
          <Table columns={columns}>
            <TableBody>
              {source.sets.map((set) => (
                <SetRow
                  key={set.name}
                  set={set}
                  isSelected={!!selected[set.name]}
                  onSelectedChange={handleSelectedChange}
                />
              ))}
            </TableBody>
          </Table>
        ) : null}

        {!isFetching && source?.ignoredFiles.length ? (
          <div className={styles.ignored}>
            {translate('ManualImportIgnoredFiles', {
              files: source.ignoredFiles.join(', '),
            })}
          </div>
        ) : null}
      </ModalBody>

      <ModalFooter>
        <Button onPress={onModalClose}>{translate('Cancel')}</Button>
        <SpinnerButton
          kind={kinds.PRIMARY}
          isSpinning={isImporting}
          isDisabled={!platformReleaseId || selectedNames.length === 0}
          onPress={handleImportPress}
        >
          {translate('Import')}
        </SpinnerButton>
      </ModalFooter>
    </ModalContent>
  );
}

interface ManualImportModalProps extends ManualImportModalContentProps {
  isOpen: boolean;
}

function ManualImportModal({
  isOpen,
  onModalClose,
  ...otherProps
}: ManualImportModalProps) {
  return (
    <Modal isOpen={isOpen} size={sizes.EXTRA_LARGE} onModalClose={onModalClose}>
      <ManualImportModalContent {...otherProps} onModalClose={onModalClose} />
    </Modal>
  );
}

export default ManualImportModal;
