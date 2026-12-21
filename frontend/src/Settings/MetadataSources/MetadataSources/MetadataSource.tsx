import React, { useCallback, useState } from 'react';
import { useDispatch } from 'react-redux';
import Card from 'Components/Card';
import Label from 'Components/Label';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import { kinds } from 'Helpers/Props';
import { deleteMetadataSource } from 'Store/Actions/settingsActions';
import MetadataSourceModel from 'typings/MetadataSource';
import translate from 'Utilities/String/translate';
import EditMetadataSourceModal from './EditMetadataSourceModal';
import styles from './MetadataSource.css';

function MetadataSource({
  id,
  name,
  enableSearch,
  enableRefresh,
  supportsSearch,
  priority,
}: MetadataSourceModel) {
  const dispatch = useDispatch();

  const [isEditMetadataSourceModalOpen, setIsEditMetadataSourceModalOpen] =
    useState(false);
  const [isDeleteMetadataSourceModalOpen, setIsDeleteMetadataSourceModalOpen] =
    useState(false);

  const isSearchEnabled = supportsSearch && enableSearch;

  const handleEditMetadataSourcePress = useCallback(() => {
    setIsEditMetadataSourceModalOpen(true);
  }, []);

  const handleEditMetadataSourceModalClose = useCallback(() => {
    setIsEditMetadataSourceModalOpen(false);
  }, []);

  const handleDeleteMetadataSourcePress = useCallback(() => {
    setIsEditMetadataSourceModalOpen(false);
    setIsDeleteMetadataSourceModalOpen(true);
  }, []);

  const handleDeleteMetadataSourceModalClose = useCallback(() => {
    setIsDeleteMetadataSourceModalOpen(false);
  }, []);

  const handleConfirmDeleteMetadataSource = useCallback(() => {
    dispatch(deleteMetadataSource({ id }));
  }, [id, dispatch]);

  return (
    <Card
      className={styles.metadataSource}
      overlayContent={true}
      onPress={handleEditMetadataSourcePress}
    >
      <div className={styles.name}>{name}</div>

      <div className={styles.enabled}>
        {supportsSearch ? (
          <Label
            kind={isSearchEnabled ? kinds.SUCCESS : kinds.DISABLED}
            outline={!isSearchEnabled}
          >
            {translate('Search')}
          </Label>
        ) : null}

        <Label
          kind={enableRefresh ? kinds.SUCCESS : kinds.DISABLED}
          outline={!enableRefresh}
        >
          {translate('Refresh')}
        </Label>

        <Label kind={kinds.DEFAULT}>
          {translate('Priority')}: {priority}
        </Label>
      </div>

      <EditMetadataSourceModal
        id={id}
        isOpen={isEditMetadataSourceModalOpen}
        onModalClose={handleEditMetadataSourceModalClose}
        onDeleteMetadataSourcePress={handleDeleteMetadataSourcePress}
      />

      <ConfirmModal
        isOpen={isDeleteMetadataSourceModalOpen}
        kind={kinds.DANGER}
        title={translate('DeleteMetadataSource')}
        message={translate('DeleteMetadataSourceMessageText', { name })}
        confirmLabel={translate('Delete')}
        onConfirm={handleConfirmDeleteMetadataSource}
        onCancel={handleDeleteMetadataSourceModalClose}
      />
    </Card>
  );
}

export default MetadataSource;
