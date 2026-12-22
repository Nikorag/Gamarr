import { useQueryClient } from '@tanstack/react-query';
import React, { useCallback, useMemo } from 'react';
import { useDispatch, useSelector } from 'react-redux';
import * as commandNames from 'Commands/commandNames';
import useOnCommandFinished from 'Commands/useOnCommandFinished';
import Alert from 'Components/Alert';
import Label from 'Components/Label';
import Button from 'Components/Link/Button';
import SpinnerButton from 'Components/Link/SpinnerButton';
import SpinnerIconButton from 'Components/Link/SpinnerIconButton';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import MonitorToggleButton from 'Components/MonitorToggleButton';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import TableRow from 'Components/Table/TableRow';
import { GameComponent, PlatformRelease } from 'Game/Game';
import {
  COMPONENTS_KEY,
  GAMES_KEY,
  useComponents,
  useSetComponentsMonitored,
} from 'Game/useGames';
import { icons, kinds, sizes } from 'Helpers/Props';
import { executeCommand } from 'Store/Actions/commandActions';
import createCommandsSelector from 'Store/Selectors/createCommandsSelector';
import { findCommand, isCommandExecuting } from 'Utilities/Command';
import formatBytes from 'Utilities/Number/formatBytes';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import styles from './GameFilesModal.css';

const columns: Column[] = [
  { name: 'monitored', label: '', isVisible: true },
  { name: 'title', label: () => translate('Title'), isVisible: true },
  { name: 'status', label: () => translate('Status'), isVisible: true },
  { name: 'size', label: () => translate('SizeOnDisk'), isVisible: true },
  { name: 'actions', label: '', isVisible: true },
];

function getComponentTitle(component: GameComponent) {
  return component.type === 'update'
    ? translate('UpdateVersion', { version: component.key })
    : component.title ?? component.key;
}

interface ComponentRowProps {
  component: GameComponent;
  isSaving: boolean;
  onMonitoredPress: (component: GameComponent, monitored: boolean) => void;
}

function ComponentRow({
  component,
  isSaving,
  onMonitoredPress,
}: ComponentRowProps) {
  const dispatch = useDispatch();
  const commands = useSelector(createCommandsSelector());

  const searchCommand = useMemo(
    () => ({ name: commandNames.DLC_SEARCH, componentIds: [component.id] }),
    [component.id]
  );

  const isSearching = isCommandExecuting(findCommand(commands, searchCommand));

  const handleMonitoredPress = useCallback(
    (monitored: boolean) => onMonitoredPress(component, monitored),
    [component, onMonitoredPress]
  );

  const handleSearchPress = useCallback(() => {
    dispatch(executeCommand(searchCommand));
  }, [searchCommand, dispatch]);

  const held = component.fileCount > 0;

  return (
    <TableRow>
      <TableRowCell>
        {component.type === 'dlc' ? (
          <MonitorToggleButton
            monitored={component.monitored}
            isSaving={isSaving}
            onPress={handleMonitoredPress}
          />
        ) : null}
      </TableRowCell>
      <TableRowCell className={styles.path}>
        {getComponentTitle(component)}
        {component.files.map((file) => (
          <div key={file.id} className={styles.detail}>
            {file.relativePath}
          </div>
        ))}
      </TableRowCell>
      <TableRowCell>
        <Label kind={held ? kinds.SUCCESS : kinds.DEFAULT}>
          {held ? translate('Downloaded') : translate('Missing')}
        </Label>
      </TableRowCell>
      <TableRowCell>
        {held ? formatBytes(component.sizeOnDisk) : '-'}
      </TableRowCell>
      <TableRowCell>
        {component.type === 'dlc' ? (
          <SpinnerIconButton
            name={icons.SEARCH}
            title={translate('SearchForDlc')}
            isSpinning={isSearching}
            onPress={handleSearchPress}
          />
        ) : null}
      </TableRowCell>
    </TableRow>
  );
}

interface GameComponentsModalProps {
  isOpen: boolean;
  gameTitle: string;
  release: PlatformRelease;
  onModalClose: () => void;
}

// The DLC and updates of a platform release: what is held, and which DLC is wanted.
function GameComponentsModal({
  isOpen,
  gameTitle,
  release,
  onModalClose,
}: GameComponentsModalProps) {
  const dispatch = useDispatch();
  const queryClient = useQueryClient();
  const commands = useSelector(createCommandsSelector());

  const { data, isFetching, error } = useComponents(release.id, isOpen);
  const { mutate: setMonitored, isPending: isSaving } =
    useSetComponentsMonitored();

  const components = useMemo(
    () => (data ?? []).filter((c) => c.type !== 'base'),
    [data]
  );

  const dlc = components.filter((c) => c.type === 'dlc');
  const updates = components.filter((c) => c.type === 'update');

  const updateSearchCommand = useMemo(
    () => ({
      name: commandNames.UPDATE_SEARCH,
      platformReleaseIds: [release.id],
    }),
    [release.id]
  );

  const isSearchingUpdates = isCommandExecuting(
    findCommand(commands, updateSearchCommand)
  );

  const isSearchingDlc = isCommandExecuting(
    findCommand(commands, { name: commandNames.DLC_SEARCH })
  );

  const refresh = useCallback(() => {
    queryClient.invalidateQueries({ queryKey: [COMPONENTS_KEY] });
    queryClient.invalidateQueries({ queryKey: [GAMES_KEY] });
  }, [queryClient]);

  useOnCommandFinished(isSearchingUpdates || isSearchingDlc, refresh);

  const handleMonitoredPress = useCallback(
    (component: GameComponent, monitored: boolean) => {
      setMonitored({ ids: [component.id], monitored });
    },
    [setMonitored]
  );

  const handleSearchMonitoredDlcPress = useCallback(() => {
    dispatch(
      executeCommand({
        name: commandNames.DLC_SEARCH,
        componentIds: dlc.filter((c) => c.monitored).map((c) => c.id),
      })
    );
  }, [dlc, dispatch]);

  const handleUpdateSearchPress = useCallback(() => {
    dispatch(executeCommand(updateSearchCommand));
  }, [updateSearchCommand, dispatch]);

  return (
    <Modal isOpen={isOpen} size={sizes.EXTRA_LARGE} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>
          {translate('GameComponentsTitle', {
            title: gameTitle,
            platform: release.platformName,
          })}
        </ModalHeader>

        <ModalBody>
          {error ? (
            <Alert kind={kinds.DANGER}>{getErrorMessage(error)}</Alert>
          ) : null}

          {!data && isFetching ? <LoadingIndicator /> : null}

          {data && !components.length ? (
            <Alert kind={kinds.INFO}>{translate('GameComponentsNone')}</Alert>
          ) : null}

          {components.length ? (
            <Table columns={columns}>
              <TableBody>
                {[...dlc, ...updates].map((component) => (
                  <ComponentRow
                    key={component.id}
                    component={component}
                    isSaving={isSaving}
                    onMonitoredPress={handleMonitoredPress}
                  />
                ))}
              </TableBody>
            </Table>
          ) : null}

          <div className={styles.detail}>
            {release.monitorUpdates
              ? translate('GameComponentsUpdatesMonitored')
              : translate('GameComponentsUpdatesNotMonitored')}
          </div>
        </ModalBody>

        <ModalFooter>
          <SpinnerButton
            isSpinning={isSearchingDlc}
            isDisabled={!dlc.some((c) => c.monitored)}
            onPress={handleSearchMonitoredDlcPress}
          >
            {translate('SearchMonitoredDlc')}
          </SpinnerButton>

          <SpinnerButton
            isSpinning={isSearchingUpdates}
            onPress={handleUpdateSearchPress}
          >
            {translate('SearchForUpdate')}
          </SpinnerButton>

          <Button onPress={onModalClose}>{translate('Close')}</Button>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default GameComponentsModal;
