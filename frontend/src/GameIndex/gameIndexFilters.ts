import {
  CustomFilter,
  Filter,
  FilterBuilderProp,
  PropertyFilter,
} from 'App/State/AppState';
import Game from 'Game/Game';
import { getLibraryStatus, LibraryStatus } from 'Game/gameStatus';
import { getRegionName } from 'Game/regions';
import { FilterType } from 'Helpers/Props/filterTypes';
import getFilterTypePredicate from 'Helpers/Props/getFilterTypePredicate';
import dateFilterPredicate from 'Utilities/Date/dateFilterPredicate';
import translate from 'Utilities/String/translate';

export const CUSTOM_FILTER_TYPE = 'gameIndex';

export function isGameMonitored(game: Game) {
  return game.platformReleases.some((r) => r.monitored);
}

// Released in the region, or a copy from that region is in the library.
function getRegions(game: Game) {
  const regions = new Set<string>();

  for (const release of game.platformReleases) {
    release.regionalReleases.forEach((rr) => regions.add(rr.region));
    release.files.flatMap((f) => f.regions).forEach((r) => regions.add(r));
  }

  return Array.from(regions);
}

// The filters offered in the Filter menu, as Sonarr offers All, Monitored
// Only and so on.
export const filters: Filter[] = [
  {
    key: 'all',
    label: () => translate('All'),
    filters: [],
  },
  {
    key: 'monitored',
    label: () => translate('MonitoredOnly'),
    filters: [{ key: 'monitored', value: [true], type: 'equal' }],
  },
  {
    key: 'unmonitored',
    label: () => translate('UnmonitoredOnly'),
    filters: [{ key: 'monitored', value: [false], type: 'equal' }],
  },
  {
    key: 'missing',
    label: () => translate('MissingGames'),
    filters: [{ key: 'status', value: ['missing', 'partial'], type: 'equal' }],
  },
  {
    key: 'available',
    label: () => translate('Available'),
    filters: [{ key: 'status', value: ['available'], type: 'equal' }],
  },
];

type Predicate = (game: Game, value: unknown, type: FilterType) => boolean;

function valuePredicate(get: (game: Game) => unknown): Predicate {
  return (game, value, type) => getFilterTypePredicate(type)(get(game), value);
}

// How each filter builder field is tested; values come one at a time, and
// arrays of values are combined below.
const filterPredicates: Record<string, Predicate> = {
  title: (game, value, type) => {
    const predicate = getFilterTypePredicate(type);

    return (
      predicate(game.title, value) ||
      (type !== 'notContains' &&
        type !== 'notEqual' &&
        game.alternativeTitles.some((a) => predicate(a.title, value)))
    );
  },
  monitored: (game, value) => isGameMonitored(game) === value,
  status: valuePredicate(getLibraryStatus),
  platforms: valuePredicate((g) => g.platformReleases.map((r) => r.platformId)),
  genres: valuePredicate((g) => g.genres),
  regions: valuePredicate(getRegions),
  developers: valuePredicate((g) => g.developers),
  publishers: valuePredicate((g) => g.publishers),
  year: valuePredicate((g) => g.year),
  qualityProfileId: (game, value, type) => {
    const has = game.platformReleases.some((r) => r.qualityProfileId === value);

    return type === 'notEqual' ? !has : has;
  },
  added: (game, value, type) =>
    dateFilterPredicate(
      game.added,
      value as Parameters<typeof dateFilterPredicate>[1],
      type
    ),
  sizeOnDisk: valuePredicate((g) => g.statistics.sizeOnDisk),
  tags: valuePredicate((g) => g.tags),
};

function options(values: string[]) {
  return Array.from(new Set(values))
    .filter(Boolean)
    .sort((a, b) => a.localeCompare(b))
    .map((v) => ({ id: v, name: v }));
}

const statusKeys: Record<LibraryStatus, string> = {
  available: 'LibraryStatusAvailable',
  partial: 'LibraryStatusPartial',
  missing: 'LibraryStatusMissing',
  unmonitored: 'LibraryStatusUnmonitored',
};

export const filterBuilderProps: FilterBuilderProp<Game>[] = [
  {
    name: 'title',
    label: () => translate('Title'),
    type: 'string',
  },
  {
    name: 'monitored',
    label: () => translate('Monitored'),
    type: 'exact',
    valueType: 'bool',
  },
  {
    name: 'status',
    label: () => translate('Status'),
    type: 'exact',
    optionsSelector: () =>
      (Object.keys(statusKeys) as LibraryStatus[]).map((s) => ({
        id: s,
        name: translate(statusKeys[s]),
      })),
  },
  {
    name: 'platforms',
    label: () => translate('Platforms'),
    type: 'array',
    optionsSelector: (games) => {
      const names = new Map<string, string>();

      games
        .flatMap((g) => g.platformReleases)
        .forEach((r) => names.set(r.platformId, r.platformName));

      return Array.from(names, ([id, name]) => ({ id, name })).sort((a, b) =>
        a.name.localeCompare(b.name)
      );
    },
  },
  {
    name: 'genres',
    label: () => translate('Genres'),
    type: 'array',
    optionsSelector: (games) => options(games.flatMap((g) => g.genres)),
  },
  {
    name: 'regions',
    label: () => translate('Regions'),
    type: 'array',
    optionsSelector: (games) =>
      Array.from(new Set(games.flatMap(getRegions)))
        .map((r) => ({ id: r, name: getRegionName(r) }))
        .sort((a, b) => a.name.localeCompare(b.name)),
  },
  {
    name: 'developers',
    label: () => translate('Developer'),
    type: 'array',
    optionsSelector: (games) => options(games.flatMap((g) => g.developers)),
  },
  {
    name: 'publishers',
    label: () => translate('Publisher'),
    type: 'array',
    optionsSelector: (games) => options(games.flatMap((g) => g.publishers)),
  },
  {
    name: 'year',
    label: () => translate('Year'),
    type: 'number',
  },
  {
    name: 'qualityProfileId',
    label: () => translate('QualityProfile'),
    type: 'exact',
    valueType: 'qualityProfile',
  },
  {
    name: 'added',
    label: () => translate('Added'),
    type: 'date',
    valueType: 'date',
  },
  {
    name: 'sizeOnDisk',
    label: () => translate('SizeOnDisk'),
    type: 'number',
    valueType: 'bytes',
  },
  {
    name: 'tags',
    label: () => translate('Tags'),
    type: 'array',
    valueType: 'tag',
  },
];

function matches(game: Game, filter: PropertyFilter) {
  const { key, value, type = 'equal' } = filter;
  const predicate = filterPredicates[key];

  if (!predicate) {
    return false;
  }

  if (Array.isArray(value)) {
    return type === 'notContains' || type === 'notEqual'
      ? value.every((v) => predicate(game, v, type))
      : value.some((v) => predicate(game, v, type));
  }

  return predicate(game, value, type);
}

// The selected filter's conditions; a custom filter deleted since it was
// selected falls back to All.
export function getSelectedFilters(
  selectedFilterKey: string | number,
  customFilters: CustomFilter[]
): PropertyFilter[] {
  const selected =
    filters.find((f) => f.key === selectedFilterKey) ??
    customFilters.find((f) => f.id === selectedFilterKey);

  return selected ? selected.filters : [];
}

export function filterGames(games: Game[], selected: PropertyFilter[]) {
  if (!selected.length) {
    return games;
  }

  return games.filter((game) => selected.every((f) => matches(game, f)));
}
