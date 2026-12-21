import React, { useCallback, useEffect, useState } from 'react';
import { useDispatch, useSelector } from 'react-redux';
import { MetadataSourceAppState } from 'App/State/SettingsAppState';
import Card from 'Components/Card';
import FieldSet from 'Components/FieldSet';
import Icon from 'Components/Icon';
import PageSectionContent from 'Components/Page/PageSectionContent';
import { icons } from 'Helpers/Props';
import { fetchMetadataSources } from 'Store/Actions/settingsActions';
import createSortedSectionSelector from 'Store/Selectors/createSortedSectionSelector';
import MetadataSourceModel from 'typings/MetadataSource';
import translate from 'Utilities/String/translate';
import AddMetadataSourceModal from './AddMetadataSourceModal';
import EditMetadataSourceModal from './EditMetadataSourceModal';
import MetadataSource from './MetadataSource';
import styles from './MetadataSources.css';

// Sources are tried in priority order (lower first), so show them that way
function sortByPriority(a: MetadataSourceModel, b: MetadataSourceModel) {
  return a.priority - b.priority || a.name.localeCompare(b.name);
}

function MetadataSources() {
  const dispatch = useDispatch();

  const { isFetching, isPopulated, items, error } = useSelector(
    createSortedSectionSelector<MetadataSourceModel, MetadataSourceAppState>(
      'settings.metadataSources',
      sortByPriority
    )
  );

  const [isAddMetadataSourceModalOpen, setIsAddMetadataSourceModalOpen] =
    useState(false);
  const [isEditMetadataSourceModalOpen, setIsEditMetadataSourceModalOpen] =
    useState(false);

  const handleAddMetadataSourcePress = useCallback(() => {
    setIsAddMetadataSourceModalOpen(true);
  }, []);

  const handleMetadataSourceSelect = useCallback(() => {
    setIsAddMetadataSourceModalOpen(false);
    setIsEditMetadataSourceModalOpen(true);
  }, []);

  const handleAddMetadataSourceModalClose = useCallback(() => {
    setIsAddMetadataSourceModalOpen(false);
  }, []);

  const handleEditMetadataSourceModalClose = useCallback(() => {
    setIsEditMetadataSourceModalOpen(false);
  }, []);

  useEffect(() => {
    dispatch(fetchMetadataSources());
  }, [dispatch]);

  return (
    <FieldSet legend={translate('MetadataSources')}>
      <PageSectionContent
        errorMessage={translate('MetadataSourcesLoadError')}
        error={error}
        isFetching={isFetching}
        isPopulated={isPopulated}
      >
        <div className={styles.metadataSources}>
          {items.map((item) => {
            return <MetadataSource key={item.id} {...item} />;
          })}

          <Card
            className={styles.addMetadataSource}
            onPress={handleAddMetadataSourcePress}
          >
            <div className={styles.center}>
              <Icon name={icons.ADD} size={45} />
            </div>
          </Card>
        </div>

        <AddMetadataSourceModal
          isOpen={isAddMetadataSourceModalOpen}
          onMetadataSourceSelect={handleMetadataSourceSelect}
          onModalClose={handleAddMetadataSourceModalClose}
        />

        <EditMetadataSourceModal
          isOpen={isEditMetadataSourceModalOpen}
          onModalClose={handleEditMetadataSourceModalClose}
        />
      </PageSectionContent>
    </FieldSet>
  );
}

export default MetadataSources;
