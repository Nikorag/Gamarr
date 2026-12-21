import { Platform } from 'Game/Game';
import { LibraryLayout } from 'typings/RootFolder';
import translate from 'Utilities/String/translate';

export const CUSTOM_PLATFORM_FOLDER_TOKENS = [
  '{PlatformId}',
  '{PlatformName}',
  '{PlatformShortName}',
  '{EmuDeckFolder}',
  '{RomMSlug}',
  '{Manufacturer}',
];

export function getLibraryLayoutOptions() {
  return [
    { key: 'emuDeck', value: translate('LibraryLayoutEmuDeck') },
    { key: 'romM', value: translate('LibraryLayoutRomM') },
    { key: 'combined', value: translate('LibraryLayoutCombined') },
    { key: 'custom', value: translate('LibraryLayoutCustom') },
  ];
}

export function getLibraryLayoutName(layout: LibraryLayout) {
  return (
    getLibraryLayoutOptions().find((option) => option.key === layout)?.value ??
    layout
  );
}

// Mirrors GamePathBuilder.ValidateCustomTemplate, so the preview never shows a folder the server would refuse.
export function isValidCustomPlatformFolder(template: string | undefined) {
  if (!template || !template.trim()) {
    return false;
  }

  const tokens = template.match(/\{[a-z]+\}/gi) ?? [];

  if (!tokens.length) {
    return false;
  }

  const known = CUSTOM_PLATFORM_FOLDER_TOKENS.map((t) => t.toLowerCase());

  if (tokens.some((token) => !known.includes(token.toLowerCase()))) {
    return false;
  }

  if (/^([a-z]:|[/\\])/i.test(template)) {
    return false;
  }

  return !template
    .split(/[/\\]/)
    .some((segment) => segment.trim() === '..' || segment.trim() === '.');
}

function clean(segment: string) {
  return segment
    .replace(/[<>:"/\\|?*]/g, ' ')
    .replace(/\s{2,}/g, ' ')
    .trim()
    .replace(/[. ]+$/, '');
}

function tokenValue(token: string, platform: Platform) {
  switch (token.toLowerCase()) {
    case 'platformid':
      return platform.id;
    case 'platformname':
      return platform.name;
    case 'platformshortname':
      return platform.shortName || platform.name;
    case 'emudeckfolder':
      return platform.emuDeckFolder || platform.id;
    case 'rommslug':
      return platform.romMSlug || platform.id;
    case 'manufacturer':
      return platform.manufacturer ?? '';
    default:
      return '';
  }
}

// The same rules as GamePathBuilder on the server; the server checks the template again when it is saved.
export function getPlatformFolder(
  layout: LibraryLayout,
  customPlatformFolder: string | undefined,
  platform: Platform
) {
  const emuDeck = platform.emuDeckFolder || platform.id;
  const romM = platform.romMSlug || platform.id;

  switch (layout) {
    case 'romM':
      return `roms/${romM}`;
    case 'combined':
      return `roms/${emuDeck}`;
    case 'custom':
      return (customPlatformFolder ?? '')
        .split(/[/\\]/)
        .map((segment) =>
          clean(
            segment.replace(/\{([a-z]+)\}/gi, (_match, token: string) =>
              tokenValue(token, platform)
            )
          )
        )
        .filter((segment) => segment.length > 0)
        .join('/');
    default:
      return emuDeck;
  }
}
