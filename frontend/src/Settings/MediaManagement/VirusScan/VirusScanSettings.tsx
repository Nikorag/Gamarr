import React, { useCallback, useState } from 'react';
import Alert from 'Components/Alert';
import FieldSet from 'Components/FieldSet';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import SpinnerButton from 'Components/Link/SpinnerButton';
import { inputTypes, kinds, sizes } from 'Helpers/Props';
import { InputChanged } from 'typings/inputs';
import { PendingSection } from 'typings/pending';
import MediaManagement from 'typings/Settings/MediaManagement';
import fetchJson, { ApiError, urlBase } from 'Utilities/Fetch/fetchJson';
import translate from 'Utilities/String/translate';
import styles from './VirusScanSettings.css';

const methodOptions = [
  {
    key: 'stream',
    get value() {
      return translate('VirusScanMethodStream');
    },
  },
  {
    key: 'path',
    get value() {
      return translate('VirusScanMethodPath');
    },
  },
];

const failureActionOptions = [
  {
    key: 'hold',
    get value() {
      return translate('VirusScanFailureActionHold');
    },
  },
  {
    key: 'importAnyway',
    get value() {
      return translate('VirusScanFailureActionImportAnyway');
    },
  },
];

interface TestResult {
  isValid: boolean;
  message: string;
}

interface VirusScanSettingsProps {
  settings: PendingSection<MediaManagement>;
  onInputChange: (change: InputChanged) => void;
}

function VirusScanSettings({
  settings,
  onInputChange,
}: VirusScanSettingsProps) {
  const [isTesting, setIsTesting] = useState(false);
  const [testResult, setTestResult] = useState<TestResult | null>(null);

  const enabled = settings.virusScanEnabled.value;

  // Tests the values in the form, saved or not.
  const handleTestPress = useCallback(async () => {
    setIsTesting(true);
    setTestResult(null);

    try {
      const result = await fetchJson<TestResult, object>({
        path: `${urlBase}/api/v3/config/mediamanagement/virusscan/test`,
        method: 'POST',
        headers: { 'X-Api-Key': window.Sonarr.apiKey },
        body: {
          virusScanHost: settings.virusScanHost.value,
          virusScanPort: settings.virusScanPort.value,
          virusScanMethod: settings.virusScanMethod.value,
        },
      });

      setTestResult(result);
    } catch (e) {
      const body = e instanceof ApiError ? e.statusBody : undefined;

      setTestResult({
        isValid: false,
        message: body?.message ?? translate('VirusScanTestFailed'),
      });
    } finally {
      setIsTesting(false);
    }
  }, [settings]);

  return (
    <FieldSet legend={translate('VirusScanning')}>
      <Alert kind={kinds.INFO}>{translate('VirusScanningInfo')}</Alert>

      <FormGroup size={sizes.MEDIUM}>
        <FormLabel>{translate('VirusScanEnabled')}</FormLabel>

        <FormInputGroup
          type={inputTypes.CHECK}
          name="virusScanEnabled"
          helpText={translate('VirusScanEnabledHelpText')}
          onChange={onInputChange}
          {...settings.virusScanEnabled}
        />
      </FormGroup>

      {enabled ? (
        <>
          <FormGroup size={sizes.MEDIUM}>
            <FormLabel>{translate('Host')}</FormLabel>

            <FormInputGroup
              type={inputTypes.TEXT}
              name="virusScanHost"
              helpText={translate('VirusScanHostHelpText')}
              onChange={onInputChange}
              {...settings.virusScanHost}
            />
          </FormGroup>

          <FormGroup size={sizes.MEDIUM}>
            <FormLabel>{translate('Port')}</FormLabel>

            <FormInputGroup
              type={inputTypes.NUMBER}
              name="virusScanPort"
              min={1}
              max={65535}
              onChange={onInputChange}
              {...settings.virusScanPort}
            />
          </FormGroup>

          <FormGroup size={sizes.MEDIUM}>
            <FormLabel>{translate('VirusScanMethod')}</FormLabel>

            <FormInputGroup
              type={inputTypes.SELECT}
              name="virusScanMethod"
              values={methodOptions}
              helpTexts={[
                translate('VirusScanMethodStreamHelpText'),
                translate('VirusScanMethodPathHelpText'),
              ]}
              onChange={onInputChange}
              {...settings.virusScanMethod}
            />
          </FormGroup>

          <FormGroup size={sizes.MEDIUM}>
            <FormLabel>{translate('VirusScanFailureAction')}</FormLabel>

            <FormInputGroup
              type={inputTypes.SELECT}
              name="virusScanFailureAction"
              values={failureActionOptions}
              helpText={translate('VirusScanFailureActionHelpText')}
              onChange={onInputChange}
              {...settings.virusScanFailureAction}
            />
          </FormGroup>

          <div className={styles.test}>
            <SpinnerButton isSpinning={isTesting} onPress={handleTestPress}>
              {translate('Test')}
            </SpinnerButton>

            {testResult ? (
              <div className={styles.result}>
                <Alert kind={testResult.isValid ? kinds.SUCCESS : kinds.DANGER}>
                  {testResult.message}
                </Alert>
              </div>
            ) : null}
          </div>
        </>
      ) : null}
    </FieldSet>
  );
}

export default VirusScanSettings;
