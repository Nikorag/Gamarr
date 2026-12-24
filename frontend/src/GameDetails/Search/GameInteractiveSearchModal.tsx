import React, { useCallback, useMemo, useState } from 'react';
import Alert from 'Components/Alert';
import Icon from 'Components/Icon';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import Modal from 'Components/Modal/Modal';
import ModalBody from 'Components/Modal/ModalBody';
import ModalContent from 'Components/Modal/ModalContent';
import ModalHeader from 'Components/Modal/ModalHeader';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import { PlatformRelease } from 'Game/Game';
import GameRelease from 'Game/GameRelease';
import { useGrabRelease, useReleaseSearch } from 'Game/useReleases';
import { icons, kinds, sizes, sortDirections } from 'Helpers/Props';
import { SortDirection } from 'Helpers/Props/sortDirections';
import translate from 'Utilities/String/translate';
import GameReleaseRow from './GameReleaseRow';

const columns: Column[] = [
  {
    name: 'protocol',
    label: () => translate('Source'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'age',
    label: () => translate('Age'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'title',
    label: () => translate('Title'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'game',
    label: () => translate('MatchedGame'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'platform',
    label: () => translate('Platform'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'regions',
    label: () => translate('Region'),
    isSortable: false,
    isVisible: true,
  },
  {
    name: 'languages',
    label: () => translate('Languages'),
    isSortable: false,
    isVisible: true,
  },
  {
    name: 'size',
    label: () => translate('Size'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'format',
    label: () => translate('Format'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'indexer',
    label: () => translate('Indexer'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'peers',
    label: () => translate('Peers'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'quality',
    label: () => translate('Quality'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'customFormatScore',
    label: React.createElement(Icon, {
      name: icons.SCORE,
      title: () => translate('CustomFormatScore'),
    }),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'matchConfidence',
    label: () => translate('MatchConfidence'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'rejections',
    label: React.createElement(Icon, {
      name: icons.DANGER,
      title: () => translate('Rejections'),
    }),
    isSortable: true,
    isVisible: true,
  },
  { name: 'actions', label: '', isVisible: true },
];

type SortValue = number | string;

const sortValues: Record<string, (r: GameRelease) => SortValue> = {
  protocol: (r) => r.protocol,
  age: (r) => r.ageMinutes,
  title: (r) => r.title.toLowerCase(),
  game: (r) => r.gameTitle?.toLowerCase() ?? '',
  platform: (r) => r.platformId ?? r.parsedPlatformId ?? '',
  size: (r) => r.size,
  format: (r) => r.format,
  indexer: (r) => `${r.indexer} ${r.origin ?? ''}`.toLowerCase(),
  peers: (r) => r.seeders ?? -1,
  quality: (r) => r.qualityWeight,
  customFormatScore: (r) => r.customFormatScore,
  matchConfidence: (r) => (r.platformReleaseId ? r.matchConfidence : -1),
  rejections: (r) => r.rejections.length,
};

interface ContentProps {
  gameTitle: string;
  platformRelease: PlatformRelease;
  onModalClose: () => void;
}

function GameInteractiveSearchModalContent({
  gameTitle,
  platformRelease,
  onModalClose,
}: ContentProps) {
  const { data, isFetching, error } = useReleaseSearch(
    platformRelease.id,
    true
  );
  const { mutateAsync: grab } = useGrabRelease();

  // Unsorted keeps the server's order: best release first by the profile's ranking.
  const [sortKey, setSortKey] = useState<string | undefined>(undefined);
  const [sortDirection, setSortDirection] = useState<SortDirection>(
    sortDirections.ASCENDING
  );

  const [grabState, setGrabState] = useState<
    Record<string, { isGrabbing: boolean; isGrabbed: boolean; error?: string }>
  >({});

  const releases = useMemo(() => {
    const items = [...(data ?? [])];
    const getValue = sortKey ? sortValues[sortKey] : undefined;

    if (getValue) {
      items.sort((a, b) => {
        const left = getValue(a);
        const right = getValue(b);
        let result = 0;

        if (left < right) {
          result = -1;
        } else if (left > right) {
          result = 1;
        }

        return sortDirection === sortDirections.ASCENDING ? result : -result;
      });
    }

    return items;
  }, [data, sortKey, sortDirection]);

  const handleSortPress = useCallback(
    (name: string, direction?: SortDirection) => {
      if (direction) {
        setSortDirection(direction);
      } else if (name === sortKey) {
        setSortDirection((d) =>
          d === sortDirections.ASCENDING
            ? sortDirections.DESCENDING
            : sortDirections.ASCENDING
        );
      } else {
        setSortDirection(sortDirections.ASCENDING);
      }

      setSortKey(name);
    },
    [sortKey]
  );

  const handleGrabPress = useCallback(
    async (release: GameRelease, override: boolean) => {
      const key = `${release.indexerId}_${release.guid}`;

      setGrabState((state) => ({
        ...state,
        [key]: { isGrabbing: true, isGrabbed: false },
      }));

      try {
        await grab({
          guid: release.guid,
          indexerId: release.indexerId,
          shouldOverride: override,
          overridePlatformReleaseId: override ? platformRelease.id : undefined,
        });

        setGrabState((state) => ({
          ...state,
          [key]: { isGrabbing: false, isGrabbed: true },
        }));
      } catch (e) {
        setGrabState((state) => ({
          ...state,
          [key]: {
            isGrabbing: false,
            isGrabbed: false,
            error: (e as Error).message,
          },
        }));
      }
    },
    [grab, platformRelease.id]
  );

  return (
    <ModalContent onModalClose={onModalClose}>
      <ModalHeader>
        {translate('InteractiveSearchModalHeaderTitle', {
          title: `${gameTitle} (${platformRelease.platformName}${
            platformRelease.edition ? ` - ${platformRelease.edition}` : ''
          })`,
        })}
      </ModalHeader>

      <ModalBody>
        {isFetching ? <LoadingIndicator /> : null}

        {!isFetching && error ? (
          <Alert kind={kinds.DANGER}>
            {error.message || translate('ReleasesLoadError')}
          </Alert>
        ) : null}

        {!isFetching && !error && !releases.length ? (
          <Alert kind={kinds.INFO}>{translate('NoResultsFound')}</Alert>
        ) : null}

        {!isFetching && releases.length ? (
          <Table
            columns={columns}
            sortKey={sortKey}
            sortDirection={sortDirection}
            onSortPress={handleSortPress}
          >
            <TableBody>
              {releases.map((release) => {
                const key = `${release.indexerId}_${release.guid}`;
                const state = grabState[key];

                return (
                  <GameReleaseRow
                    key={key}
                    release={release}
                    columns={columns}
                    platformReleaseId={platformRelease.id}
                    gameTitle={gameTitle}
                    isGrabbing={state?.isGrabbing ?? false}
                    isGrabbed={state?.isGrabbed ?? false}
                    grabError={state?.error}
                    onGrabPress={handleGrabPress}
                  />
                );
              })}
            </TableBody>
          </Table>
        ) : null}
      </ModalBody>
    </ModalContent>
  );
}

interface GameInteractiveSearchModalProps extends ContentProps {
  isOpen: boolean;
}

function GameInteractiveSearchModal({
  isOpen,
  onModalClose,
  ...otherProps
}: GameInteractiveSearchModalProps) {
  return (
    <Modal
      isOpen={isOpen}
      size={sizes.EXTRA_EXTRA_LARGE}
      onModalClose={onModalClose}
    >
      <GameInteractiveSearchModalContent
        {...otherProps}
        onModalClose={onModalClose}
      />
    </Modal>
  );
}

export default GameInteractiveSearchModal;
