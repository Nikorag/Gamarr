import React, { useCallback, useEffect } from 'react';
import { useDispatch, useSelector } from 'react-redux';
import Alert from 'Components/Alert';
import FieldSet from 'Components/FieldSet';
import Form from 'Components/Form/Form';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import useShowAdvancedSettings from 'Helpers/Hooks/useShowAdvancedSettings';
import { inputTypes, kinds, sizes } from 'Helpers/Props';
import RootFolders from 'RootFolder/RootFolders';
import SettingsToolbar from 'Settings/SettingsToolbar';
import { clearPendingChanges } from 'Store/Actions/baseActions';
import {
  fetchMediaManagementSettings,
  saveMediaManagementSettings,
  setMediaManagementSettingsValue,
} from 'Store/Actions/settingsActions';
import createSettingsSectionSelector from 'Store/Selectors/createSettingsSectionSelector';
import useIsWindows from 'System/useIsWindows';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';
import PlatformFolders from './PlatformFolders/PlatformFolders';
import AddRootFolder from './RootFolder/AddRootFolder';
import VirusScanSettings from './VirusScan/VirusScanSettings';

const SECTION = 'mediaManagement';

const archiveHandlingOptions = [
  {
    key: 'auto',
    get value() {
      return translate('ArchiveHandlingAuto');
    },
  },
  {
    key: 'alwaysExtract',
    get value() {
      return translate('ArchiveHandlingAlwaysExtract');
    },
  },
  {
    key: 'neverExtract',
    get value() {
      return translate('ArchiveHandlingNeverExtract');
    },
  },
];

const downloadPropersAndRepacksOptions = [
  {
    key: 'preferAndUpgrade',
    get value() {
      return translate('PreferAndUpgrade');
    },
  },
  {
    key: 'doNotUpgrade',
    get value() {
      return translate('DoNotUpgradeAutomatically');
    },
  },
  {
    key: 'doNotPrefer',
    get value() {
      return translate('DoNotPrefer');
    },
  },
];

function MediaManagement() {
  const dispatch = useDispatch();
  const showAdvancedSettings = useShowAdvancedSettings();
  const isWindows = useIsWindows();
  const {
    isFetching,
    isPopulated,
    isSaving,
    error,
    settings,
    hasSettings,
    hasPendingChanges,
    validationErrors,
    validationWarnings,
  } = useSelector(createSettingsSectionSelector(SECTION));

  const handleSavePress = useCallback(() => {
    dispatch(saveMediaManagementSettings());
  }, [dispatch]);

  const handleInputChange = useCallback(
    (change: InputChanged) => {
      // @ts-expect-error - actions are not typed
      dispatch(setMediaManagementSettingsValue(change));
    },
    [dispatch]
  );

  useEffect(() => {
    dispatch(fetchMediaManagementSettings());

    return () => {
      dispatch(clearPendingChanges({ section: `settings.${SECTION}` }));
    };
  }, [dispatch]);

  return (
    <PageContent title={translate('MediaManagementSettings')}>
      <SettingsToolbar
        isSaving={isSaving}
        hasPendingChanges={hasPendingChanges}
        onSavePress={handleSavePress}
      />

      <PageContentBody>
        {isFetching ? (
          <FieldSet legend={translate('MediaManagementSettings')}>
            <LoadingIndicator />
          </FieldSet>
        ) : null}

        {!isFetching && error ? (
          <FieldSet legend={translate('MediaManagementSettings')}>
            <Alert kind={kinds.DANGER}>
              {translate('MediaManagementSettingsLoadError')}
            </Alert>
          </FieldSet>
        ) : null}

        {hasSettings && isPopulated && !error ? (
          <Form
            id="mediaManagementSettings"
            validationErrors={validationErrors}
            validationWarnings={validationWarnings}
          >
            <FieldSet legend={translate('Importing')}>
              <FormGroup size={sizes.MEDIUM}>
                <FormLabel>{translate('ArchiveHandling')}</FormLabel>

                <FormInputGroup
                  type={inputTypes.SELECT}
                  name="archiveHandling"
                  helpTexts={[
                    translate('ArchiveHandlingHelpText'),
                    translate('ArchiveHandlingHelpTextSafety'),
                  ]}
                  values={archiveHandlingOptions}
                  onChange={handleInputChange}
                  {...settings.archiveHandling}
                />
              </FormGroup>

              <FormGroup
                advancedSettings={showAdvancedSettings}
                isAdvanced={true}
                size={sizes.MEDIUM}
              >
                <FormLabel>{translate('SkipFreeSpaceCheck')}</FormLabel>

                <FormInputGroup
                  type={inputTypes.CHECK}
                  name="skipFreeSpaceCheckWhenImporting"
                  helpText={translate('SkipFreeSpaceCheckHelpText')}
                  onChange={handleInputChange}
                  {...settings.skipFreeSpaceCheckWhenImporting}
                />
              </FormGroup>

              <FormGroup
                advancedSettings={showAdvancedSettings}
                isAdvanced={true}
                size={sizes.MEDIUM}
              >
                <FormLabel>{translate('MinimumFreeSpace')}</FormLabel>

                <FormInputGroup
                  type={inputTypes.NUMBER}
                  unit="MB"
                  name="minimumFreeSpaceWhenImporting"
                  helpText={translate('MinimumFreeSpaceHelpText')}
                  onChange={handleInputChange}
                  {...settings.minimumFreeSpaceWhenImporting}
                />
              </FormGroup>

              <FormGroup
                advancedSettings={showAdvancedSettings}
                isAdvanced={true}
                size={sizes.MEDIUM}
              >
                <FormLabel>{translate('UseHardlinksInsteadOfCopy')}</FormLabel>

                <FormInputGroup
                  type={inputTypes.CHECK}
                  name="copyUsingHardlinks"
                  helpText={translate('CopyUsingHardlinksGameHelpText')}
                  helpTextWarning={translate(
                    'CopyUsingHardlinksHelpTextWarning'
                  )}
                  onChange={handleInputChange}
                  {...settings.copyUsingHardlinks}
                />
              </FormGroup>

              <FormGroup size={sizes.MEDIUM}>
                <FormLabel>{translate('UpdatesToKeep')}</FormLabel>

                <FormInputGroup
                  type={inputTypes.NUMBER}
                  name="updatesToKeep"
                  helpText={translate('UpdatesToKeepHelpText')}
                  min={0}
                  onChange={handleInputChange}
                  {...settings.updatesToKeep}
                />
              </FormGroup>
            </FieldSet>

            <VirusScanSettings
              settings={settings}
              onInputChange={handleInputChange}
            />

            {showAdvancedSettings ? (
              <FieldSet legend={translate('FileManagement')}>
                <FormGroup
                  advancedSettings={showAdvancedSettings}
                  isAdvanced={true}
                  size={sizes.MEDIUM}
                >
                  <FormLabel>
                    {translate('DownloadPropersAndRepacks')}
                  </FormLabel>

                  <FormInputGroup
                    type={inputTypes.SELECT}
                    name="downloadPropersAndRepacks"
                    helpTexts={[
                      translate('DownloadPropersAndRepacksHelpText'),
                      translate(
                        'DownloadPropersAndRepacksHelpTextCustomFormat'
                      ),
                    ]}
                    helpTextWarning={
                      settings.downloadPropersAndRepacks.value === 'doNotPrefer'
                        ? translate('DownloadPropersAndRepacksHelpTextWarning')
                        : undefined
                    }
                    values={downloadPropersAndRepacksOptions}
                    onChange={handleInputChange}
                    {...settings.downloadPropersAndRepacks}
                  />
                </FormGroup>

                <FormGroup
                  advancedSettings={showAdvancedSettings}
                  isAdvanced={true}
                >
                  <FormLabel>{translate('RecyclingBin')}</FormLabel>

                  <FormInputGroup
                    type={inputTypes.PATH}
                    name="recycleBin"
                    helpText={translate('RecyclingBinHelpText')}
                    includeFiles={false}
                    onChange={handleInputChange}
                    {...settings.recycleBin}
                  />
                </FormGroup>

                <FormGroup
                  advancedSettings={showAdvancedSettings}
                  isAdvanced={true}
                >
                  <FormLabel>{translate('RecyclingBinCleanup')}</FormLabel>

                  <FormInputGroup
                    type={inputTypes.NUMBER}
                    name="recycleBinCleanupDays"
                    helpText={translate('RecyclingBinCleanupHelpText')}
                    helpTextWarning={translate(
                      'RecyclingBinCleanupHelpTextWarning'
                    )}
                    min={0}
                    onChange={handleInputChange}
                    {...settings.recycleBinCleanupDays}
                  />
                </FormGroup>
              </FieldSet>
            ) : null}

            {showAdvancedSettings && !isWindows ? (
              <FieldSet legend={translate('Permissions')}>
                <FormGroup
                  advancedSettings={showAdvancedSettings}
                  isAdvanced={true}
                  size={sizes.MEDIUM}
                >
                  <FormLabel>{translate('SetPermissions')}</FormLabel>

                  <FormInputGroup
                    type={inputTypes.CHECK}
                    name="setPermissionsLinux"
                    helpText={translate('SetPermissionsLinuxHelpText')}
                    helpTextWarning={translate(
                      'SetPermissionsLinuxHelpTextWarning'
                    )}
                    onChange={handleInputChange}
                    {...settings.setPermissionsLinux}
                  />
                </FormGroup>

                <FormGroup
                  advancedSettings={showAdvancedSettings}
                  isAdvanced={true}
                >
                  <FormLabel>{translate('ChmodFolder')}</FormLabel>

                  <FormInputGroup
                    type={inputTypes.UMASK}
                    name="chmodFolder"
                    helpText={translate('ChmodFolderHelpText')}
                    helpTextWarning={translate('ChmodFolderHelpTextWarning')}
                    onChange={handleInputChange}
                    {...settings.chmodFolder}
                  />
                </FormGroup>

                <FormGroup
                  advancedSettings={showAdvancedSettings}
                  isAdvanced={true}
                >
                  <FormLabel>{translate('ChownGroup')}</FormLabel>

                  <FormInputGroup
                    type={inputTypes.TEXT}
                    name="chownGroup"
                    helpText={translate('ChownGroupHelpText')}
                    helpTextWarning={translate('ChownGroupHelpTextWarning')}
                    onChange={handleInputChange}
                    {...settings.chownGroup}
                  />
                </FormGroup>
              </FieldSet>
            ) : null}
          </Form>
        ) : null}

        <FieldSet legend={translate('RootFolders')}>
          <RootFolders />
          <AddRootFolder />
        </FieldSet>

        <FieldSet legend={translate('PlatformFolders')}>
          <PlatformFolders />
        </FieldSet>
      </PageContentBody>
    </PageContent>
  );
}

export default MediaManagement;
