import React, { useEffect } from 'react';
import { useDispatch, useSelector } from 'react-redux';
import AppState from 'App/State/AppState';
import Alert from 'Components/Alert';
import Button from 'Components/Link/Button';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { kinds } from 'Helpers/Props';
import { fetchMetadataSourceSchema } from 'Store/Actions/settingsActions';
import translate from 'Utilities/String/translate';
import AddMetadataSourceItem from './AddMetadataSourceItem';
import styles from './AddMetadataSourceModalContent.css';

interface AddMetadataSourceModalContentProps {
  onMetadataSourceSelect: () => void;
  onModalClose: () => void;
}

function AddMetadataSourceModalContent({
  onMetadataSourceSelect,
  onModalClose,
}: AddMetadataSourceModalContentProps) {
  const dispatch = useDispatch();

  const { isSchemaFetching, isSchemaPopulated, schemaError, schema } =
    useSelector((state: AppState) => state.settings.metadataSources);

  useEffect(() => {
    dispatch(fetchMetadataSourceSchema());
  }, [dispatch]);

  return (
    <ModalContent onModalClose={onModalClose}>
      <ModalHeader>{translate('AddMetadataSource')}</ModalHeader>

      <ModalBody>
        {isSchemaFetching ? <LoadingIndicator /> : null}

        {!isSchemaFetching && !!schemaError ? (
          <Alert kind={kinds.DANGER}>
            {translate('UnableToAddANewMetadataSourcePleaseTryAgain')}
          </Alert>
        ) : null}

        {isSchemaPopulated && !schemaError ? (
          <div className={styles.metadataSources}>
            {schema.map((metadataSource) => {
              return (
                <AddMetadataSourceItem
                  key={metadataSource.implementation}
                  implementation={metadataSource.implementation}
                  implementationName={metadataSource.implementationName}
                  infoLink={metadataSource.infoLink}
                  onMetadataSourceSelect={onMetadataSourceSelect}
                />
              );
            })}
          </div>
        ) : null}
      </ModalBody>

      <ModalFooter>
        <Button onPress={onModalClose}>{translate('Close')}</Button>
      </ModalFooter>
    </ModalContent>
  );
}

export default AddMetadataSourceModalContent;
