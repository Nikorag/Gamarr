import { useQueryClient } from '@tanstack/react-query';
import React, {
  ChangeEvent,
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import { useDispatch, useSelector } from 'react-redux';
import * as commandNames from 'Commands/commandNames';
import useOnCommandFinished from 'Commands/useOnCommandFinished';
import Alert from 'Components/Alert';
import FieldSet from 'Components/FieldSet';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import SpinnerButton from 'Components/Link/SpinnerButton';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import { usePlatforms } from 'Game/useGames';
import { inputTypes, kinds } from 'Helpers/Props';
import SettingsToolbar from 'Settings/SettingsToolbar';
import { executeCommand } from 'Store/Actions/commandActions';
import createCommandExecutingSelector from 'Store/Selectors/createCommandExecutingSelector';
import { InputChanged } from 'typings/inputs';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import DatRow from './DatRow';
import {
  Dat,
  DATS_KEY,
  useDatConfig,
  useDats,
  useDeleteDat,
  useSaveDatConfig,
  useSetDatPlatform,
  useUploadDats,
} from './useDats';
import styles from './DatSettings.css';

const columns: Column[] = [
  { name: 'name', label: () => translate('Name'), isVisible: true },
  { name: 'platform', label: () => translate('Platform'), isVisible: true },
  { name: 'contents', label: () => translate('DatContents'), isVisible: true },
  { name: 'source', label: () => translate('DatAddedFrom'), isVisible: true },
  { name: 'actions', label: '', isVisible: true },
];

function DatSettings() {
  const dispatch = useDispatch();
  const queryClient = useQueryClient();
  const fileInput = useRef<HTMLInputElement>(null);

  const { data: dats = [], isFetching, error } = useDats();
  const { data: config } = useDatConfig();
  const { data: platforms = [] } = usePlatforms();
  const saveConfig = useSaveDatConfig();
  const upload = useUploadDats();
  const setPlatform = useSetDatPlatform();
  const deleteDat = useDeleteDat();

  const [datFolder, setDatFolder] = useState('');
  const [datToDelete, setDatToDelete] = useState<Dat | undefined>(undefined);

  useEffect(() => {
    setDatFolder(config?.datFolder ?? '');
  }, [config]);

  const isRefreshing = useSelector(
    createCommandExecutingSelector(commandNames.REFRESH_DAT_FOLDER)
  );

  const refresh = useCallback(() => {
    queryClient.invalidateQueries({ queryKey: [DATS_KEY] });
  }, [queryClient]);

  useOnCommandFinished(isRefreshing, refresh);

  const platformOptions = useMemo(
    () => [
      { key: '', value: translate('DatChoosePlatform') },
      ...platforms
        .map((p) => ({ key: p.id, value: p.name }))
        .sort((a, b) => a.value.localeCompare(b.value)),
    ],
    [platforms]
  );

  const handleFolderChange = useCallback(
    ({ value }: InputChanged<string>) => setDatFolder(value),
    []
  );

  const handleSaveFolderPress = useCallback(() => {
    saveConfig.mutate({ datFolder });
  }, [datFolder, saveConfig]);

  const handleRefreshPress = useCallback(() => {
    dispatch(executeCommand({ name: commandNames.REFRESH_DAT_FOLDER }));
  }, [dispatch]);

  const handleChooseFilesPress = useCallback(() => {
    fileInput.current?.click();
  }, []);

  const handleFilesChosen = useCallback(
    (event: ChangeEvent<HTMLInputElement>) => {
      const files = Array.from(event.target.files ?? []);

      // Lets the same file be chosen again after a failed upload.
      event.target.value = '';

      if (files.length) {
        upload.mutate(files);
      }
    },
    [upload]
  );

  const handlePlatformChange = useCallback(
    (dat: Dat, platformId?: string) => setPlatform.mutate({ dat, platformId }),
    [setPlatform]
  );

  const handleDeletePress = useCallback((dat: Dat) => setDatToDelete(dat), []);

  const handleDeleteCancel = useCallback(() => setDatToDelete(undefined), []);

  const handleDeleteConfirm = useCallback(() => {
    if (datToDelete) {
      deleteDat.mutate(datToDelete.id);
    }

    setDatToDelete(undefined);
  }, [datToDelete, deleteDat]);

  const isFolderChanged = datFolder !== (config?.datFolder ?? '');
  const mutationError = upload.error ?? setPlatform.error ?? saveConfig.error;

  return (
    <PageContent title={translate('DatFiles')}>
      <SettingsToolbar showSave={false} />

      <PageContentBody>
        <Alert kind={kinds.INFO}>{translate('DatFilesInfo')}</Alert>

        <FieldSet legend={translate('DatFolder')}>
          <FormGroup>
            <FormLabel>{translate('DatFolder')}</FormLabel>

            <FormInputGroup
              type={inputTypes.PATH}
              name="datFolder"
              value={datFolder}
              helpText={translate('DatFolderHelpText')}
              includeFiles={false}
              onChange={handleFolderChange}
            />
          </FormGroup>

          <div className={styles.buttons}>
            <SpinnerButton
              kind={kinds.PRIMARY}
              isSpinning={saveConfig.isPending}
              isDisabled={!isFolderChanged}
              onPress={handleSaveFolderPress}
            >
              {translate('Save')}
            </SpinnerButton>

            <SpinnerButton
              isSpinning={isRefreshing}
              isDisabled={!config?.datFolder || isFolderChanged}
              onPress={handleRefreshPress}
            >
              {translate('DatReadFolderNow')}
            </SpinnerButton>
          </div>
        </FieldSet>

        <FieldSet legend={translate('DatFiles')}>
          <div className={styles.buttons}>
            <SpinnerButton
              kind={kinds.PRIMARY}
              isSpinning={upload.isPending}
              onPress={handleChooseFilesPress}
            >
              {translate('DatUpload')}
            </SpinnerButton>

            <input
              ref={fileInput}
              className={styles.fileInput}
              type="file"
              accept=".dat,.xml,.zip"
              multiple={true}
              onChange={handleFilesChosen}
            />
          </div>

          {mutationError ? (
            <Alert kind={kinds.DANGER}>
              {getErrorMessage(mutationError, translate('DatSaveFailed'))}
            </Alert>
          ) : null}

          {upload.isSuccess && upload.data ? (
            <Alert kind={kinds.SUCCESS}>
              {translate('DatUploaded', { count: upload.data.length })}
            </Alert>
          ) : null}

          {isFetching && !dats.length ? <LoadingIndicator /> : null}

          {error ? (
            <Alert kind={kinds.DANGER}>
              {getErrorMessage(error, translate('DatLoadFailed'))}
            </Alert>
          ) : null}

          {!isFetching && !error && !dats.length ? (
            <Alert kind={kinds.INFO}>{translate('DatNone')}</Alert>
          ) : null}

          {dats.length ? (
            <Table columns={columns}>
              <TableBody>
                {dats.map((dat) => (
                  <DatRow
                    key={dat.id}
                    dat={dat}
                    platformOptions={platformOptions}
                    onPlatformChange={handlePlatformChange}
                    onDeletePress={handleDeletePress}
                  />
                ))}
              </TableBody>
            </Table>
          ) : null}
        </FieldSet>

        {datToDelete ? (
          <ConfirmModal
            isOpen={true}
            kind={kinds.DANGER}
            title={translate('DatDelete')}
            message={translate('DatDeleteMessage', { name: datToDelete.name })}
            confirmLabel={translate('Delete')}
            onConfirm={handleDeleteConfirm}
            onCancel={handleDeleteCancel}
          />
        ) : null}
      </PageContentBody>
    </PageContent>
  );
}

export default DatSettings;
