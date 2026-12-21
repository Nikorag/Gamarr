import React from 'react';
import FieldSet from 'Components/FieldSet';
import EpisodeFormats from 'Episode/EpisodeFormats';
import EpisodeLanguages from 'Episode/EpisodeLanguages';
import EpisodeQuality from 'Episode/EpisodeQuality';
import GameRelease from 'Game/GameRelease';
import GameTitleLink from 'Game/GameTitleLink';
import PlatformName from 'Game/PlatformName';
import { getRegionName } from 'Game/regions';
import translate from 'Utilities/String/translate';
import ParseResultItem from './ParseResultItem';
import styles from './ParseResult.css';

interface ParseResultProps {
  item: GameRelease;
}

function ParseResult({ item }: ParseResultProps) {
  const flags = item.flags && item.flags !== 'none' ? item.flags : '';

  return (
    <div>
      <FieldSet legend={translate('Release')}>
        <ParseResultItem title={translate('ReleaseTitle')} data={item.title} />
        <ParseResultItem
          title={translate('GameTitle')}
          data={item.parsedTitle ?? '-'}
        />
        <ParseResultItem
          title={translate('ReleaseGroup')}
          data={item.releaseGroup ?? '-'}
        />
      </FieldSet>

      <FieldSet legend={translate('GameInfo')}>
        <div className={styles.container}>
          <div className={styles.column}>
            <ParseResultItem
              title={translate('Platform')}
              data={
                item.parsedPlatformId ? (
                  <PlatformName platformId={item.parsedPlatformId} />
                ) : (
                  '-'
                )
              }
            />
            <ParseResultItem
              title={translate('Region')}
              data={item.regions.map(getRegionName).join(', ') || '-'}
            />
            <ParseResultItem
              title={translate('Edition')}
              data={item.edition ?? '-'}
            />
            <ParseResultItem
              title={translate('Disc')}
              data={item.discNumber || '-'}
            />
          </div>

          <div className={styles.column}>
            <ParseResultItem
              title={translate('ContentType')}
              data={item.contentType}
            />
            <ParseResultItem title={translate('Flags')} data={flags || '-'} />
            <ParseResultItem
              title={translate('Format')}
              data={item.format === 'unknown' ? '-' : item.format}
            />
            <ParseResultItem
              title={translate('DumpConvention')}
              data={item.convention === 'unknown' ? '-' : item.convention}
            />
          </div>
        </div>
      </FieldSet>

      <FieldSet legend={translate('Quality')}>
        <div className={styles.container}>
          <div className={styles.column}>
            <ParseResultItem
              title={translate('Quality')}
              data={<EpisodeQuality quality={item.quality} />}
            />
            <ParseResultItem
              title={translate('Revision')}
              data={item.revision ?? item.version ?? '-'}
            />
          </div>

          <div className={styles.column}>
            <ParseResultItem
              title={translate('Languages')}
              data={
                item.languages.length ? (
                  <EpisodeLanguages languages={item.languages} />
                ) : (
                  '-'
                )
              }
            />
          </div>
        </div>
      </FieldSet>

      <FieldSet legend={translate('Match')}>
        <ParseResultItem
          title={translate('Game')}
          data={
            item.gameId ? (
              <GameTitleLink gameId={item.gameId} title={item.gameTitle} />
            ) : (
              '-'
            )
          }
        />
        <ParseResultItem
          title={translate('Platform')}
          data={
            item.platformId ? (
              <PlatformName platformId={item.platformId} />
            ) : (
              '-'
            )
          }
        />
        <ParseResultItem
          title={translate('MatchConfidence')}
          data={item.platformReleaseId ? `${item.matchConfidence}%` : '-'}
        />
        <ParseResultItem
          title={translate('Rejections')}
          data={
            item.matchRejections.length ? item.matchRejections.join('; ') : '-'
          }
        />
      </FieldSet>

      <FieldSet legend={translate('CustomFormats')}>
        <div className={styles.container}>
          <div className={styles.column}>
            <ParseResultItem
              title={translate('CustomFormats')}
              data={
                item.customFormats.length ? (
                  <EpisodeFormats formats={item.customFormats} />
                ) : (
                  '-'
                )
              }
            />
          </div>

          <div className={styles.column}>
            <ParseResultItem
              title={translate('CustomFormatScore')}
              data={item.platformReleaseId ? item.customFormatScore : '-'}
            />
          </div>
        </div>
      </FieldSet>
    </div>
  );
}

export default ParseResult;
