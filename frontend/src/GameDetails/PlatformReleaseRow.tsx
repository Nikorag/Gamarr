import React, { useCallback, useMemo, useState } from 'react';
import { useDispatch, useSelector } from 'react-redux';
import * as commandNames from 'Commands/commandNames';
import Label from 'Components/Label';
import IconButton from 'Components/Link/IconButton';
import SpinnerIconButton from 'Components/Link/SpinnerIconButton';
import MonitorToggleButton from 'Components/MonitorToggleButton';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import TableRow from 'Components/Table/TableRow';
import { PlatformRelease } from 'Game/Game';
import { getReleaseKind } from 'Game/gameStatus';
import {
  getRegionName,
  getStatusName,
  getVariantMonitoringName,
} from 'Game/regions';
import { icons } from 'Helpers/Props';
import { executeCommand } from 'Store/Actions/commandActions';
import createCommandsSelector from 'Store/Selectors/createCommandsSelector';
import { findCommand, isCommandExecuting } from 'Utilities/Command';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import GameComponentsModal from './GameComponentsModal';
import GameFilesModal from './GameFilesModal';
import GameInteractiveSearchModal from './Search/GameInteractiveSearchModal';
import styles from './GameDetails.css';

interface PlatformReleaseRowProps {
  release: PlatformRelease;
  gameTitle: string;
  isSaving: boolean;
  onMonitoredPress: (release: PlatformRelease, monitored: boolean) => void;
  onEditPress: (release: PlatformRelease) => void;
  onDeletePress: (release: PlatformRelease) => void;
}

function formatDate(date?: string) {
  return date
    ? new Date(date).toLocaleDateString(undefined, { timeZone: 'UTC' })
    : '';
}

function PlatformReleaseRow({
  release,
  gameTitle,
  isSaving,
  onMonitoredPress,
  onEditPress,
  onDeletePress,
}: PlatformReleaseRowProps) {
  const handleMonitoredPress = useCallback(
    (monitored: boolean) => onMonitoredPress(release, monitored),
    [release, onMonitoredPress]
  );

  const handleEditPress = useCallback(
    () => onEditPress(release),
    [release, onEditPress]
  );

  const handleDeletePress = useCallback(
    () => onDeletePress(release),
    [release, onDeletePress]
  );

  const dispatch = useDispatch();
  const commands = useSelector(createCommandsSelector());
  const [isInteractiveSearchOpen, setIsInteractiveSearchOpen] = useState(false);

  const isSearching = useMemo(
    () =>
      isCommandExecuting(
        findCommand(commands, {
          name: commandNames.GAME_SEARCH,
          platformReleaseIds: [release.id],
        })
      ),
    [commands, release.id]
  );

  const handleSearchPress = useCallback(() => {
    dispatch(
      executeCommand({
        name: commandNames.GAME_SEARCH,
        platformReleaseIds: [release.id],
      })
    );
  }, [release.id, dispatch]);

  const handleInteractiveSearchPress = useCallback(
    () => setIsInteractiveSearchOpen(true),
    []
  );

  const handleInteractiveSearchClose = useCallback(
    () => setIsInteractiveSearchOpen(false),
    []
  );

  const [isFilesOpen, setIsFilesOpen] = useState(false);

  const handleFilesPress = useCallback(() => setIsFilesOpen(true), []);

  const handleFilesClose = useCallback(() => setIsFilesOpen(false), []);

  const [isComponentsOpen, setIsComponentsOpen] = useState(false);

  const handleComponentsPress = useCallback(
    () => setIsComponentsOpen(true),
    []
  );

  const handleComponentsClose = useCallback(
    () => setIsComponentsOpen(false),
    []
  );

  return (
    <TableRow>
      <TableRowCell>
        <MonitorToggleButton
          monitored={release.monitored}
          isSaving={isSaving}
          onPress={handleMonitoredPress}
        />
      </TableRowCell>
      <TableRowCell>
        {release.platformName}
        {release.edition ? ` (${release.edition})` : ''}
      </TableRowCell>
      <TableRowCell>{formatDate(release.releaseDate)}</TableRowCell>
      <TableRowCell className={styles.regions}>
        {release.regionalReleases
          .map((r) => getRegionName(r.region))
          .join(', ')}
      </TableRowCell>
      <TableRowCell>
        {release.preferredRegions.map(getRegionName).join(' › ')}
      </TableRowCell>
      <TableRowCell>
        {getVariantMonitoringName(release.variantMonitoring)}
      </TableRowCell>
      <TableRowCell>
        <Label kind={getReleaseKind(release)}>
          {release.monitored
            ? getStatusName(release.hasGame ? 'available' : release.status)
            : translate('Unmonitored')}
        </Label>
      </TableRowCell>
      <TableRowCell>
        {release.fileCount
          ? `${formatBytes(release.sizeOnDisk)} · ${translate('CountFiles', {
              count: release.fileCount,
            })}`
          : '-'}
      </TableRowCell>
      <TableRowCell className={styles.actions}>
        <SpinnerIconButton
          name={icons.SEARCH}
          title={translate('AutomaticSearch')}
          isSpinning={isSearching}
          onPress={handleSearchPress}
        />
        <IconButton
          name={icons.INTERACTIVE}
          title={translate('InteractiveSearch')}
          onPress={handleInteractiveSearchPress}
        />
        <IconButton
          name={icons.FILE}
          title={translate('Files')}
          onPress={handleFilesPress}
        />
        <IconButton
          name={icons.COMPONENTS}
          title={translate('DlcAndUpdates')}
          onPress={handleComponentsPress}
        />
        <IconButton
          name={icons.EDIT}
          title={translate('Edit')}
          onPress={handleEditPress}
        />
        <IconButton
          name={icons.DELETE}
          title={translate('Delete')}
          onPress={handleDeletePress}
        />
      </TableRowCell>

      <GameInteractiveSearchModal
        isOpen={isInteractiveSearchOpen}
        gameTitle={gameTitle}
        platformRelease={release}
        onModalClose={handleInteractiveSearchClose}
      />

      <GameFilesModal
        isOpen={isFilesOpen}
        gameTitle={gameTitle}
        release={release}
        onModalClose={handleFilesClose}
      />

      <GameComponentsModal
        isOpen={isComponentsOpen}
        gameTitle={gameTitle}
        release={release}
        onModalClose={handleComponentsClose}
      />
    </TableRow>
  );
}

export default PlatformReleaseRow;
