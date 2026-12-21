import React, { useCallback, useState } from 'react';
import Alert from 'Components/Alert';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import Button from 'Components/Link/Button';
import SpinnerButton from 'Components/Link/SpinnerButton';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { inputTypes, kinds } from 'Helpers/Props';
import { ApiError } from 'Utilities/Fetch/fetchJson';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';

interface DeleteModalProps {
  isOpen: boolean;
  title: string;
  message: string;
  isDeleting: boolean;
  error: ApiError | null;
  onConfirm: (deleteFiles: boolean) => void;
  onModalClose: () => void;
}

// Delete confirmation with the option to send files to the recycle bin as well.
function DeleteModal({
  isOpen,
  title,
  message,
  isDeleting,
  error,
  onConfirm,
  onModalClose,
}: DeleteModalProps) {
  const [deleteFiles, setDeleteFiles] = useState(false);

  const handleDeleteFilesChange = useCallback(
    ({ value }: { value: boolean }) => setDeleteFiles(value),
    []
  );

  const handleConfirm = useCallback(
    () => onConfirm(deleteFiles),
    [onConfirm, deleteFiles]
  );

  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>{title}</ModalHeader>
        <ModalBody>
          <div>{message}</div>

          <FormGroup>
            <FormLabel>{translate('DeleteFiles')}</FormLabel>
            <FormInputGroup
              type={inputTypes.CHECK}
              name="deleteFiles"
              value={deleteFiles}
              helpText={translate('DeleteGameFilesHelpText')}
              kind={kinds.DANGER}
              onChange={handleDeleteFilesChange}
            />
          </FormGroup>

          {error ? (
            <Alert kind={kinds.DANGER}>{getErrorMessage(error)}</Alert>
          ) : null}
        </ModalBody>
        <ModalFooter>
          <Button onPress={onModalClose}>{translate('Cancel')}</Button>
          <SpinnerButton
            kind={kinds.DANGER}
            isSpinning={isDeleting}
            onPress={handleConfirm}
          >
            {translate('Delete')}
          </SpinnerButton>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default DeleteModal;
