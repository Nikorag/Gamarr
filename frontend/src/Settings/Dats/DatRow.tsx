import React, { useCallback } from 'react';
import SelectInput from 'Components/Form/SelectInput';
import IconButton from 'Components/Link/IconButton';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import TableRow from 'Components/Table/TableRow';
import { icons } from 'Helpers/Props';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';
import { Dat, DatSource } from './useDats';
import styles from './DatSettings.css';

const sourceNames: Record<DatSource, string> = {
  noIntro: 'No-Intro',
  redump: 'Redump',
  tosec: 'TOSEC',
  other: '',
};

interface DatRowProps {
  dat: Dat;
  platformOptions: { key: string; value: string }[];
  onPlatformChange: (dat: Dat, platformId?: string) => void;
  onDeletePress: (dat: Dat) => void;
}

function DatRow({
  dat,
  platformOptions,
  onPlatformChange,
  onDeletePress,
}: DatRowProps) {
  const handlePlatformChange = useCallback(
    ({ value }: InputChanged<string>) =>
      onPlatformChange(dat, value || undefined),
    [dat, onPlatformChange]
  );

  const handleDeletePress = useCallback(
    () => onDeletePress(dat),
    [dat, onDeletePress]
  );

  return (
    <TableRow>
      <TableRowCell>
        <div>{dat.name}</div>
        <div className={styles.detail}>
          {[sourceNames[dat.source], dat.version].filter(Boolean).join(' · ')}
        </div>
      </TableRowCell>
      <TableRowCell className={styles.platform}>
        <SelectInput
          name="platformId"
          value={dat.platformId ?? ''}
          values={platformOptions}
          hasWarning={!dat.platformId}
          onChange={handlePlatformChange}
        />
      </TableRowCell>
      <TableRowCell>
        {translate('DatGamesAndRoms', {
          games: dat.gameCount,
          roms: dat.romCount,
        })}
      </TableRowCell>
      <TableRowCell className={styles.detail}>
        {dat.fromFolder ? translate('DatFromFolder') : dat.fileName}
      </TableRowCell>
      <TableRowCell className={styles.actions}>
        {dat.fromFolder ? null : (
          <IconButton
            name={icons.DELETE}
            title={translate('Delete')}
            onPress={handleDeletePress}
          />
        )}
      </TableRowCell>
    </TableRow>
  );
}

export default DatRow;
