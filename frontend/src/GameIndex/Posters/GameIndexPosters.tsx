import React from 'react';
import { useSelector } from 'react-redux';
import AppState from 'App/State/AppState';
import Game from 'Game/Game';
import useMeasure from 'Helpers/Hooks/useMeasure';
import dimensions from 'Styles/Variables/dimensions';
import { GamePosterOptions, PosterSize } from '../useGameIndexOptions';
import GameIndexPoster from './GameIndexPoster';
import styles from './GameIndexPosters.css';

const columnPadding = parseInt(dimensions.seriesIndexColumnPadding);
const columnPaddingSmallScreen = parseInt(
  dimensions.seriesIndexColumnPaddingSmallScreen
);

// Sonarr's sizing: columns at most 182px wide (172px on a phone), then one,
// two or three more columns for large, medium and small posters. A phone
// gets three large posters to a row.
const ADDITIONAL_COLUMN_COUNT: Record<PosterSize, number> = {
  small: 3,
  medium: 2,
  large: 1,
};

interface GameIndexPostersProps {
  items: Game[];
  sortKey: string;
  posterOptions: GamePosterOptions;
}

function GameIndexPosters({
  items,
  sortKey,
  posterOptions,
}: GameIndexPostersProps) {
  const isSmallScreen = useSelector(
    (state: AppState) => state.app.dimensions.isSmallScreen
  );
  const [measureRef, { width }] = useMeasure();

  const maximumColumnWidth = isSmallScreen ? 172 : 182;
  const columns = Math.floor(width / maximumColumnWidth);
  const columnWidth =
    width % maximumColumnWidth === 0
      ? maximumColumnWidth
      : Math.floor(
          width / (columns + ADDITIONAL_COLUMN_COUNT[posterOptions.size])
        );
  const columnCount = Math.max(Math.floor(width / columnWidth), 1);
  const padding = isSmallScreen ? columnPaddingSmallScreen : columnPadding;
  const posterWidth = columnWidth - padding * 2;
  const posterHeight = Math.ceil((250 / 170) * posterWidth);

  return (
    <div
      ref={measureRef}
      className={styles.grid}
      style={{
        gridTemplateColumns: `repeat(${columnCount}, ${columnWidth}px)`,
      }}
    >
      {width
        ? items.map((game) => (
            <div key={game.id} className={styles.cell}>
              <GameIndexPoster
                game={game}
                sortKey={sortKey}
                posterOptions={posterOptions}
                posterWidth={posterWidth}
                posterHeight={posterHeight}
              />
            </div>
          ))
        : null}
    </div>
  );
}

export default GameIndexPosters;
