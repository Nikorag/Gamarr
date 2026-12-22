import React, { useCallback } from 'react';
import Form from 'Components/Form/Form';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import Button from 'Components/Link/Button';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { inputTypes } from 'Helpers/Props';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';
import { GamePosterOptions } from '../../useGameIndexOptions';

const posterSizeOptions = [
  {
    key: 'small',
    get value() {
      return translate('Small');
    },
  },
  {
    key: 'medium',
    get value() {
      return translate('Medium');
    },
  },
  {
    key: 'large',
    get value() {
      return translate('Large');
    },
  },
];

// Sonarr's Poster Options, with a row for the game's platforms in place of
// the series' network.
const checkOptions: {
  name: keyof Omit<GamePosterOptions, 'size'>;
  label: string;
  helpText: string;
}[] = [
  {
    name: 'detailedProgressBar',
    label: 'DetailedProgressBar',
    helpText: 'DetailedProgressBarHelpText',
  },
  { name: 'showTitle', label: 'ShowTitle', helpText: 'ShowGameTitleHelpText' },
  {
    name: 'showMonitored',
    label: 'ShowMonitored',
    helpText: 'ShowMonitoredHelpText',
  },
  {
    name: 'showQualityProfile',
    label: 'ShowQualityProfile',
    helpText: 'ShowQualityProfileHelpText',
  },
  {
    name: 'showPlatforms',
    label: 'ShowPlatforms',
    helpText: 'ShowPlatformsHelpText',
  },
  { name: 'showTags', label: 'ShowTags', helpText: 'ShowTagsHelpText' },
];

interface GameIndexPosterOptionsModalProps {
  isOpen: boolean;
  posterOptions: GamePosterOptions;
  onPosterOptionChange: (change: Partial<GamePosterOptions>) => void;
  onModalClose: () => void;
}

function GameIndexPosterOptionsModal({
  isOpen,
  posterOptions,
  onPosterOptionChange,
  onModalClose,
}: GameIndexPosterOptionsModalProps) {
  const handleChange = useCallback(
    ({ name, value }: InputChanged<unknown>) => {
      onPosterOptionChange({ [name]: value });
    },
    [onPosterOptionChange]
  );

  return (
    <Modal isOpen={isOpen} onModalClose={onModalClose}>
      <ModalContent onModalClose={onModalClose}>
        <ModalHeader>{translate('PosterOptions')}</ModalHeader>

        <ModalBody>
          <Form>
            <FormGroup>
              <FormLabel>{translate('PosterSize')}</FormLabel>

              <FormInputGroup
                type={inputTypes.SELECT}
                name="size"
                value={posterOptions.size}
                values={posterSizeOptions}
                onChange={handleChange}
              />
            </FormGroup>

            {checkOptions.map(({ name, label, helpText }) => (
              <FormGroup key={name}>
                <FormLabel>{translate(label)}</FormLabel>

                <FormInputGroup
                  type={inputTypes.CHECK}
                  name={name}
                  value={posterOptions[name]}
                  helpText={translate(helpText)}
                  onChange={handleChange}
                />
              </FormGroup>
            ))}
          </Form>
        </ModalBody>

        <ModalFooter>
          <Button onPress={onModalClose}>{translate('Close')}</Button>
        </ModalFooter>
      </ModalContent>
    </Modal>
  );
}

export default GameIndexPosterOptionsModal;
