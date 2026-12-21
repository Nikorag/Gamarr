import { useCallback, useState } from 'react';
import { Region, VariantMonitoring } from 'Game/Game';

export interface AddGameDefaults {
  rootFolderPath: string;
  qualityProfileId: number;
  monitored: boolean;
  variantMonitoring: VariantMonitoring;
  preferredRegions: Region[];
  tags: number[];
  searchOnAdd: boolean;
}

const STORAGE_KEY = 'gamarr.addGameDefaults';

const initialDefaults: AddGameDefaults = {
  rootFolderPath: '',
  qualityProfileId: 0,
  monitored: true,
  variantMonitoring: 'bestOnly',
  preferredRegions: ['usa', 'europe', 'world', 'japan'],
  tags: [],
  searchOnAdd: false,
};

function load(): AddGameDefaults {
  try {
    const stored = window.localStorage.getItem(STORAGE_KEY);

    return stored
      ? { ...initialDefaults, ...(JSON.parse(stored) as AddGameDefaults) }
      : initialDefaults;
  } catch {
    return initialDefaults;
  }
}

// Remembers the last options used to add a game so the next add starts from them.
function useAddGameDefaults() {
  const [defaults, setDefaults] = useState<AddGameDefaults>(load);

  const setDefault = useCallback(
    <K extends keyof AddGameDefaults>(key: K, value: AddGameDefaults[K]) => {
      setDefaults((current) => {
        const next = { ...current, [key]: value };
        window.localStorage.setItem(STORAGE_KEY, JSON.stringify(next));

        return next;
      });
    },
    []
  );

  return { defaults, setDefault };
}

export default useAddGameDefaults;
