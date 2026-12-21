import React, { useCallback, useMemo, useState } from 'react';
import { useDispatch, useSelector } from 'react-redux';
import { useHistory } from 'react-router';
import AppState from 'App/State/AppState';
import * as commandNames from 'Commands/commandNames';
import Alert from 'Components/Alert';
import EnhancedSelectInput from 'Components/Form/Select/EnhancedSelectInput';
import TextInput from 'Components/Form/TextInput';
import Button from 'Components/Link/Button';
import Link from 'Components/Link/Link';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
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
import { getLibraryStatus } from 'Game/gameStatus';
import { getRegionName } from 'Game/regions';
import { useGames, usePlatforms } from 'Game/useGames';
import { align, icons, kinds } from 'Helpers/Props';
import { SortDirection } from 'Helpers/Props/sortDirections';
import { executeCommand } from 'Store/Actions/commandActions';
import createCommandExecutingSelector from 'Store/Selectors/createCommandExecutingSelector';
import { InputChanged } from 'typings/inputs';
import formatBytes from 'Utilities/Number/formatBytes';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import useGameIndexOptions, {
  GameIndexView,
  GameStatusFilter,
} from './useGameIndexOptions';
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

function matchesStatus(game: Game, status: GameStatusFilter) {
  const libraryStatus = getLibraryStatus(game);

  switch (status) {
    case 'monitored':
      return libraryStatus !== 'unmonitored';
    case 'unmonitored':
      return libraryStatus === 'unmonitored';
    case 'missing':
      return libraryStatus === 'missing' || libraryStatus === 'partial';
    case 'available':
      return libraryStatus === 'available';
    default:
      return true;
  }
}

// Released in the region, or a copy from that region is in the library.
function matchesRegion(game: Game, region: string) {
  return game.platformReleases.some(
    (r) =>
      r.regionalReleases.some((rr) => rr.region === region) ||
      r.files.some((f) => f.regions.includes(region))
  );
}

const DAY_MS = 24 * 60 * 60 * 1000;

const libraryStatusKeys = {
  available: 'LibraryStatusAvailable',
  partial: 'LibraryStatusPartial',
  missing: 'LibraryStatusMissing',
  unmonitored: 'LibraryStatusUnmonitored',
};

function libraryStatusLabel(game: Game) {
  return translate(libraryStatusKeys[getLibraryStatus(game)]);
}

function GameIndex() {
  const dispatch = useDispatch();
  const history = useHistory();
  const { isFetching, isLoading, error, data: games = [] } = useGames();
  const { data: platforms = [] } = usePlatforms();
  const { options, setOption } = useGameIndexOptions();
  const qualityProfiles = useSelector(
    (state: AppState) => state.settings.qualityProfiles.items
  );
  const [filterText, setFilterText] = useState('');
  const [showMoreFilters, setShowMoreFilters] = useState(false);
  const isRefreshing = useSelector(
    createCommandExecutingSelector(commandNames.REFRESH_GAME)
  );

  const items = useMemo(() => {
    const text = filterText.trim().toLowerCase();
    const now = Date.now();
    const direction = options.sortDirection === 'ascending' ? 1 : -1;

    return games
      .filter(
        (game) =>
          !options.platformId ||
          game.platformReleases.some((r) => r.platformId === options.platformId)
      )
      .filter((game) => matchesStatus(game, options.status))
      .filter((game) => !options.region || matchesRegion(game, options.region))
      .filter((game) => !options.genre || game.genres.includes(options.genre))
      .filter((game) => !options.year || String(game.year) === options.year)
      .filter(
        (game) =>
          !options.qualityProfileId ||
          game.platformReleases.some(
            (r) => r.qualityProfileId === options.qualityProfileId
          )
      )
      .filter(
        (game) =>
          !options.addedWithinDays ||
          now - new Date(game.added).getTime() <=
            options.addedWithinDays * DAY_MS
      )
      .filter(
        (game) =>
          !text ||
          game.title.toLowerCase().includes(text) ||
          game.alternativeTitles.some((a) =>
            a.title.toLowerCase().includes(text)
          )
      )
      .sort((a, b) => {
        const left = sortValue(a, options.sortKey);
        const right = sortValue(b, options.sortKey);

        if (left === right) {
          return a.sortTitle.localeCompare(b.sortTitle);
        }

        return (left > right ? 1 : -1) * direction;
      });
  }, [games, filterText, options]);

  const platformOptions = useMemo(
    () => [
      { key: '', value: translate('AllPlatforms') },
      ...platforms
        .filter((p) => p.gameCount > 0)
        .map((p) => ({ key: p.id, value: `${p.name} (${p.gameCount})` })),
    ],
    [platforms]
  );

  // Only values that occur in the library are offered.
  const regionOptions = useMemo(() => {
    const regions = new Set<string>();

    for (const release of games.flatMap((g) => g.platformReleases)) {
      release.regionalReleases.forEach((rr) => regions.add(rr.region));
      release.files.flatMap((f) => f.regions).forEach((r) => regions.add(r));
    }

    return [
      { key: '', value: translate('AllRegions') },
      ...Array.from(regions)
        .map((r) => ({ key: r, value: getRegionName(r) }))
        .sort((a, b) => a.value.localeCompare(b.value)),
    ];
  }, [games]);

  const genreOptions = useMemo(
    () => [
      { key: '', value: translate('AllGenres') },
      ...Array.from(new Set(games.flatMap((g) => g.genres)))
        .sort((a, b) => a.localeCompare(b))
        .map((g) => ({ key: g, value: g })),
    ],
    [games]
  );

  const yearOptions = useMemo(
    () => [
      { key: '', value: translate('AllYears') },
      ...Array.from(new Set(games.map((g) => g.year).filter((y) => y > 0)))
        .sort((a, b) => b - a)
        .map((y) => ({ key: String(y), value: String(y) })),
    ],
    [games]
  );

  const qualityProfileOptions = useMemo(
    () => [
      { key: 0, value: translate('AllQualityProfiles') },
      ...qualityProfiles.map((p) => ({ key: p.id, value: p.name })),
    ],
    [qualityProfiles]
  );

  const addedOptions = useMemo(
    () => [
      { key: 0, value: translate('AddedAnyTime') },
      { key: 7, value: translate('AddedInLastDays', { days: 7 }) },
      { key: 30, value: translate('AddedInLastDays', { days: 30 }) },
      { key: 90, value: translate('AddedInLastDays', { days: 90 }) },
    ],
    []
  );

  const hasMoreFilters =
    !!options.region ||
    !!options.genre ||
    !!options.year ||
    !!options.qualityProfileId ||
    !!options.addedWithinDays;

  const isFiltered =
    !!filterText ||
    !!options.platformId ||
    options.status !== 'all' ||
    !!options.region ||
    !!options.genre ||
    !!options.year ||
    !!options.qualityProfileId ||
    !!options.addedWithinDays;

  const statusOptions = useMemo<{ key: string; value: string }[]>(
    () => [
      { key: 'all', value: translate('All') },
      { key: 'monitored', value: translate('MonitoredOnly') },
      { key: 'unmonitored', value: translate('Unmonitored') },
      { key: 'missing', value: translate('Missing') },
      { key: 'available', value: translate('Available') },
    ],
    []
  );

  const handleFilterTextChange = useCallback(
    ({ value }: InputChanged<string>) => setFilterText(value),
    []
  );

  const handlePlatformChange = useCallback(
    ({ value }: InputChanged<string>) => setOption({ platformId: value }),
    [setOption]
  );

  const handleStatusChange = useCallback(
    ({ value }: InputChanged<string>) =>
      setOption({ status: value as GameStatusFilter }),
    [setOption]
  );

  const handleRegionChange = useCallback(
    ({ value }: InputChanged<string>) => setOption({ region: value }),
    [setOption]
  );

  const handleGenreChange = useCallback(
    ({ value }: InputChanged<string>) => setOption({ genre: value }),
    [setOption]
  );

  const handleYearChange = useCallback(
    ({ value }: InputChanged<string>) => setOption({ year: value }),
    [setOption]
  );

  const handleQualityProfileChange = useCallback(
    ({ value }: InputChanged<number>) =>
      setOption({ qualityProfileId: Number(value) }),
    [setOption]
  );

  const handleAddedChange = useCallback(
    ({ value }: InputChanged<number>) =>
      setOption({ addedWithinDays: Number(value) }),
    [setOption]
  );

  const handleClearFiltersPress = useCallback(() => {
    setFilterText('');
    setOption({
      platformId: '',
      status: 'all',
      region: '',
      genre: '',
      year: '',
      qualityProfileId: 0,
      addedWithinDays: 0,
    });
  }, [setOption]);

  const handleMoreFiltersPress = useCallback(
    () => setShowMoreFilters((shown) => !shown),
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
        </PageToolbarSection>

        <PageToolbarSection alignContent={align.RIGHT}>
          <PageToolbarButton
            label={translate('Filter')}
            iconName={icons.FILTER}
            isDisabled={!games.length}
            onPress={handleMoreFiltersPress}
          />

          <PageToolbarSeparator />

          <ViewMenu alignMenu={align.RIGHT}>
            <MenuContent>
              <ViewMenuItem
                name="grid"
                selectedView={options.view}
                onPress={handleViewSelect}
              >
                {translate('Grid')}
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
            <div className={styles.filterBar}>
              <TextInput
                className={styles.searchInput}
                name="filterText"
                value={filterText}
                placeholder={translate('FilterLibrary')}
                onChange={handleFilterTextChange}
              />
              <div className={styles.filterSelect}>
                <EnhancedSelectInput
                  name="platformId"
                  value={options.platformId}
                  values={platformOptions}
                  onChange={handlePlatformChange}
                />
              </div>
              <div className={styles.filterSelect}>
                <EnhancedSelectInput
                  name="status"
                  value={options.status as string}
                  values={statusOptions}
                  onChange={handleStatusChange}
                />
              </div>
              {isFiltered ? (
                <Button onPress={handleClearFiltersPress}>
                  {translate('ClearFilters')}
                </Button>
              ) : null}
              <span className={styles.count}>
                {isFetching && !isLoading
                  ? translate('Updating')
                  : translate('CountGamesShown', {
                      count: items.length,
                      total: games.length,
                    })}
              </span>
            </div>

            {showMoreFilters || hasMoreFilters ? (
              <div className={styles.filterBar}>
                {regionOptions.length > 1 ? (
                  <div className={styles.filterSelect}>
                    <EnhancedSelectInput
                      name="region"
                      value={options.region}
                      values={regionOptions}
                      onChange={handleRegionChange}
                    />
                  </div>
                ) : null}
                {genreOptions.length > 1 ? (
                  <div className={styles.filterSelect}>
                    <EnhancedSelectInput
                      name="genre"
                      value={options.genre}
                      values={genreOptions}
                      onChange={handleGenreChange}
                    />
                  </div>
                ) : null}
                {yearOptions.length > 1 ? (
                  <div className={styles.filterSelect}>
                    <EnhancedSelectInput
                      name="year"
                      value={options.year}
                      values={yearOptions}
                      onChange={handleYearChange}
                    />
                  </div>
                ) : null}
                {qualityProfileOptions.length > 2 ? (
                  <div className={styles.filterSelect}>
                    <EnhancedSelectInput
                      name="qualityProfileId"
                      value={options.qualityProfileId}
                      values={qualityProfileOptions}
                      onChange={handleQualityProfileChange}
                    />
                  </div>
                ) : null}
                <div className={styles.filterSelect}>
                  <EnhancedSelectInput
                    name="addedWithinDays"
                    value={options.addedWithinDays}
                    values={addedOptions}
                    onChange={handleAddedChange}
                  />
                </div>
              </div>
            ) : null}

            {items.length ? null : (
              <Alert kind={kinds.INFO}>
                {translate('NoGamesMatchFilters')}
              </Alert>
            )}

            {options.view === 'grid' ? (
              <div className={styles.grid}>
                {items.map((game) => (
                  <Link
                    key={game.id}
                    className={styles.card}
                    to={`/game/${game.titleSlug}`}
                  >
                    <div className={styles.cardPoster}>
                      <GamePoster
                        className={styles.posterImage}
                        images={game.images}
                        size={250}
                      />
                      <span
                        className={`${styles.cardStatus} ${
                          styles[getLibraryStatus(game)]
                        }`}
                        title={libraryStatusLabel(game)}
                      />
                    </div>
                    <div className={styles.cardBody}>
                      <div className={styles.cardTitle} title={game.title}>
                        {game.title}
                      </div>
                      <div className={styles.cardYear}>{game.year || ''}</div>
                      <div className={styles.labels}>
                        <GamePlatformLabels
                          releases={game.platformReleases}
                          short={true}
                        />
                      </div>
                    </div>
                  </Link>
                ))}
              </div>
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
          </>
        ) : null}
      </PageContentBody>
    </PageContent>
  );
}

export default GameIndex;
