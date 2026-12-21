import React, { useCallback } from 'react';
import { useDispatch } from 'react-redux';
import Modal from 'Components/Modal/Modal';
import { sizes } from 'Helpers/Props';
import { clearPendingChanges } from 'Store/Actions/baseActions';
import {
  cancelSaveMetadataSource,
  cancelTestMetadataSource,
} from 'Store/Actions/settingsActions';
import EditMetadataSourceModalContent, {
  EditMetadataSourceModalContentProps,
} from './EditMetadataSourceModalContent';

const section = 'settings.metadataSources';

interface EditMetadataSourceModalProps
  extends EditMetadataSourceModalContentProps {
  isOpen: boolean;
}

function EditMetadataSourceModal({
  isOpen,
  onModalClose,
  ...otherProps
}: EditMetadataSourceModalProps) {
  const dispatch = useDispatch();

  const handleModalClose = useCallback(() => {
    dispatch(clearPendingChanges({ section }));
    dispatch(cancelTestMetadataSource({ section }));
    dispatch(cancelSaveMetadataSource({ section }));

    onModalClose();
  }, [dispatch, onModalClose]);

  return (
    <Modal size={sizes.MEDIUM} isOpen={isOpen} onModalClose={handleModalClose}>
      <EditMetadataSourceModalContent
        {...otherProps}
        onModalClose={handleModalClose}
      />
    </Modal>
  );
}

export default EditMetadataSourceModal;
