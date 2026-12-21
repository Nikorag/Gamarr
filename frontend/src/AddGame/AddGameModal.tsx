import React from 'react';
import Modal from 'Components/Modal/Modal';
import AddGameModalContent, {
  AddGameModalContentProps,
} from './AddGameModalContent';

interface AddGameModalProps extends AddGameModalContentProps {
  isOpen: boolean;
}

function AddGameModal({
  isOpen,
  onModalClose,
  ...otherProps
}: AddGameModalProps) {
  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <AddGameModalContent {...otherProps} onModalClose={onModalClose} />
    </Modal>
  );
}

export default AddGameModal;
