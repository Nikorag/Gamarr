import { useCallback, useState } from 'react';
import { SortDirection } from 'Helpers/Props/sortDirections';

export type GameIndexView = 'posters' | 'compact' | 'table';
export type PosterSize = 'small' | 'medium' | 'large';

// What the poster view shows under each poster, as in Sonarr's poster options.
export interface GamePosterOptions {
  size: PosterSize;
  detailedProgressBar: boolean;
  showTitle: boolean;
  showMonitored: boolean;
  showQualityProfile: boolean;
  showPlatforms: boolean;
  showTags: boolean;
}

export interface GameIndexOptions {
  view: GameIndexView;
  sortKey: string;
  sortDirection: SortDirection;
  // A predefined filter's key, or a custom filter's id.
  selectedFilterKey: string | number;
  posterOptions: GamePosterOptions;
}

const STORAGE_KEY = 'gamarr.gameIndex';

// Sonarr's poster defaults, plus the platforms row (off).
const defaultPosterOptions: GamePosterOptions = {
  size: 'large',
  detailedProgressBar: false,
  showTitle: false,
  showMonitored: true,
  showQualityProfile: true,
  showPlatforms: false,
  showTags: false,
};

const defaults: GameIndexOptions = {
  view: 'posters',
  sortKey: 'sortTitle',
  sortDirection: 'ascending',
  selectedFilterKey: 'all',
  posterOptions: defaultPosterOptions,
};

const views: GameIndexView[] = ['posters', 'compact', 'table'];

function load(): GameIndexOptions {
  try {
    const stored = window.localStorage.getItem(STORAGE_KEY);

    if (!stored) {
      return defaults;
    }

    // Older versions stored a 'grid' view and one setting per filter; the
    // filters they set are not carried over.
    const parsed = JSON.parse(stored) as Partial<GameIndexOptions>;

    return {
      view: views.includes(parsed.view as GameIndexView)
        ? (parsed.view as GameIndexView)
        : defaults.view,
      sortKey: parsed.sortKey ?? defaults.sortKey,
      sortDirection: parsed.sortDirection ?? defaults.sortDirection,
      selectedFilterKey: parsed.selectedFilterKey ?? defaults.selectedFilterKey,
      posterOptions: { ...defaultPosterOptions, ...parsed.posterOptions },
    };
  } catch {
    return defaults;
  }
}

function save(options: GameIndexOptions) {
  window.localStorage.setItem(STORAGE_KEY, JSON.stringify(options));

  return options;
}

function useGameIndexOptions() {
  const [options, setOptions] = useState<GameIndexOptions>(load);

  const setOption = useCallback((change: Partial<GameIndexOptions>) => {
    setOptions((current) => save({ ...current, ...change }));
  }, []);

  const setPosterOption = useCallback((change: Partial<GamePosterOptions>) => {
    setOptions((current) =>
      save({
        ...current,
        posterOptions: { ...current.posterOptions, ...change },
      })
    );
  }, []);

  return { options, setOption, setPosterOption };
}

export default useGameIndexOptions;
