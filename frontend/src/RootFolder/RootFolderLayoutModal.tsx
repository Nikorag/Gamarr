import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { useSelector } from 'react-redux';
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
import { usePlatforms } from 'Game/useGames';
import usePrevious from 'Helpers/Hooks/usePrevious';
import { inputTypes, kinds } from 'Helpers/Props';
import createRootFoldersSelector from 'Store/Selectors/createRootFoldersSelector';
import { InputChanged } from 'typings/inputs';
import { LibraryLayout } from 'typings/RootFolder';
import translate from 'Utilities/String/translate';
import {
  CUSTOM_PLATFORM_FOLDER_TOKENS,
  getLibraryLayoutOptions,
  getPlatformFolder,
  isValidCustomPlatformFolder,
} from './libraryLayout';
import styles from './RootFolderLayoutModal.css';

// Platforms shown in the preview: a cartridge system, a disc system and a handheld.
const PREVIEW_PLATFORM_IDS = ['snes', 'psx', 'gba'];

export interface RootFolderLayout {
  layout: LibraryLayout;
  customPlatformFolder?: string;
}

interface RootFolderLayoutModalContentProps {
  path: string;
  layout: LibraryLayout;
  customPlatformFolder?: string;
  isNew: boolean;
  onSave: (layout: RootFolderLayout) => void;
  onModalClose: () => void;
}

function RootFolderLayoutModalContent({
  path,
  layout: initialLayout,
  customPlatformFolder: initialCustomPlatformFolder,
  isNew,
  onSave,
  onModalClose,
}: RootFolderLayoutModalContentProps) {
  const { isSaving, saveError } = useSelector(createRootFoldersSelector());
  const { data: platforms = [] } = usePlatforms();
  const wasSaving = usePrevious(isSaving);

  const [layout, setLayout] = useState<LibraryLayout>(initialLayout);
  const [customPlatformFolder, setCustomPlatformFolder] = useState(
    initialCustomPlatformFolder ?? '{PlatformName}'
  );

  useEffect(() => {
    if (wasSaving && !isSaving && !saveError) {
      onModalClose();
    }
  }, [wasSaving, isSaving, saveError, onModalClose]);

  const handleLayoutChange = useCallback(
    ({ value }: InputChanged<LibraryLayout>) => {
      setLayout(value);
    },
    []
  );

  const handleCustomPlatformFolderChange = useCallback(
    ({ value }: InputChanged<string>) => {
      setCustomPlatformFolder(value);
    },
    []
  );

  const handleSavePress = useCallback(() => {
    onSave({
      layout,
      customPlatformFolder:
        layout === 'custom' ? customPlatformFolder : undefined,
    });
  }, [layout, customPlatformFolder, onSave]);

  const isTemplateInvalid =
    layout === 'custom' && !isValidCustomPlatformFolder(customPlatformFolder);

  const examples = useMemo(() => {
    if (isTemplateInvalid) {
      return [];
    }

    return PREVIEW_PLATFORM_IDS.map((id) =>
      platforms.find((platform) => platform.id === id)
    )
      .filter((platform) => platform !== undefined)
      .map((platform) => ({
        name: platform.name,
        folder: `${path.replace(/[/\\]+$/, '')}/${getPlatformFolder(
          layout,
          customPlatformFolder,
          platform
        )}`,
      }));
  }, [platforms, path, layout, customPlatformFolder, isTemplateInvalid]);

  const saveErrorMessages: string[] = useMemo(() => {
    if (!saveError) {
      return [];
    }

    const json = saveError.responseJSON;

    if (Array.isArray(json)) {
      return json.map(
        (failure: { errorMessage: string }) => failure.errorMessage
      );
    }

    return [json?.message ?? translate('UnknownError')];
  }, [saveError]);

  return (
    <ModalContent onModalClose={onModalClose}>
      <ModalHeader>
        {isNew ? translate('AddRootFolder') : translate('EditRootFolder')}
      </ModalHeader>

      <ModalBody>
        {saveErrorMessages.length ? (
          <Alert kind={kinds.DANGER}>
            <ul>
              {saveErrorMessages.map((message) => (
                <li key={message}>{message}</li>
              ))}
            </ul>
          </Alert>
        ) : null}

        <Form>
          <FormGroup>
            <FormLabel>{translate('Path')}</FormLabel>
            <div className={styles.path}>{path}</div>
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('LibraryLayout')}</FormLabel>
            <FormInputGroup
              type={inputTypes.SELECT}
              name="layout"
              value={layout}
              values={getLibraryLayoutOptions()}
              helpText={translate('LibraryLayoutHelpText')}
              onChange={handleLayoutChange}
            />
          </FormGroup>

          {layout === 'custom' ? (
            <FormGroup>
              <FormLabel>{translate('CustomPlatformFolder')}</FormLabel>
              <FormInputGroup
                type={inputTypes.TEXT}
                name="customPlatformFolder"
                value={customPlatformFolder}
                helpText={translate('CustomPlatformFolderHelpText', {
                  tokens: CUSTOM_PLATFORM_FOLDER_TOKENS.join(' '),
                })}
                helpTextWarning={
                  isTemplateInvalid
                    ? translate('CustomPlatformFolderInvalid')
                    : undefined
                }
                onChange={handleCustomPlatformFolderChange}
              />
            </FormGroup>
          ) : null}

          {examples.length ? (
            <FormGroup>
              <FormLabel>{translate('Example')}</FormLabel>
              <div className={styles.examples}>
                {examples.map((example) => (
                  <div key={example.name} className={styles.example}>
                    <span className={styles.platform}>{example.name}</span>
                    <span className={styles.folder}>{example.folder}</span>
                  </div>
                ))}
              </div>
            </FormGroup>
          ) : null}
        </Form>

        {isNew ? null : (
          <Alert kind={kinds.INFO}>
            {translate('LibraryLayoutChangeInfo')}
          </Alert>
        )}
      </ModalBody>

      <ModalFooter>
        <Button onPress={onModalClose}>{translate('Cancel')}</Button>
        <SpinnerButton
          kind={kinds.PRIMARY}
          isSpinning={isSaving}
          onPress={handleSavePress}
        >
          {isNew ? translate('Add') : translate('Save')}
        </SpinnerButton>
      </ModalFooter>
    </ModalContent>
  );
}

interface RootFolderLayoutModalProps extends RootFolderLayoutModalContentProps {
  isOpen: boolean;
}

function RootFolderLayoutModal({
  isOpen,
  onModalClose,
  ...otherProps
}: RootFolderLayoutModalProps) {
  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <RootFolderLayoutModalContent
        {...otherProps}
        onModalClose={onModalClose}
      />
    </Modal>
  );
}

export default RootFolderLayoutModal;
