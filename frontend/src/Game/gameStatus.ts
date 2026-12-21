import { kinds } from 'Helpers/Props';
import Game, { PlatformRelease } from './Game';

export type LibraryStatus = 'available' | 'partial' | 'missing' | 'unmonitored';

// Summarises a game's platform releases into one library status.
export function getLibraryStatus(game: Game): LibraryStatus {
  const monitored = game.platformReleases.filter((r) => r.monitored);

  if (!monitored.length) {
    return 'unmonitored';
  }

  const available = monitored.filter((r) => r.fileCount > 0).length;

  if (available === monitored.length) {
    return 'available';
  }

  return available ? 'partial' : 'missing';
}

export type ReleaseKind =
  | 'default'
  | 'success'
  | 'primary'
  | 'danger'
  | 'warning';

export function getReleaseKind(release: PlatformRelease): ReleaseKind {
  if (!release.monitored) {
    return kinds.DEFAULT;
  }

  if (release.fileCount > 0) {
    return kinds.SUCCESS;
  }

  switch (release.status) {
    case 'downloading':
    case 'importing':
    case 'searching':
      return kinds.PRIMARY;
    case 'importFailed':
    case 'downloadFailed':
      return kinds.DANGER;
    case 'needsReview':
      return kinds.WARNING;
    default:
      return kinds.DANGER;
  }
}
