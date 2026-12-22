import React, { useCallback, useMemo, useState } from 'react';
import { useDispatch, useSelector } from 'react-redux';
import { useHistory } from 'react-router';
import * as commandNames from 'Commands/commandNames';
import Alert from 'Components/Alert';
import Button from 'Components/Link/Button';
import Link from 'Components/Link/Link';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import FilterMenu from 'Components/Menu/FilterMenu';
import MenuContent from 'Components/Menu/MenuContent';
import SortMenu from 'Components/Menu/SortMenu';
import SortMenuItem from 'Components/Menu/SortMenuItem';
import ViewMenu from 'Components/Menu/ViewMenu';
import ViewMenuItem from 'Components/Menu/ViewMenuItem';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import PageToolbarSection from 'Components/Page/Toolbar/PageToolbarSection';
import PageToolbarSeparator from 'Components/Page/Toolbar/PageToolbarSeparator';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import TableRow from 'Components/Table/TableRow';
import Game from 'Game/Game';
import GamePlatformLabels from 'Game/GamePlatformLabels';
import GamePoster from 'Game/GamePoster';
import { useGames } from 'Game/useGames';
import { align, icons, kinds } from 'Helpers/Props';
import { SortDirection } from 'Helpers/Props/sortDirections';
import { executeCommand } from 'Store/Actions/commandActions';
import { createCustomFiltersSelector } from 'Store/Selectors/createClientSideCollectionSelector';
import createCommandExecutingSelector from 'Store/Selectors/createCommandExecutingSelector';
import formatBytes from 'Utilities/Number/formatBytes';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import GameIndexFilterModal from './GameIndexFilterModal';
import {
  CUSTOM_FILTER_TYPE,
  filterGames,
  filters,
  getSelectedFilters,
} from './gameIndexFilters';
import GameIndexFooter from './GameIndexFooter';
import GameIndexPosters from './Posters/GameIndexPosters';
import GameIndexPosterOptionsModal from './Posters/Options/GameIndexPosterOptionsModal';
import useGameIndexOptions, { GameIndexView } from './useGameIndexOptions';
import styles from './GameIndex.css';

function sortValue(game: Game, key: string): string | number {
  switch (key) {
    case 'year':
      return game.year || 0;
    case 'added':
      return game.added;
    case 'platforms':
      return game.platformReleases.length;
    case 'sizeOnDisk':
      return game.statistics.sizeOnDisk;
    default:
      return game.sortTitle;
  }
}

function GameIndex() {
  const dispatch = useDispatch();
  const history = useHistory();
  const { isLoading, error, data: games = [] } = useGames();
  const { options, setOption, setPosterOption } = useGameIndexOptions();
  const customFilters = useSelector(
    createCustomFiltersSelector(CUSTOM_FILTER_TYPE)
  );
  const [isPosterOptionsOpen, setIsPosterOptionsOpen] = useState(false);
  const isRefreshing = useSelector(
    createCommandExecutingSelector(commandNames.REFRESH_GAME)
  );

  const items = useMemo(() => {
    const direction = options.sortDirection === 'ascending' ? 1 : -1;
    const selected = getSelectedFilters(
      options.selectedFilterKey,
      customFilters
    );

    return filterGames(games, selected).sort((a, b) => {
      const left = sortValue(a, options.sortKey);
      const right = sortValue(b, options.sortKey);

      if (left === right) {
        return a.sortTitle.localeCompare(b.sortTitle);
      }

      return (left > right ? 1 : -1) * direction;
    });
  }, [games, customFilters, options]);

  const handleFilterSelect = useCallback(
    (selectedFilterKey: string | number) => setOption({ selectedFilterKey }),
    [setOption]
  );

  const filterModalProps = useMemo(
    () => ({
      sectionItems: games,
      dispatchSetFilter: ({
        selectedFilterKey,
      }: {
        selectedFilterKey: string | number;
      }) => setOption({ selectedFilterKey }),
    }),
    [games, setOption]
  );

  const handlePosterOptionsPress = useCallback(
    () => setIsPosterOptionsOpen(true),
    []
  );

  const handlePosterOptionsClose = useCallback(
    () => setIsPosterOptionsOpen(false),
    []
  );

  const handleViewSelect = useCallback(
    (view: string) => setOption({ view: view as GameIndexView }),
    [setOption]
  );

  const handleSortSelect = useCallback(
    (sortKey: string, sortDirection?: SortDirection) => {
      setOption({
        sortKey,
        sortDirection:
          sortDirection ??
          (sortKey === options.sortKey && options.sortDirection === 'ascending'
            ? 'descending'
            : 'ascending'),
      });
    },
    [options, setOption]
  );

  const handleAddGamePress = useCallback(() => {
    history.push(`${window.Sonarr.urlBase}/add/new`);
  }, [history]);

  const handleRefreshPress = useCallback(() => {
    dispatch(
      executeCommand({
        name: commandNames.REFRESH_GAME,
        gameIds: items.map((g) => g.id),
      })
    );
  }, [dispatch, items]);

  const columns: Column[] = useMemo(
    () => [
      {
        name: 'sortTitle',
        label: () => translate('Title'),
        isSortable: true,
        isVisible: true,
      },
      {
        name: 'year',
        label: () => translate('Year'),
        isSortable: true,
        isVisible: true,
      },
      {
        name: 'platforms',
        label: () => translate('Platforms'),
        isSortable: true,
        isVisible: true,
      },
      {
        name: 'developers',
        label: () => translate('Developer'),
        isVisible: true,
      },
      {
        name: 'sizeOnDisk',
        label: () => translate('SizeOnDisk'),
        isSortable: true,
        isVisible: true,
      },
      {
        name: 'added',
        label: () => translate('Added'),
        isSortable: true,
        isVisible: true,
      },
    ],
    []
  );

  return (
    <PageContent title={translate('Library')}>
      <PageToolbar>
        <PageToolbarSection>
          <PageToolbarButton
            label={translate('AddGame')}
            iconName={icons.ADD}
            onPress={handleAddGamePress}
          />
          <PageToolbarButton
            label={
              items.length === games.length
                ? translate('UpdateAll')
                : translate('UpdateFiltered')
            }
            iconName={icons.REFRESH}
            isSpinning={isRefreshing}
            isDisabled={!items.length}
            onPress={handleRefreshPress}
          />

          {options.view === 'posters' ? (
            <>
              <PageToolbarSeparator />

              <PageToolbarButton
                label={translate('Options')}
                iconName={icons.POSTER}
                onPress={handlePosterOptionsPress}
              />
            </>
          ) : null}
        </PageToolbarSection>

        <PageToolbarSection alignContent={align.RIGHT}>
          <ViewMenu alignMenu={align.RIGHT}>
            <MenuContent>
              <ViewMenuItem
                name="posters"
                selectedView={options.view}
                onPress={handleViewSelect}
              >
                {translate('Posters')}
              </ViewMenuItem>
              <ViewMenuItem
                name="compact"
                selectedView={options.view}
                onPress={handleViewSelect}
              >
                {translate('Compact')}
              </ViewMenuItem>
              <ViewMenuItem
                name="table"
                selectedView={options.view}
                onPress={handleViewSelect}
              >
                {translate('Table')}
              </ViewMenuItem>
            </MenuContent>
          </ViewMenu>

          <PageToolbarSeparator />

          <SortMenu alignMenu={align.RIGHT}>
            <MenuContent>
              {[
                ['sortTitle', 'Title'],
                ['year', 'Year'],
                ['added', 'Added'],
                ['platforms', 'Platforms'],
                ['sizeOnDisk', 'SizeOnDisk'],
              ].map(([key, label]) => (
                <SortMenuItem
                  key={key}
                  name={key}
                  sortKey={options.sortKey}
                  sortDirection={options.sortDirection}
                  onPress={handleSortSelect}
                >
                  {translate(label)}
                </SortMenuItem>
              ))}
            </MenuContent>
          </SortMenu>

          <PageToolbarSeparator />

          <FilterMenu
            alignMenu={align.RIGHT}
            isDisabled={!games.length}
            selectedFilterKey={options.selectedFilterKey}
            filters={filters}
            customFilters={customFilters}
            filterModalConnectorComponent={GameIndexFilterModal}
            filterModalConnectorComponentProps={filterModalProps}
            onFilterSelect={handleFilterSelect}
          />
        </PageToolbarSection>
      </PageToolbar>

      <PageContentBody>
        {isLoading ? <LoadingIndicator /> : null}

        {error ? (
          <Alert kind={kinds.DANGER}>
            {getErrorMessage(error, translate('LibraryLoadError'))}
          </Alert>
        ) : null}

        {!isLoading && !error && !games.length ? (
          <div className={styles.empty}>
            <div>{translate('NoGamesHaveBeenAdded')}</div>
            <div className={styles.emptyHelp}>
              {translate('NoGamesHelpText')}
            </div>
            <Button to="/add/new" kind={kinds.PRIMARY}>
              {translate('AddGame')}
            </Button>
          </div>
        ) : null}

        {games.length ? (
          <>
            {items.length ? null : (
              <Alert kind={kinds.INFO}>
                {translate('NoGamesMatchFilters')}
              </Alert>
            )}

            {options.view === 'posters' ? (
              <GameIndexPosters
                items={items}
                sortKey={options.sortKey}
                posterOptions={options.posterOptions}
              />
            ) : null}

            {options.view === 'compact' ? (
              <div>
                {items.map((game) => (
                  <Link
                    key={game.id}
                    className={styles.compactRow}
                    to={`/game/${game.titleSlug}`}
                  >
                    <div className={styles.compactPoster}>
                      <GamePoster
                        className={styles.posterImage}
                        images={game.images}
                        size={250}
                      />
                    </div>
                    <div className={styles.compactTitle}>
                      <div className={styles.cardTitle}>{game.title}</div>
                      <div className={styles.cardYear}>
                        {[game.year || null, game.developers[0]]
                          .filter(Boolean)
                          .join(' · ')}
                      </div>
                    </div>
                    <div className={styles.compactLabels}>
                      <GamePlatformLabels releases={game.platformReleases} />
                    </div>
                  </Link>
                ))}
              </div>
            ) : null}

            {options.view === 'table' ? (
              <Table
                columns={columns}
                sortKey={options.sortKey}
                sortDirection={options.sortDirection}
                onSortPress={handleSortSelect}
              >
                <TableBody>
                  {items.map((game) => (
                    <TableRow key={game.id}>
                      <TableRowCell>
                        <Link to={`/game/${game.titleSlug}`}>{game.title}</Link>
                      </TableRowCell>
                      <TableRowCell>{game.year || ''}</TableRowCell>
                      <TableRowCell>
                        <div className={styles.labels}>
                          <GamePlatformLabels
                            releases={game.platformReleases}
                            short={true}
                          />
                        </div>
                      </TableRowCell>
                      <TableRowCell>{game.developers.join(', ')}</TableRowCell>
                      <TableRowCell>
                        {formatBytes(game.statistics.sizeOnDisk)}
                      </TableRowCell>
                      <TableRowCell>
                        {new Date(game.added).toLocaleDateString()}
                      </TableRowCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            ) : null}

            <GameIndexFooter items={items} />
          </>
        ) : null}
      </PageContentBody>

      <GameIndexPosterOptionsModal
        isOpen={isPosterOptionsOpen}
        posterOptions={options.posterOptions}
        onPosterOptionChange={setPosterOption}
        onModalClose={handlePosterOptionsClose}
      />
    </PageContent>
  );
}

export default GameIndex;
