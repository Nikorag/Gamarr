import React from 'react';
import { Tag } from 'App/State/TagsAppState';
import Label from 'Components/Label';
import GamePoster from 'Game/GamePoster';
import { kinds } from 'Helpers/Props';
import { SuggestedGame } from './GameSearchInput';
import styles from './GameSearchResult.css';

interface Match {
  key: string;
  refIndex: number;
}

interface GameSearchResultProps extends SuggestedGame {
  match: Match;
}

function GameSearchResult(props: GameSearchResultProps) {
  const { match, title, images, alternativeTitles, ids, tags } = props;

  let alternativeTitle = null;
  let tag: Tag | null = null;

  if (match.key === 'alternativeTitles.title') {
    alternativeTitle = alternativeTitles[match.refIndex];
  } else if (match.key === 'tags.label') {
    tag = tags[match.refIndex];
  }

  return (
    <div className={styles.result}>
      <GamePoster
        className={styles.poster}
        images={images}
        size={250}
        lazy={false}
        overflow={true}
      />

      <div className={styles.titles}>
        <div className={styles.title}>{title}</div>

        {alternativeTitle ? (
          <div className={styles.alternateTitle}>{alternativeTitle.title}</div>
        ) : null}

        {match.key === 'ids' ? (
          <div className={styles.alternateTitle}>{ids[match.refIndex]}</div>
        ) : null}

        {tag ? (
          <div className={styles.tagContainer}>
            <Label key={tag.id} kind={kinds.INFO}>
              {tag.label}
            </Label>
          </div>
        ) : null}
      </div>
    </div>
  );
}

export default GameSearchResult;
