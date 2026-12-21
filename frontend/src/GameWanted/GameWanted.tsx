import React, { useCallback, useMemo } from 'react';
import { useDispatch, useSelector } from 'react-redux';
import * as commandNames from 'Commands/commandNames';
import Alert from 'Components/Alert';
import Link from 'Components/Link/Link';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import PageToolbarButton from 'Components/Page/Toolbar/PageToolbarButton';
import PageToolbarSection from 'Components/Page/Toolbar/PageToolbarSection';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import TableRow from 'Components/Table/TableRow';
import { useGames } from 'Game/useGames';
import { useWanted, WantedKind } from 'Game/useReleases';
import { icons, kinds } from 'Helpers/Props';
import { executeCommand } from 'Store/Actions/commandActions';
import createCommandExecutingSelector from 'Store/Selectors/createCommandExecutingSelector';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';

interface GameWantedProps {
  kind: WantedKind;
}

const columns: Column[] = [
  { name: 'game', label: () => translate('Game'), isVisible: true },
  { name: 'platform', label: () => translate('Platform'), isVisible: true },
  { name: 'edition', label: () => translate('Edition'), isVisible: true },
  { name: 'year', label: () => translate('Year'), isVisible: true },
  { name: 'size', label: () => translate('SizeOnDisk'), isVisible: true },
];

// Monitored platform releases with no files (missing) or whose files are all below the cutoff.
function GameWanted({ kind }: GameWantedProps) {
  const dispatch = useDispatch();
  const { data, isFetching, error } = useWanted(kind);
  const { data: games } = useGames();

  const commandName =
    kind === 'missing'
      ? commandNames.MISSING_GAME_SEARCH
      : commandNames.CUTOFF_UNMET_GAME_SEARCH;

  const isSearching = useSelector(createCommandExecutingSelector(commandName));

  const slugs = useMemo(
    () => new Map((games ?? []).map((g) => [g.id, g.titleSlug])),
    [games]
  );

  const handleSearchAllPress = useCallback(() => {
    dispatch(executeCommand({ name: commandName }));
  }, [dispatch, commandName]);

  const items = data ?? [];

  return (
    <PageContent
      title={
        kind === 'missing' ? translate('Missing') : translate('CutoffUnmet')
      }
    >
      <PageToolbar>
        <PageToolbarSection>
          <PageToolbarButton
            label={translate('SearchAll')}
            iconName={icons.SEARCH}
            isSpinning={isSearching}
            isDisabled={!items.length}
            onPress={handleSearchAllPress}
          />
        </PageToolbarSection>
      </PageToolbar>

      <PageContentBody>
        {isFetching && !data ? <LoadingIndicator /> : null}

        {error ? <Alert kind={kinds.DANGER}>{error.message}</Alert> : null}

        {data && !items.length ? (
          <Alert kind={kinds.INFO}>
            {kind === 'missing'
              ? translate('NoMissingGames')
              : translate('NoCutoffUnmetGames')}
          </Alert>
        ) : null}

        {items.length ? (
          <Table columns={columns}>
            <TableBody>
              {items.map((item) => {
                const slug = slugs.get(item.gameId);

                return (
                  <TableRow key={item.platformRelease.id}>
                    <TableRowCell>
                      {slug ? (
                        <Link to={`/game/${slug}`}>{item.gameTitle}</Link>
                      ) : (
                        item.gameTitle
                      )}
                    </TableRowCell>
                    <TableRowCell>
                      {item.platformRelease.platformName}
                    </TableRowCell>
                    <TableRowCell>
                      {item.platformRelease.edition ?? ''}
                    </TableRowCell>
                    <TableRowCell>{item.year || ''}</TableRowCell>
                    <TableRowCell>
                      {item.platformRelease.sizeOnDisk
                        ? formatBytes(item.platformRelease.sizeOnDisk)
                        : '-'}
                    </TableRowCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
        ) : null}
      </PageContentBody>
    </PageContent>
  );
}

export function GameMissing() {
  return <GameWanted kind="missing" />;
}

export function GameCutoffUnmet() {
  return <GameWanted kind="cutoff" />;
}
