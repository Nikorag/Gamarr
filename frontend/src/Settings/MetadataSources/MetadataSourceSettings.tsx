import React, { useCallback } from 'react';
import { useDispatch, useSelector } from 'react-redux';
import AppState from 'App/State/AppState';
import Alert from 'Components/Alert';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import PageToolbarSeparator from 'Components/Page/Toolbar/PageToolbarSeparator';
import { icons, kinds } from 'Helpers/Props';
import SettingsToolbar from 'Settings/SettingsToolbar';
import { testAllMetadataSources } from 'Store/Actions/settingsActions';
import translate from 'Utilities/String/translate';
import MetadataSources from './MetadataSources/MetadataSources';

function MetadataSourceSettings() {
  const dispatch = useDispatch();
  const isTestingAll = useSelector(
    (state: AppState) => state.settings.metadataSources.isTestingAll
  );

  const handleTestAllMetadataSourcesPress = useCallback(() => {
    dispatch(testAllMetadataSources());
  }, [dispatch]);

  return (
    <PageContent title={translate('MetadataSourceSettings')}>
      <SettingsToolbar
        showSave={false}
        additionalButtons={
          <>
            <PageToolbarSeparator />

            <PageToolbarButton
              label={translate('TestAllMetadataSources')}
              iconName={icons.TEST}
              isSpinning={isTestingAll}
              onPress={handleTestAllMetadataSourcesPress}
            />
          </>
        }
      />

      <PageContentBody>
        <Alert kind={kinds.INFO}>{translate('MetadataSourcesInfo')}</Alert>

        <MetadataSources />
      </PageContentBody>
    </PageContent>
  );
}

export default MetadataSourceSettings;
