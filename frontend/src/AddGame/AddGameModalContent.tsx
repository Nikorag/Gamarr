import React, { useCallback, useMemo, useState } from 'react';
import { useSelector } from 'react-redux';
import AppState from 'App/State/AppState';
import Alert from 'Components/Alert';
import CheckInput from 'Components/Form/CheckInput';
import Form from 'Components/Form/Form';
import FormGroup from 'Components/Form/FormGroup';
import FormInputGroup from 'Components/Form/FormInputGroup';
import FormLabel from 'Components/Form/FormLabel';
import EnhancedSelectInput from 'Components/Form/Select/EnhancedSelectInput';
import Label from 'Components/Label';
import Button from 'Components/Link/Button';
import SpinnerButton from 'Components/Link/SpinnerButton';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalFooter from 'Components/Modal/ModalFooter';
import ModalHeader from 'Components/Modal/ModalHeader';
import { GameLookup, GameLookupPlatform, VariantMonitoring } from 'Game/Game';
import GamePoster from 'Game/GamePoster';
import {
  getRegionName,
  getRegionOptions,
  getVariantMonitoringOptions,
} from 'Game/regions';
import { useAddGame, usePlatforms } from 'Game/useGames';
import { inputTypes, kinds, sizes } from 'Helpers/Props';
import createDimensionsSelector from 'Store/Selectors/createDimensionsSelector';
import { InputChanged } from 'typings/inputs';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import useAddGameDefaults from './useAddGameDefaults';
import styles from './AddGameModalContent.css';

export interface AddGameModalContentProps {
  game: GameLookup;
  onModalClose: () => void;
  onGameAdded?: () => void;
}

function formatYear(date?: string) {
  return date ? new Date(date).getUTCFullYear() : null;
}

function AddGameModalContent({
  game,
  onModalClose,
  onGameAdded,
}: AddGameModalContentProps) {
  const { title, year, overview, images, platforms, source, sourceId } = game;
  const { isSmallScreen } = useSelector(createDimensionsSelector());
  const { defaults, setDefault } = useAddGameDefaults();
  const { data: allPlatforms = [] } = usePlatforms();
  const { isPending, error, mutate: addGame } = useAddGame();

  const firstQualityProfileId = useSelector(
    (state: AppState) => state.settings.qualityProfiles.items[0]?.id ?? 0
  );
  const firstRootFolderPath = useSelector(
    (state: AppState) => state.rootFolders.items[0]?.path ?? ''
  );

  // Fall back to the first profile and root folder until the user picks their own.
  const qualityProfileId = defaults.qualityProfileId || firstQualityProfileId;
  const rootFolderPath = defaults.rootFolderPath || firstRootFolderPath;

  const available = useMemo(
    () => platforms.filter((p) => !p.inLibrary),
    [platforms]
  );

  // Preselect the only platform when there is exactly one to choose.
  const [selected, setSelected] = useState<string[]>(
    available.length === 1 ? [available[0].platformId] : []
  );
  const [extraPlatforms, setExtraPlatforms] = useState<GameLookupPlatform[]>(
    []
  );
  const [edition, setEdition] = useState('');

  const listedPlatforms = useMemo(
    () => [...platforms, ...extraPlatforms],
    [platforms, extraPlatforms]
  );

  const otherPlatformOptions = useMemo(() => {
    const listed = new Set(listedPlatforms.map((p) => p.platformId));

    return [
      { key: '', value: translate('AddAnotherPlatform') },
      ...allPlatforms
        .filter((p) => !listed.has(p.id))
        .map((p) => ({ key: p.id, value: p.name })),
    ];
  }, [allPlatforms, listedPlatforms]);

  const handlePlatformToggle = useCallback(
    ({ name, value }: InputChanged<boolean>) => {
      setSelected((current) =>
        value ? [...current, name] : current.filter((id) => id !== name)
      );
    },
    []
  );

  const handleOtherPlatformChange = useCallback(
    ({ value }: InputChanged<string>) => {
      const platform = allPlatforms.find((p) => p.id === value);

      if (!platform) {
        return;
      }

      setExtraPlatforms((current) => [
        ...current,
        {
          platformId: platform.id,
          platformName: platform.name,
          regions: [],
          inLibrary: false,
        },
      ]);
      setSelected((current) => [...current, platform.id]);
    },
    [allPlatforms]
  );

  const handleInputChange = useCallback(
    // eslint-disable-next-line @typescript-eslint/no-explicit-any
    ({ name, value }: InputChanged<any>) => {
      if (name === 'edition') {
        setEdition(value);
        return;
      }

      setDefault(name as keyof typeof defaults, value);
    },
    [setDefault]
  );

  const handleAddPress = useCallback(() => {
    addGame(
      {
        source,
        sourceId,
        platforms: selected.map((platformId) => ({
          platformId,
          edition: edition.trim() || undefined,
        })),
        monitored: defaults.monitored,
        qualityProfileId,
        rootFolderPath,
        variantMonitoring: defaults.variantMonitoring as VariantMonitoring,
        preferredRegions: defaults.preferredRegions,
        tags: defaults.tags,
        searchOnAdd: defaults.searchOnAdd,
      },
      {
        onSuccess: () => {
          onGameAdded?.();
          onModalClose();
        },
      }
    );
  }, [
    addGame,
    source,
    sourceId,
    selected,
    edition,
    defaults,
    qualityProfileId,
    rootFolderPath,
    onGameAdded,
    onModalClose,
  ]);

  return (
    <ModalContent onModalClose={onModalClose}>
      <ModalHeader>
        {title}
        {year && !title.includes(String(year)) ? (
          <span className={styles.year}>({year})</span>
        ) : null}
      </ModalHeader>

      <ModalBody>
        {error ? (
          <Alert kind={kinds.DANGER}>
            {getErrorMessage(error, translate('AddGameError'))}
          </Alert>
        ) : null}

        <div className={styles.container}>
          {isSmallScreen ? null : (
            <div className={styles.poster}>
              <GamePoster
                className={styles.posterImage}
                images={images}
                size={250}
                lazy={false}
              />
            </div>
          )}

          <div className={styles.info}>
            {overview ? (
              <div className={styles.overview}>{overview}</div>
            ) : null}

            <div className={styles.platforms}>
              <div className={styles.platformsHeader}>
                {translate('Platforms')}
              </div>

              {listedPlatforms.map((platform) => {
                const releaseYear = formatYear(platform.releaseDate);

                return (
                  <label key={platform.platformId} className={styles.platform}>
                    <CheckInput
                      containerClassName={styles.checkContainer}
                      name={platform.platformId}
                      value={
                        platform.inLibrary ||
                        selected.includes(platform.platformId)
                      }
                      isDisabled={platform.inLibrary}
                      onChange={handlePlatformToggle}
                    />

                    <span className={styles.platformName}>
                      {platform.platformName}
                      {releaseYear ? (
                        <span className={styles.platformMeta}>
                          {' '}
                          · {releaseYear}
                        </span>
                      ) : null}
                    </span>

                    <span className={styles.platformMeta}>
                      {platform.regions.map(getRegionName).join(', ')}
                    </span>

                    {platform.inLibrary ? (
                      <Label kind={kinds.SUCCESS} size={sizes.SMALL}>
                        {translate('InLibrary')}
                      </Label>
                    ) : null}
                  </label>
                );
              })}

              <div className={styles.extraPlatform}>
                <EnhancedSelectInput
                  name="otherPlatform"
                  value=""
                  values={otherPlatformOptions}
                  onChange={handleOtherPlatformChange}
                />
              </div>
            </div>

            <Form>
              <FormGroup>
                <FormLabel>{translate('RootFolder')}</FormLabel>
                <FormInputGroup
                  type={inputTypes.ROOT_FOLDER_SELECT}
                  name="rootFolderPath"
                  value={rootFolderPath}
                  helpText={translate('AddGameRootFolderHelpText')}
                  onChange={handleInputChange}
                />
              </FormGroup>

              <FormGroup>
                <FormLabel>{translate('QualityProfile')}</FormLabel>
                <FormInputGroup
                  type={inputTypes.QUALITY_PROFILE_SELECT}
                  name="qualityProfileId"
                  value={qualityProfileId}
                  onChange={handleInputChange}
                />
              </FormGroup>

              <FormGroup>
                <FormLabel>{translate('PreferredRegions')}</FormLabel>
                <FormInputGroup
                  type={inputTypes.SELECT}
                  name="preferredRegions"
                  value={defaults.preferredRegions}
                  values={getRegionOptions()}
                  helpText={translate('PreferredRegionsHelpText')}
                  onChange={handleInputChange}
                />
              </FormGroup>

              <FormGroup>
                <FormLabel>{translate('VariantMonitoring')}</FormLabel>
                <FormInputGroup
                  type={inputTypes.SELECT}
                  name="variantMonitoring"
                  value={defaults.variantMonitoring}
                  values={getVariantMonitoringOptions()}
                  helpText={translate('VariantMonitoringHelpText')}
                  onChange={handleInputChange}
                />
              </FormGroup>

              <FormGroup>
                <FormLabel>{translate('Edition')}</FormLabel>
                <FormInputGroup
                  type={inputTypes.TEXT}
                  name="edition"
                  value={edition}
                  helpText={translate('EditionHelpText')}
                  onChange={handleInputChange}
                />
              </FormGroup>

              <FormGroup>
                <FormLabel>{translate('Monitored')}</FormLabel>
                <FormInputGroup
                  type={inputTypes.CHECK}
                  name="monitored"
                  value={defaults.monitored}
                  helpText={translate('AddGameMonitoredHelpText')}
                  onChange={handleInputChange}
                />
              </FormGroup>

              <FormGroup>
                <FormLabel>{translate('Tags')}</FormLabel>
                <FormInputGroup
                  type={inputTypes.TAG}
                  name="tags"
                  value={defaults.tags}
                  onChange={handleInputChange}
                />
              </FormGroup>
            </Form>
          </div>
        </div>
      </ModalBody>

      <ModalFooter className={styles.modalFooter}>
        <label className={styles.searchLabelContainer}>
          <span className={styles.searchLabel}>
            {translate('StartSearchForMissingGame')}
          </span>

          <CheckInput
            containerClassName={styles.searchInputContainer}
            name="searchOnAdd"
            value={defaults.searchOnAdd}
            onChange={handleInputChange}
          />
        </label>

        <Button onPress={onModalClose}>{translate('Cancel')}</Button>

        <SpinnerButton
          kind={kinds.SUCCESS}
          isSpinning={isPending}
          isDisabled={!selected.length}
          onPress={handleAddPress}
        >
          {selected.length > 1
            ? translate('AddGameOnPlatforms', { count: selected.length })
            : translate('AddGame')}
        </SpinnerButton>
      </ModalFooter>
    </ModalContent>
  );
}

export default AddGameModalContent;
