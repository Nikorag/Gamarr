import classNames from 'classnames';
import React, { useContext } from 'react';
import ColorImpairedContext from 'App/ColorImpairedContext';
import DescriptionList from 'Components/DescriptionList/DescriptionList';
import DescriptionListItem from 'Components/DescriptionList/DescriptionListItem';
import Game from 'Game/Game';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import { isGameMonitored } from './gameIndexFilters';
import styles from './GameIndexFooter.css';

interface GameIndexFooterProps {
  items: Game[];
}

// Sonarr's index footer: what the progress bar colours mean, and totals for
// the games shown.
function GameIndexFooter({ items }: GameIndexFooterProps) {
  const enableColorImpairedMode = useContext(ColorImpairedContext);

  const count = items.length;
  const monitored = items.filter(isGameMonitored).length;
  const platforms = items.reduce((n, g) => n + g.platformReleases.length, 0);
  const files = items.reduce((n, g) => n + g.statistics.fileCount, 0);
  const totalFileSize = items.reduce((n, g) => n + g.statistics.sizeOnDisk, 0);

  const legend: [string, string][] = [
    [styles.available, 'GameIndexFooterAvailable'],
    [styles.missingMonitored, 'GameIndexFooterMissingMonitored'],
    [styles.missingUnmonitored, 'GameIndexFooterMissingUnmonitored'],
    [styles.downloading, 'GameIndexFooterDownloading'],
  ];

  return (
    <div className={styles.footer}>
      <div>
        {legend.map(([className, label]) => (
          <div key={label} className={styles.legendItem}>
            <div
              className={classNames(
                className,
                enableColorImpairedMode && 'colorImpaired'
              )}
            />
            <div>{translate(label)}</div>
          </div>
        ))}
      </div>

      <div className={styles.statistics}>
        <DescriptionList>
          <DescriptionListItem title={translate('Games')} data={count} />
          <DescriptionListItem
            title={translate('Monitored')}
            data={monitored}
          />
          <DescriptionListItem
            title={translate('Unmonitored')}
            data={count - monitored}
          />
        </DescriptionList>

        <DescriptionList>
          <DescriptionListItem
            title={translate('Platforms')}
            data={platforms}
          />
          <DescriptionListItem title={translate('Files')} data={files} />
          <DescriptionListItem
            title={translate('TotalFileSize')}
            data={formatBytes(totalFileSize)}
          />
        </DescriptionList>
      </div>
    </div>
  );
}

export default GameIndexFooter;
