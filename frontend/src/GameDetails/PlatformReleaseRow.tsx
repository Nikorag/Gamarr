import React, { useCallback } from 'react';
import Label from 'Components/Label';
import IconButton from 'Components/Link/IconButton';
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
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import styles from './GameDetails.css';

interface PlatformReleaseRowProps {
  release: PlatformRelease;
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
            ? getStatusName(
                release.fileCount > 0 ? 'available' : release.status
              )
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
    </TableRow>
  );
}

export default PlatformReleaseRow;
