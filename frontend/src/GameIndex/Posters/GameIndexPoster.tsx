import React from 'react';
import { useSelector } from 'react-redux';
import AppState from 'App/State/AppState';
import Link from 'Components/Link/Link';
import ProgressBar from 'Components/ProgressBar';
import SeriesTagList from 'Components/SeriesTagList';
import Game from 'Game/Game';
import GamePoster from 'Game/GamePoster';
import createUISettingsSelector from 'Store/Selectors/createUISettingsSelector';
import formatDateTime from 'Utilities/Date/formatDateTime';
import getRelativeDate from 'Utilities/Date/getRelativeDate';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import { isGameMonitored } from '../gameIndexFilters';
import { GamePosterOptions } from '../useGameIndexOptions';
import getGameProgress from './getGameProgress';
import styles from './GameIndexPoster.css';

interface GameIndexPosterProps {
  game: Game;
  sortKey: string;
  posterOptions: GamePosterOptions;
  posterWidth: number;
  posterHeight: number;
}

function platformNames(game: Game) {
  return game.platformReleases
    .map((r) => r.platformShortName || r.platformName)
    .join(', ');
}

// One poster in the library, laid out like Sonarr's: the poster, a progress
// bar coloured by library status, then the rows chosen in Options, then a row
// for the sort key when it is not already shown.
function GameIndexPoster({
  game,
  sortKey,
  posterOptions,
  posterWidth,
  posterHeight,
}: GameIndexPosterProps) {
  const {
    detailedProgressBar,
    showTitle,
    showMonitored,
    showQualityProfile,
    showPlatforms,
    showTags,
  } = posterOptions;

  const qualityProfiles = useSelector(
    (state: AppState) => state.settings.qualityProfiles.items
  );
  const { showRelativeDates, shortDateFormat, longDateFormat, timeFormat } =
    useSelector(createUISettingsSelector());

  const { title, titleSlug, images, tags, added, year, statistics } = game;
  const { platformCount, availableCount, progress, kind } =
    getGameProgress(game);

  const qualityProfileName = Array.from(
    new Set(game.platformReleases.map((r) => r.qualityProfileId))
  )
    .map((id) => qualityProfiles.find((p) => p.id === id)?.name)
    .filter(Boolean)
    .join(', ');

  const hasPoster = images.some((i) => i.coverType === 'poster');
  const elementStyle = {
    width: `${posterWidth}px`,
    height: `${posterHeight}px`,
  };

  let sortInfo: React.ReactNode = null;

  if (sortKey === 'year' && year) {
    sortInfo = <div className={styles.title}>{year}</div>;
  } else if (sortKey === 'added' && added) {
    sortInfo = (
      <div
        className={styles.title}
        title={formatDateTime(added, longDateFormat, timeFormat)}
      >
        {translate('Added')}:{' '}
        {getRelativeDate({
          date: added,
          shortDateFormat,
          showRelativeDates,
          timeFormat,
          timeForToday: false,
        })}
      </div>
    );
  } else if (sortKey === 'sizeOnDisk') {
    sortInfo = (
      <div className={styles.title} title={translate('SizeOnDisk')}>
        {formatBytes(statistics.sizeOnDisk)}
      </div>
    );
  } else if (sortKey === 'platforms' && !showPlatforms) {
    sortInfo = (
      <div className={styles.title} title={platformNames(game)}>
        {platformNames(game)}
      </div>
    );
  }

  return (
    <div className={styles.content}>
      <Link
        className={styles.link}
        style={elementStyle}
        to={`/game/${titleSlug}`}
        title={title}
      >
        <GamePoster
          className={styles.posterImage}
          images={images}
          size={250}
          lazy={false}
        />

        {hasPoster ? null : <div className={styles.overlayTitle}>{title}</div>}
      </Link>

      {/* Most games are on one platform, so they are all or nothing: a game
          with nothing in the library fills the bar in its colour (red when
          monitored, orange when not) instead of leaving it empty. */}
      <ProgressBar
        className={styles.progressBar}
        containerClassName={styles.progress}
        progress={progress || 100}
        kind={kind}
        size={detailedProgressBar ? 'medium' : 'small'}
        showText={detailedProgressBar}
        text={`${availableCount} / ${platformCount}`}
        title={translate('GameIndexProgressBarText', {
          availableCount,
          platformCount,
        })}
        width={posterWidth}
      />

      {showTitle ? (
        <div className={styles.title} title={title}>
          {title}
        </div>
      ) : null}

      {showMonitored ? (
        <div className={styles.title}>
          {isGameMonitored(game)
            ? translate('Monitored')
            : translate('Unmonitored')}
        </div>
      ) : null}

      {showQualityProfile && qualityProfileName ? (
        <div className={styles.title} title={translate('QualityProfile')}>
          {qualityProfileName}
        </div>
      ) : null}

      {showPlatforms ? (
        <div className={styles.title} title={platformNames(game)}>
          {platformNames(game)}
        </div>
      ) : null}

      {showTags && tags.length ? (
        <div className={styles.tags}>
          <div className={styles.tagsList}>
            <SeriesTagList tags={tags} />
          </div>
        </div>
      ) : null}

      {sortInfo}
    </div>
  );
}

export default GameIndexPoster;
