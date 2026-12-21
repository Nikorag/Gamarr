import { useCallback, useState } from 'react';
import { SortDirection } from 'Helpers/Props/sortDirections';

export type GameIndexView = 'grid' | 'compact' | 'table';
export type GameStatusFilter =
  | 'all'
  | 'monitored'
  | 'unmonitored'
  | 'missing'
  | 'available';

export interface GameIndexOptions {
  view: GameIndexView;
  sortKey: string;
  sortDirection: SortDirection;
  platformId: string;
  status: GameStatusFilter;
  region: string;
  genre: string;
  year: string;
  qualityProfileId: number;
  addedWithinDays: number;
}

const STORAGE_KEY = 'gamarr.gameIndex';

const defaults: GameIndexOptions = {
  view: 'grid',
  sortKey: 'sortTitle',
  sortDirection: 'ascending',
  platformId: '',
  status: 'all',
  region: '',
  genre: '',
  year: '',
  qualityProfileId: 0,
  addedWithinDays: 0,
};

function load(): GameIndexOptions {
  try {
    const stored = window.localStorage.getItem(STORAGE_KEY);

    return stored
      ? { ...defaults, ...(JSON.parse(stored) as GameIndexOptions) }
      : defaults;
  } catch {
    return defaults;
  }
}

function useGameIndexOptions() {
  const [options, setOptions] = useState<GameIndexOptions>(load);

  const setOption = useCallback((change: Partial<GameIndexOptions>) => {
    setOptions((current) => {
      const next = { ...current, ...change };
      window.localStorage.setItem(STORAGE_KEY, JSON.stringify(next));

      return next;
    });
  }, []);

  return { options, setOption };
}

export default useGameIndexOptions;
