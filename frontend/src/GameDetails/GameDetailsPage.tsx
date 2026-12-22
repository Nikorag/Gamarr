import React, { useCallback, useMemo, useState } from 'react';
import { useDispatch, useSelector } from 'react-redux';
import { useHistory, useParams } from 'react-router';
import AddGameModal from 'AddGame/AddGameModal';
import * as commandNames from 'Commands/commandNames';
import Alert from 'Components/Alert';
import Label from 'Components/Label';
import Link from 'Components/Link/Link';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import MonitorToggleButton from 'Components/MonitorToggleButton';
import NotFound from 'Components/NotFound';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import PageToolbarSection from 'Components/Page/Toolbar/PageToolbarSection';
import PageToolbarSeparator from 'Components/Page/Toolbar/PageToolbarSeparator';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import { PlatformRelease } from 'Game/Game';
import GamePoster from 'Game/GamePoster';
import { getRegionName } from 'Game/regions';
import {
  useDeleteGame,
  useDeletePlatformRelease,
  useGame,
  useGameLookup,
  useSetPlatformReleasesMonitored,
  useUpdateGame,
} from 'Game/useGames';
import { icons, kinds, sizes } from 'Helpers/Props';
import { executeCommand } from 'Store/Actions/commandActions';
import createCommandExecutingSelector from 'Store/Selectors/createCommandExecutingSelector';
import formatBytes from 'Utilities/Number/formatBytes';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import DeleteModal from './DeleteModal';
import EditPlatformReleaseModal from './EditPlatformReleaseModal';
import PlatformReleaseRow from './PlatformReleaseRow';
import styles from './GameDetails.css';

const sourceNames: Record<string, string> = {
  igdb: 'IGDB',
  screenscraper: 'ScreenScraper',
  thegamesdb: 'TheGamesDB',
  steam: 'Steam',
  rawg: 'RAWG',
  romm: 'RomM',
};

function GameDetailsPage() {
  const { titleSlug } = useParams<{ titleSlug: string }>();
  const history = useHistory();
  const dispatch = useDispatch();
  const { data: game, isLoading, error } = useGame(titleSlug);

  const [isAddPlatformOpen, setIsAddPlatformOpen] = useState(false);
  const [isDeleteOpen, setIsDeleteOpen] = useState(false);
  const [editRelease, setEditRelease] = useState<PlatformRelease | null>(null);
  const [deleteRelease, setDeleteRelease] = useState<PlatformRelease | null>(
    null
  );

  const { mutate: updateGame, isPending: isSavingGame } = useUpdateGame();
  const { mutate: setMonitored, isPending: isSettingMonitored } =
    useSetPlatformReleasesMonitored();
  const deleteGame = useDeleteGame();
  const deletePlatformRelease = useDeletePlatformRelease();

  // Looking the game up again lists the platforms its source knows about for "Add platform".
  const lookupTerm =
    isAddPlatformOpen && game
      ? `${game.metadataSource}:${game.metadataId}`
      : '';
  const lookup = useGameLookup(lookupTerm);

  const isRefreshing = useSelector(
    createCommandExecutingSelector(commandNames.REFRESH_GAME)
  );

  const fanart = useMemo(
    () => game?.images.find((i) => i.coverType === 'fanart')?.url,
    [game]
  );

  const handleAddPlatformPress = useCallback(
    () => setIsAddPlatformOpen(true),
    []
  );
  const handleAddPlatformClose = useCallback(
    () => setIsAddPlatformOpen(false),
    []
  );
  const handleDeletePress = useCallback(() => setIsDeleteOpen(true), []);
  const handleDeleteClose = useCallback(() => setIsDeleteOpen(false), []);
  const handleEditReleaseClose = useCallback(() => setEditRelease(null), []);
  const handleDeleteReleaseClose = useCallback(
    () => setDeleteRelease(null),
    []
  );

  const handleReleaseMonitoredPress = useCallback(
    (release: PlatformRelease, monitored: boolean) =>
      setMonitored({ ids: [release.id], monitored }),
    [setMonitored]
  );

  const handleRefreshPress = useCallback(() => {
    if (game) {
      dispatch(
        executeCommand({ name: commandNames.REFRESH_GAME, gameIds: [game.id] })
      );
    }
  }, [dispatch, game]);

  const monitoredReleaseIds = useMemo(
    () =>
      game?.monitored
        ? game.platformReleases.filter((r) => r.monitored).map((r) => r.id)
        : [],
    [game]
  );

  const handleSearchMonitoredPress = useCallback(() => {
    dispatch(
      executeCommand({
        name: commandNames.GAME_SEARCH,
        platformReleaseIds: monitoredReleaseIds,
      })
    );
  }, [dispatch, monitoredReleaseIds]);

  const handleGameMonitoredPress = useCallback(
    (monitored: boolean) => {
      if (game) {
        updateGame({ ...game, monitored });
      }
    },
    [game, updateGame]
  );

  const handleDeleteGame = useCallback(
    (deleteFiles: boolean) => {
      if (game) {
        deleteGame.mutate(
          { id: game.id, deleteFiles },
          { onSuccess: () => history.push(`${window.Sonarr.urlBase}/`) }
        );
      }
    },
    [game, deleteGame, history]
  );

  const handleDeleteRelease = useCallback(
    (deleteFiles: boolean) => {
      if (deleteRelease) {
        deletePlatformRelease.mutate(
          { id: deleteRelease.id, deleteFiles },
          { onSuccess: () => setDeleteRelease(null) }
        );
      }
    },
    [deleteRelease, deletePlatformRelease]
  );

  const columns: Column[] = useMemo(
    () => [
      { name: 'monitored', label: '', isVisible: true },
      { name: 'platform', label: () => translate('Platform'), isVisible: true },
      {
        name: 'releaseDate',
        label: () => translate('ReleaseDate'),
        isVisible: true,
      },
      { name: 'regions', label: () => translate('Regions'), isVisible: true },
      {
        name: 'preferredRegions',
        label: () => translate('PreferredRegions'),
        isVisible: true,
      },
      {
        name: 'variantMonitoring',
        label: () => translate('VariantMonitoring'),
        isVisible: true,
      },
      { name: 'status', label: () => translate('Status'), isVisible: true },
      { name: 'size', label: () => translate('SizeOnDisk'), isVisible: true },
      { name: 'actions', label: '', isVisible: true },
    ],
    []
  );

  if (isLoading) {
    return (
      <PageContent title={translate('Loading')}>
        <PageContentBody>
          <LoadingIndicator />
        </PageContentBody>
      </PageContent>
    );
  }

  if (error?.statusCode === 404 || (!game && !error)) {
    return <NotFound message={translate('GameCannotBeFound')} />;
  }

  if (!game) {
    return (
      <PageContent title={translate('Error')}>
        <PageContentBody>
          <Alert kind={kinds.DANGER}>{getErrorMessage(error)}</Alert>
        </PageContentBody>
      </PageContent>
    );
  }

  const links = [...game.externalIds.filter((e) => e.url)];

  return (
    <PageContent title={game.title}>
      <PageToolbar>
        <PageToolbarSection>
          <PageToolbarButton
            label={translate('Refresh')}
            iconName={icons.REFRESH}
            isSpinning={isRefreshing}
            onPress={handleRefreshPress}
          />
          <PageToolbarButton
            label={translate('SearchMonitored')}
            iconName={icons.SEARCH}
            isDisabled={!monitoredReleaseIds.length}
            onPress={handleSearchMonitoredPress}
          />
          <PageToolbarSeparator />
          <PageToolbarButton
            label={translate('AddPlatform')}
            iconName={icons.ADD}
            onPress={handleAddPlatformPress}
          />
          <PageToolbarButton
            label={translate('Delete')}
            iconName={icons.DELETE}
            onPress={handleDeletePress}
          />
        </PageToolbarSection>
      </PageToolbar>

      <PageContentBody innerClassName={styles.innerContentBody}>
        <div className={styles.header}>
          {fanart ? (
            <>
              <div
                className={styles.backdrop}
                style={{ backgroundImage: `url(${fanart})` }}
              />
              <div className={styles.backdropOverlay} />
            </>
          ) : null}

          <div className={styles.headerContent}>
            <div className={styles.poster}>
              <GamePoster
                className={styles.posterImage}
                images={game.images}
                size={500}
                lazy={false}
              />
            </div>

            <div className={styles.info}>
              <div className={styles.titleRow}>
                <MonitorToggleButton
                  monitored={game.monitored}
                  isSaving={isSavingGame}
                  size={32}
                  onPress={handleGameMonitoredPress}
                />
                <span className={styles.title}>{game.title}</span>
                {game.year ? (
                  <span className={styles.year}>{game.year}</span>
                ) : null}
              </div>

              <div className={styles.meta}>
                {game.developers.length ? (
                  <span>
                    {translate('Developer')}: {game.developers.join(', ')}
                  </span>
                ) : null}
                {game.publishers.length ? (
                  <span>
                    {translate('Publisher')}: {game.publishers.join(', ')}
                  </span>
                ) : null}
                {game.franchises.length ? (
                  <span>
                    {translate('Franchise')}: {game.franchises.join(', ')}
                  </span>
                ) : null}
                {game.statistics.sizeOnDisk ? (
                  <span>{formatBytes(game.statistics.sizeOnDisk)}</span>
                ) : null}
              </div>

              <div className={styles.labels}>
                {game.genres.map((genre) => (
                  <Label
                    key={genre}
                    kind={kinds.INFO}
                    size={sizes.MEDIUM}
                    outline={true}
                  >
                    {genre}
                  </Label>
                ))}
                {game.gameModes.map((mode) => (
                  <Label key={mode} size={sizes.MEDIUM} outline={true}>
                    {mode}
                  </Label>
                ))}
              </div>

              {game.overview ? (
                <div className={styles.overview}>{game.overview}</div>
              ) : null}

              <div className={styles.links}>
                {links.map((link) => (
                  <Link key={`${link.source}:${link.externalId}`} to={link.url}>
                    <Label kind={kinds.PRIMARY} size={sizes.LARGE}>
                      {sourceNames[link.source] ?? link.source}
                    </Label>
                  </Link>
                ))}
              </div>
            </div>
          </div>
        </div>

        <div className={styles.content}>
          <div className={styles.sectionTitle}>{translate('Platforms')}</div>

          <Table columns={columns}>
            <TableBody>
              {game.platformReleases.map((release) => (
                <PlatformReleaseRow
                  key={release.id}
                  release={release}
                  gameTitle={game.title}
                  isSaving={isSettingMonitored}
                  onMonitoredPress={handleReleaseMonitoredPress}
                  onEditPress={setEditRelease}
                  onDeletePress={setDeleteRelease}
                />
              ))}
            </TableBody>
          </Table>

          {game.alternativeTitles.length ? (
            <div className={styles.alternativeTitles}>
              {translate('AlternativeTitles')}:{' '}
              {game.alternativeTitles
                .map((t) =>
                  t.region && t.region !== 'unknown'
                    ? `${t.title} (${getRegionName(t.region)})`
                    : t.title
                )
                .join(', ')}
            </div>
          ) : null}
        </div>
      </PageContentBody>

      {editRelease ? (
        <EditPlatformReleaseModal
          isOpen={true}
          release={editRelease}
          gameTitle={game.title}
          onModalClose={handleEditReleaseClose}
        />
      ) : null}

      <DeleteModal
        isOpen={isDeleteOpen}
        title={translate('DeleteGameTitle', { title: game.title })}
        message={translate('DeleteGameMessage', { title: game.title })}
        isDeleting={deleteGame.isPending}
        error={deleteGame.error}
        onConfirm={handleDeleteGame}
        onModalClose={handleDeleteClose}
      />

      <DeleteModal
        isOpen={!!deleteRelease}
        title={translate('DeletePlatformReleaseTitle', {
          platform: deleteRelease?.platformName ?? '',
        })}
        message={translate('DeletePlatformReleaseMessage', {
          title: game.title,
          platform: deleteRelease?.platformName ?? '',
        })}
        isDeleting={deletePlatformRelease.isPending}
        error={deletePlatformRelease.error}
        onConfirm={handleDeleteRelease}
        onModalClose={handleDeleteReleaseClose}
      />

      {isAddPlatformOpen && lookup.isFetching ? <LoadingIndicator /> : null}

      {isAddPlatformOpen && lookup.error ? (
        <Alert kind={kinds.DANGER}>{getErrorMessage(lookup.error)}</Alert>
      ) : null}

      {isAddPlatformOpen && lookup.data?.length ? (
        <AddGameModal
          isOpen={true}
          game={lookup.data[0]}
          onModalClose={handleAddPlatformClose}
        />
      ) : null}
    </PageContent>
  );
}

export default GameDetailsPage;
