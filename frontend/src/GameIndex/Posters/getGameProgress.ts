import Game from 'Game/Game';
import { Kind } from 'Helpers/Props/kinds';

export interface GameProgress {
  platformCount: number;
  availableCount: number;
  progress: number;
  kind: Extract<Kind, 'success' | 'purple' | 'danger' | 'warning'>;
}

// Sonarr's progress bar, counted in platforms: green when every counted
// platform is in the library, purple while one is downloading or importing,
// red when monitored platforms are missing and orange when the missing ones
// are not monitored. Monitored platforms are counted; when none are
// monitored, all of them are.
export default function getGameProgress(game: Game): GameProgress {
  const monitored = game.platformReleases.filter((r) => r.monitored);
  const counted = monitored.length ? monitored : game.platformReleases;
  const platformCount = counted.length;
  const availableCount = counted.filter((r) => r.fileCount > 0).length;
  const progress = platformCount ? (availableCount / platformCount) * 100 : 100;

  const isDownloading = game.platformReleases.some(
    (r) => r.status === 'downloading' || r.status === 'importing'
  );

  let kind: GameProgress['kind'] = 'warning';

  if (isDownloading) {
    kind = 'purple';
  } else if (progress === 100) {
    kind = 'success';
  } else if (monitored.length) {
    kind = 'danger';
  }

  return { platformCount, availableCount, progress, kind };
}
