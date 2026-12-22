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
import { PlatformRelease } from 'Game/Game';
import { getRegionOptions, getVariantMonitoringOptions } from 'Game/regions';
import { useUpdatePlatformRelease } from 'Game/useGames';
import { inputTypes, kinds } from 'Helpers/Props';
import { InputChanged } from 'typings/inputs';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';

interface EditPlatformReleaseModalContentProps {
  release: PlatformRelease;
  gameTitle: string;
  onModalClose: () => void;
}

function EditPlatformReleaseModalContent({
  release,
  gameTitle,
  onModalClose,
}: EditPlatformReleaseModalContentProps) {
  const [values, setValues] = useState<PlatformRelease>(release);
  const { isPending, error, mutate: save } = useUpdatePlatformRelease();

  const handleChange = useCallback(
    // eslint-disable-next-line @typescript-eslint/no-explicit-any
    ({ name, value }: InputChanged<any>) => {
      setValues((current) => ({ ...current, [name]: value }));
    },
    []
  );

  const handleSavePress = useCallback(() => {
    save(values, { onSuccess: onModalClose });
  }, [save, values, onModalClose]);

  return (
    <ModalContent onModalClose={onModalClose}>
      <ModalHeader>
        {translate('EditPlatformReleaseTitle', {
          title: gameTitle,
          platform: release.platformName,
        })}
      </ModalHeader>

      <ModalBody>
        {error ? (
          <Alert kind={kinds.DANGER}>{getErrorMessage(error)}</Alert>
        ) : null}

        <Form>
          <FormGroup>
            <FormLabel>{translate('Monitored')}</FormLabel>
            <FormInputGroup
              type={inputTypes.CHECK}
              name="monitored"
              value={values.monitored}
              onChange={handleChange}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('MonitorUpdates')}</FormLabel>
            <FormInputGroup
              type={inputTypes.CHECK}
              name="monitorUpdates"
              value={values.monitorUpdates}
              helpText={translate('MonitorUpdatesHelpText')}
              onChange={handleChange}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('Edition')}</FormLabel>
            <FormInputGroup
              type={inputTypes.TEXT}
              name="edition"
              value={values.edition ?? ''}
              helpText={translate('EditionHelpText')}
              onChange={handleChange}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('PreferredRegions')}</FormLabel>
            <FormInputGroup
              type={inputTypes.SELECT}
              name="preferredRegions"
              value={values.preferredRegions}
              values={getRegionOptions()}
              helpText={translate('PreferredRegionsHelpText')}
              onChange={handleChange}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('VariantMonitoring')}</FormLabel>
            <FormInputGroup
              type={inputTypes.SELECT}
              name="variantMonitoring"
              value={values.variantMonitoring}
              values={getVariantMonitoringOptions()}
              helpText={translate('VariantMonitoringHelpText')}
              onChange={handleChange}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('QualityProfile')}</FormLabel>
            <FormInputGroup
              type={inputTypes.QUALITY_PROFILE_SELECT}
              name="qualityProfileId"
              value={values.qualityProfileId}
              onChange={handleChange}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('RootFolder')}</FormLabel>
            <FormInputGroup
              type={inputTypes.ROOT_FOLDER_SELECT}
              name="rootFolderPath"
              value={values.rootFolderPath}
              onChange={handleChange}
            />
          </FormGroup>

          <FormGroup>
            <FormLabel>{translate('Tags')}</FormLabel>
            <FormInputGroup
              type={inputTypes.TAG}
              name="tags"
              value={values.tags}
              onChange={handleChange}
            />
          </FormGroup>
        </Form>
      </ModalBody>

      <ModalFooter>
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

interface EditPlatformReleaseModalProps
  extends EditPlatformReleaseModalContentProps {
  isOpen: boolean;
}

function EditPlatformReleaseModal({
  isOpen,
  onModalClose,
  ...otherProps
}: EditPlatformReleaseModalProps) {
  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <EditPlatformReleaseModalContent
        {...otherProps}
        onModalClose={onModalClose}
      />
    </Modal>
  );
}

export default EditPlatformReleaseModal;
