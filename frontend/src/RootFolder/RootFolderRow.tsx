import React, { useCallback, useState } from 'react';
import { useDispatch } from 'react-redux';
import Label from 'Components/Label';
import IconButton from 'Components/Link/IconButton';
import Link from 'Components/Link/Link';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import TableRow from 'Components/Table/TableRow';
import { icons, kinds } from 'Helpers/Props';
import {
  deleteRootFolder,
  updateRootFolder,
} from 'Store/Actions/rootFolderActions';
import { LibraryLayout } from 'typings/RootFolder';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import { getLibraryLayoutName } from './libraryLayout';
import RootFolderLayoutModal, {
  RootFolderLayout,
} from './RootFolderLayoutModal';
import styles from './RootFolderRow.css';

interface RootFolderRowProps {
  id: number;
  path: string;
  layout: LibraryLayout;
  customPlatformFolder?: string;
  accessible: boolean;
  freeSpace?: number;
  unmappedFolders: object[];
}

function RootFolderRow(props: RootFolderRowProps) {
  const {
    id,
    path,
    layout,
    customPlatformFolder,
    accessible,
    freeSpace = 0,
    unmappedFolders = [],
  } = props;

  const isUnavailable = !accessible;

  const dispatch = useDispatch();

  const [isDeleteModalOpen, setIsDeleteModalOpen] = useState(false);
  const [isLayoutModalOpen, setIsLayoutModalOpen] = useState(false);

  const onEditPress = useCallback(() => {
    setIsLayoutModalOpen(true);
  }, []);

  const onLayoutModalClose = useCallback(() => {
    setIsLayoutModalOpen(false);
  }, []);

  const onLayoutSave = useCallback(
    (value: RootFolderLayout) => {
      dispatch(updateRootFolder({ id, ...value }));
    },
    [dispatch, id]
  );

  const onDeletePress = useCallback(() => {
    setIsDeleteModalOpen(true);
  }, [setIsDeleteModalOpen]);

  const onDeleteModalClose = useCallback(() => {
    setIsDeleteModalOpen(false);
  }, [setIsDeleteModalOpen]);

  const onConfirmDelete = useCallback(() => {
    dispatch(deleteRootFolder({ id }));

    setIsDeleteModalOpen(false);
  }, [dispatch, id]);

  return (
    <TableRow>
      <TableRowCell>
        {isUnavailable ? (
          <div className={styles.unavailablePath}>
            {path}

            <Label className={styles.unavailableLabel} kind={kinds.DANGER}>
              {translate('Unavailable')}
            </Label>
          </div>
        ) : (
          <Link className={styles.link} to={`/add/import/${id}`}>
            {path}
          </Link>
        )}
      </TableRowCell>

      <TableRowCell>
        {layout === 'custom' && customPlatformFolder
          ? `${getLibraryLayoutName(layout)}: ${customPlatformFolder}`
          : getLibraryLayoutName(layout)}
      </TableRowCell>

      <TableRowCell className={styles.freeSpace}>
        {isUnavailable || isNaN(Number(freeSpace))
          ? '-'
          : formatBytes(freeSpace)}
      </TableRowCell>

      <TableRowCell className={styles.unmappedFolders}>
        {isUnavailable ? '-' : unmappedFolders.length}
      </TableRowCell>

      <TableRowCell className={styles.actions}>
        <IconButton
          title={translate('EditRootFolder')}
          name={icons.EDIT}
          onPress={onEditPress}
        />

        <IconButton
          title={translate('RemoveRootFolder')}
          name={icons.REMOVE}
          onPress={onDeletePress}
        />
      </TableRowCell>

      <RootFolderLayoutModal
        isOpen={isLayoutModalOpen}
        path={path}
        layout={layout}
        customPlatformFolder={customPlatformFolder}
        isNew={false}
        onSave={onLayoutSave}
        onModalClose={onLayoutModalClose}
      />

      <ConfirmModal
        isOpen={isDeleteModalOpen}
        kind={kinds.DANGER}
        title={translate('DeleteRootFolder')}
        message={translate('DeleteRootFolderMessageText', { path })}
        confirmLabel={translate('Delete')}
        onConfirm={onConfirmDelete}
        onCancel={onDeleteModalClose}
      />
    </TableRow>
  );
}

export default RootFolderRow;
