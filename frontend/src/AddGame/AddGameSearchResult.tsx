import React, { useCallback, useState } from 'react';
import Label from 'Components/Label';
import Link from 'Components/Link/Link';
import { GameLookup } from 'Game/Game';
import GamePoster from 'Game/GamePoster';
import { kinds, sizes } from 'Helpers/Props';
import translate from 'Utilities/String/translate';
import AddGameModal from './AddGameModal';
import styles from './AddGameSearchResult.css';

const sourceNames: Record<string, string> = {
  igdb: 'IGDB',
  screenscraper: 'ScreenScraper',
  thegamesdb: 'TheGamesDB',
  steam: 'Steam',
  rawg: 'RAWG',
};

interface AddGameSearchResultProps {
  game: GameLookup;
}

function AddGameSearchResult({ game }: AddGameSearchResultProps) {
  const {
    title,
    year,
    overview,
    images,
    platforms,
    developers,
    genres,
    source,
    url,
    gameId,
  } = game;

  const [isModalOpen, setIsModalOpen] = useState(false);

  const handlePress = useCallback(() => setIsModalOpen(true), []);
  const handleModalClose = useCallback(() => setIsModalOpen(false), []);

  const handleSourceLinkPress = useCallback((event: React.SyntheticEvent) => {
    event.stopPropagation();
  }, []);

  const allInLibrary =
    gameId != null &&
    platforms.length > 0 &&
    platforms.every((p) => p.inLibrary);

  return (
    <div className={styles.searchResult}>
      <Link className={styles.underlay} onPress={handlePress} />

      <div className={styles.overlay}>
        <div className={styles.poster}>
          <GamePoster
            className={styles.posterImage}
            images={images}
            size={250}
            lazy={false}
          />
        </div>

        <div className={styles.content}>
          <div className={styles.titleRow}>
            <span className={styles.title}>{title}</span>
            {year ? <span className={styles.year}>({year})</span> : null}

            {gameId == null ? null : (
              <Label kind={allInLibrary ? kinds.SUCCESS : kinds.INFO}>
                {allInLibrary
                  ? translate('InLibrary')
                  : translate('PartlyInLibrary')}
              </Label>
            )}

            {url ? (
              <Link
                className={styles.sourceLink}
                to={url}
                onPress={handleSourceLinkPress}
              >
                {sourceNames[source] ?? source}
              </Link>
            ) : null}
          </div>

          <div className={styles.meta}>
            {[developers.join(', '), genres.slice(0, 3).join(', ')]
              .filter(Boolean)
              .join(' · ')}
          </div>

          <div className={styles.platforms}>
            {platforms.map((platform) => (
              <Label
                key={platform.platformId}
                kind={platform.inLibrary ? kinds.SUCCESS : kinds.DEFAULT}
                size={sizes.MEDIUM}
                title={platform.sourcePlatformName}
              >
                {platform.platformName}
              </Label>
            ))}

            {platforms.length ? null : (
              <Label kind={kinds.WARNING} size={sizes.MEDIUM}>
                {translate('NoSupportedPlatforms')}
              </Label>
            )}
          </div>

          {overview ? <div className={styles.overview}>{overview}</div> : null}
        </div>
      </div>

      <AddGameModal
        isOpen={isModalOpen}
        game={game}
        onModalClose={handleModalClose}
      />
    </div>
  );
}

export default AddGameSearchResult;
