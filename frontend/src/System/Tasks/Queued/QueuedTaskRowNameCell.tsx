import React, { useMemo } from 'react';
import { CommandBody } from 'Commands/Command';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import { useGames } from 'Game/useGames';
import sortByProp from 'Utilities/Array/sortByProp';
import translate from 'Utilities/String/translate';
import styles from './QueuedTaskRowNameCell.css';

function formatTitles(titles: string[]) {
  if (!titles) {
    return null;
  }

  if (titles.length > 11) {
    return (
      <span title={titles.join(', ')}>
        {titles.slice(0, 10).join(', ')}, {titles.length - 10} more
      </span>
    );
  }

  return <span>{titles.join(', ')}</span>;
}

export interface QueuedTaskRowNameCellProps {
  commandName: string;
  body: CommandBody;
  clientUserAgent?: string;
}

export default function QueuedTaskRowNameCell(
  props: QueuedTaskRowNameCellProps
) {
  const { commandName, body, clientUserAgent } = props;
  const { data: games = [] } = useGames();

  const titles = useMemo(() => {
    const gameIds = new Set(body.gameIds ?? []);

    return games
      .filter((g) => gameIds.has(g.id))
      .sort(sortByProp('sortTitle'))
      .map((g) => g.title);
  }, [games, body.gameIds]);

  return (
    <TableRowCell>
      <span className={styles.commandName}>
        {commandName}
        {titles.length ? <span> - {formatTitles(titles)}</span> : null}
      </span>

      {clientUserAgent ? (
        <span
          className={styles.userAgent}
          title={translate('TaskUserAgentTooltip')}
        >
          {translate('From')}: {clientUserAgent}
        </span>
      ) : null}
    </TableRowCell>
  );
}
