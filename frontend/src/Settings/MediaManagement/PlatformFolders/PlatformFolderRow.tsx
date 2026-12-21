import React, { useCallback, useState } from 'react';
import Label from 'Components/Label';
import IconButton from 'Components/Link/IconButton';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import TableRow from 'Components/Table/TableRow';
import { Platform } from 'Game/Game';
import { icons, kinds, sizes } from 'Helpers/Props';
import translate from 'Utilities/String/translate';
import EditPlatformFoldersModal from './EditPlatformFoldersModal';
import styles from './PlatformFolderRow.css';

interface FolderCellProps {
  folder: string;
  defaultFolder: string;
}

function FolderCell({ folder, defaultFolder }: FolderCellProps) {
  return (
    <TableRowCell>
      {folder}

      {folder === defaultFolder ? null : (
        <Label
          className={styles.customLabel}
          kind={kinds.INFO}
          size={sizes.SMALL}
          title={translate('PlatformFolderDefault', { folder: defaultFolder })}
        >
          {translate('Custom')}
        </Label>
      )}
    </TableRowCell>
  );
}

interface PlatformFolderRowProps {
  platform: Platform;
}

function PlatformFolderRow({ platform }: PlatformFolderRowProps) {
  const [isEditModalOpen, setIsEditModalOpen] = useState(false);

  const handleEditPress = useCallback(() => {
    setIsEditModalOpen(true);
  }, []);

  const handleEditModalClose = useCallback(() => {
    setIsEditModalOpen(false);
  }, []);

  return (
    <TableRow>
      <TableRowCell>{platform.name}</TableRowCell>

      <FolderCell
        folder={platform.emuDeckFolder}
        defaultFolder={platform.defaultEmuDeckFolder}
      />

      <FolderCell
        folder={platform.romMSlug}
        defaultFolder={platform.defaultRomMSlug}
      />

      <TableRowCell className={styles.actions}>
        <IconButton
          title={translate('EditPlatformFolders')}
          name={icons.EDIT}
          onPress={handleEditPress}
        />
      </TableRowCell>

      <EditPlatformFoldersModal
        isOpen={isEditModalOpen}
        platform={platform}
        onModalClose={handleEditModalClose}
      />
    </TableRow>
  );
}

export default PlatformFolderRow;
