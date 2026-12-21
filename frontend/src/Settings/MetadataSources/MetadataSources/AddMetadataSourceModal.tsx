import React from 'react';
import Modal from 'Components/Modal/Modal';
import AddMetadataSourceModalContent from './AddMetadataSourceModalContent';

interface AddMetadataSourceModalProps {
  isOpen: boolean;
  onMetadataSourceSelect: () => void;
  onModalClose: () => void;
}

function AddMetadataSourceModal({
  isOpen,
  onMetadataSourceSelect,
  onModalClose,
}: AddMetadataSourceModalProps) {
  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <AddMetadataSourceModalContent
        onMetadataSourceSelect={onMetadataSourceSelect}
        onModalClose={onModalClose}
      />
    </Modal>
  );
}

export default AddMetadataSourceModal;
