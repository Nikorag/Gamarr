import { EnhancedSelectInputValue } from 'Components/Form/Select/EnhancedSelectInput';
import translate from 'Utilities/String/translate';
import { GameStatus, Region, VariantMonitoring } from './Game';

// Persisted region names (camelCase of NzbDrone.Core.Games.Region) with display names.
const regionNames: Record<Region, string> = {
  world: 'World',
  usa: 'USA',
  europe: 'Europe',
  japan: 'Japan',
  asia: 'Asia',
  australia: 'Australia',
  brazil: 'Brazil',
  canada: 'Canada',
  china: 'China',
  france: 'France',
  germany: 'Germany',
  hongKong: 'Hong Kong',
  italy: 'Italy',
  korea: 'Korea',
  netherlands: 'Netherlands',
  spain: 'Spain',
  sweden: 'Sweden',
  taiwan: 'Taiwan',
  unitedKingdom: 'United Kingdom',
  russia: 'Russia',
  scandinavia: 'Scandinavia',
  portugal: 'Portugal',
  poland: 'Poland',
  greece: 'Greece',
  denmark: 'Denmark',
  finland: 'Finland',
  norway: 'Norway',
  mexico: 'Mexico',
  latinAmerica: 'Latin America',
  india: 'India',
  newZealand: 'New Zealand',
};

export function getRegionName(region: Region) {
  return regionNames[region] ?? translate('Unknown');
}

export function getRegionOptions(): EnhancedSelectInputValue<string>[] {
  return Object.entries(regionNames).map(([key, value]) => ({ key, value }));
}

export function getVariantMonitoringOptions(): EnhancedSelectInputValue<string>[] {
  return [
    { key: 'bestOnly', value: translate('VariantMonitoringBestOnly') },
    {
      key: 'preferredRegions',
      value: translate('VariantMonitoringPreferredRegions'),
    },
    { key: 'allVariants', value: translate('VariantMonitoringAllVariants') },
  ];
}

export function getVariantMonitoringName(value: VariantMonitoring) {
  return (
    getVariantMonitoringOptions().find((o) => o.key === value)?.value ?? value
  );
}

const statusKeys: Record<GameStatus, string> = {
  missing: 'GameStatusMissing',
  searching: 'GameStatusSearching',
  downloading: 'GameStatusDownloading',
  importing: 'GameStatusImporting',
  available: 'GameStatusAvailable',
  upgradeAvailable: 'GameStatusUpgradeAvailable',
  unmonitored: 'GameStatusUnmonitored',
  importFailed: 'GameStatusImportFailed',
  downloadFailed: 'GameStatusDownloadFailed',
  needsReview: 'GameStatusNeedsReview',
};

export function getStatusName(status: GameStatus) {
  return translate(statusKeys[status] ?? 'Unknown');
}
