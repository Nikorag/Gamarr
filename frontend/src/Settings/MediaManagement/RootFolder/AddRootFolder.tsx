import React, { useCallback, useState } from 'react';
import { useDispatch, useSelector } from 'react-redux';
import Alert from 'Components/Alert';
import FileBrowserModal from 'Components/FileBrowser/FileBrowserModal';
import Icon from 'Components/Icon';
import Button from 'Components/Link/Button';
import { icons, kinds, sizes } from 'Helpers/Props';
import RootFolderLayoutModal, {
  RootFolderLayout,
} from 'RootFolder/RootFolderLayoutModal';
import { addRootFolder } from 'Store/Actions/rootFolderActions';
import createRootFoldersSelector from 'Store/Selectors/createRootFoldersSelector';
import translate from 'Utilities/String/translate';
import styles from './AddRootFolder.css';

function AddRootFolder() {
  const { isSaving, saveError } = useSelector(createRootFoldersSelector());

  const dispatch = useDispatch();

  const [isAddNewRootFolderModalOpen, setIsAddNewRootFolderModalOpen] =
    useState(false);

  // Set while this component's own add is the latest save, so edit errors elsewhere aren't shown here.
  const [isAdding, setIsAdding] = useState(false);

  // The chosen folder, while its layout is picked.
  const [newRootFolderPath, setNewRootFolderPath] = useState<string | null>(
    null
  );

  const onAddNewRootFolderPress = useCallback(() => {
    setIsAddNewRootFolderModalOpen(true);
  }, [setIsAddNewRootFolderModalOpen]);

  const onNewRootFolderSelect = useCallback(({ value }: { value: string }) => {
    setNewRootFolderPath(value);
  }, []);

  const onLayoutSave = useCallback(
    (layout: RootFolderLayout) => {
      setIsAdding(true);
      dispatch(addRootFolder({ path: newRootFolderPath, ...layout }));
    },
    [dispatch, newRootFolderPath]
  );

  const onLayoutModalClose = useCallback(() => {
    setNewRootFolderPath(null);
    setIsAdding(false);
  }, []);

  const onAddRootFolderModalClose = useCallback(() => {
    setIsAddNewRootFolderModalOpen(false);
  }, [setIsAddNewRootFolderModalOpen]);

  return (
    <>
      {!isSaving && saveError && isAdding && newRootFolderPath === null ? (
        <Alert kind={kinds.DANGER}>
          {translate('AddRootFolderError')}

          <ul>
            {Array.isArray(saveError.responseJSON) ? (
              saveError.responseJSON.map((e, index) => {
                return <li key={index}>{e.errorMessage}</li>;
              })
            ) : (
              <li>{JSON.stringify(saveError.responseJSON)}</li>
            )}
          </ul>
        </Alert>
      ) : null}

      <div className={styles.addRootFolderButtonContainer}>
        <Button
          kind={kinds.PRIMARY}
          size={sizes.LARGE}
          onPress={onAddNewRootFolderPress}
        >
          <Icon className={styles.importButtonIcon} name={icons.DRIVE} />
          {translate('AddRootFolder')}
        </Button>

        <FileBrowserModal
          isOpen={isAddNewRootFolderModalOpen}
          name="rootFolderPath"
          value=""
          onChange={onNewRootFolderSelect}
          onModalClose={onAddRootFolderModalClose}
        />

        <RootFolderLayoutModal
          isOpen={newRootFolderPath !== null}
          path={newRootFolderPath ?? ''}
          layout="emuDeck"
          isNew={true}
          onSave={onLayoutSave}
          onModalClose={onLayoutModalClose}
        />
      </div>
    </>
  );
}

export default AddRootFolder;
