import React, { useCallback, useState } from 'react';
import Alert from 'Components/Alert';
import Form from 'Components/Form/Form';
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
import { Platform } from 'Game/Game';
import { useSetPlatformFolders } from 'Game/useGames';
import { inputTypes, kinds } from 'Helpers/Props';
import { InputChanged } from 'typings/inputs';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';

interface EditPlatformFoldersModalContentProps {
  platform: Platform;
  onModalClose: () => void;
}

function EditPlatformFoldersModalContent({
  platform,
  onModalClose,
}: EditPlatformFoldersModalContentProps) {
  const [emuDeckFolder, setEmuDeckFolder] = useState(platform.emuDeckFolder);
  const [romMSlug, setRomMSlug] = useState(platform.romMSlug);
  const { mutate, isPending, error } = useSetPlatformFolders(platform.id);

  const handleInputChange = useCallback(
    ({ name, value }: InputChanged<string>) => {
      if (name === 'emuDeckFolder') {
        setEmuDeckFolder(value);
      } else {
        setRomMSlug(value);
      }
    },
    []
  );

  const save = useCallback(
    (folders: { emuDeckFolder: string; romMSlug: string }) => {
      mutate(folders, { onSuccess: onModalClose });
    },
    [mutate, onModalClose]
  );

  const handleSavePress = useCallback(() => {
    save({ emuDeckFolder, romMSlug });
  }, [save, emuDeckFolder, romMSlug]);

  const handleResetPress = useCallback(() => {
    save({ emuDeckFolder: '', romMSlug: '' });
  }, [save]);

  const isCustom =
    platform.emuDeckFolder !== platform.defaultEmuDeckFolder ||
    platform.romMSlug !== platform.defaultRomMSlug;

  return (
    <ModalContent onModalClose={onModalClose}>
      <ModalHeader>
        {translate('EditPlatformFoldersModalHeader', { name: platform.name })}
      </ModalHeader>

      <ModalBody>
        {error ? (
          <Alert kind={kinds.DANGER}>
            {getErrorMessage(error, translate('PlatformFoldersSaveError'))}
          </Alert>
        ) : null}

        <Form>
          <FormGroup>
            <FormLabel>{translate('EmuDeckFolder')}</FormLabel>

            <FormInputGroup
              type={inputTypes.TEXT}
              name="emuDeckFolder"
              value={emuDeckFolder}
              helpText={translate('PlatformFolderHelpText', {
                folder: platform.defaultEmuDeckFolder,
              })}
              onChange={handleInputChange}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('RomMFolder')}</FormLabel>

            <FormInputGroup
              type={inputTypes.TEXT}
              name="romMSlug"
              value={romMSlug}
              helpText={translate('PlatformFolderHelpText', {
                folder: platform.defaultRomMSlug,
              })}
              onChange={handleInputChange}
            />
          </FormGroup>
        </Form>
      </ModalBody>

      <ModalFooter>
        {isCustom ? (
          <Button
            kind={kinds.DANGER}
            isDisabled={isPending}
            onPress={handleResetPress}
          >
            {translate('ResetToDefault')}
          </Button>
        ) : null}

        <Button onPress={onModalClose}>{translate('Cancel')}</Button>

        <SpinnerButton
          kind={kinds.PRIMARY}
          isSpinning={isPending}
          onPress={handleSavePress}
        >
          {translate('Save')}
        </SpinnerButton>
      </ModalFooter>
    </ModalContent>
  );
}

interface EditPlatformFoldersModalProps
  extends EditPlatformFoldersModalContentProps {
  isOpen: boolean;
}

function EditPlatformFoldersModal({
  isOpen,
  ...otherProps
}: EditPlatformFoldersModalProps) {
  return (
    <Modal isOpen={isOpen} onModalClose={otherProps.onModalClose}>
      <EditPlatformFoldersModalContent {...otherProps} />
    </Modal>
  );
}

export default EditPlatformFoldersModal;
