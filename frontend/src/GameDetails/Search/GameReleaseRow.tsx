import React, { useCallback, useState } from 'react';
import MatchConfidenceLabel from 'Activity/Queue/MatchConfidenceLabel';
import ProtocolLabel from 'Activity/Queue/ProtocolLabel';
import Icon from 'Components/Icon';
import Label from 'Components/Label';
import Link from 'Components/Link/Link';
import SpinnerIconButton from 'Components/Link/SpinnerIconButton';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import Column from 'Components/Table/Column';
import TableRow from 'Components/Table/TableRow';
import Popover from 'Components/Tooltip/Popover';
import EpisodeLanguages from 'Episode/EpisodeLanguages';
import EpisodeQuality from 'Episode/EpisodeQuality';
import GameRelease from 'Game/GameRelease';
import PlatformName from 'Game/PlatformName';
import { getRegionName } from 'Game/regions';
import { icons, kinds, sizes, tooltipPositions } from 'Helpers/Props';
import { Kind } from 'Helpers/Props/kinds';
import formatAge from 'Utilities/Number/formatAge';
import formatBytes from 'Utilities/Number/formatBytes';
import formatCustomFormatScore from 'Utilities/Number/formatCustomFormatScore';
import translate from 'Utilities/String/translate';
import styles from './GameReleaseRow.css';

interface GameReleaseRowProps {
  release: GameRelease;
  columns: Column[];
  platformReleaseId: number;
  gameTitle: string;
  isGrabbing: boolean;
  isGrabbed: boolean;
  grabError?: string;
  onGrabPress: (release: GameRelease, override: boolean) => void;
}

function GameReleaseRow({
  release,
  columns,
  platformReleaseId,
  gameTitle,
  isGrabbing,
  isGrabbed,
  grabError,
  onGrabPress,
}: GameReleaseRowProps) {
  const [isConfirmOverrideOpen, setIsConfirmOverrideOpen] = useState(false);

  // A release matched to another platform release (or to nothing) can still be grabbed for the one
  // being searched, but only after the user confirms they're overriding the match.
  const needsOverride = release.platformReleaseId !== platformReleaseId;

  const handleGrabPress = useCallback(() => {
    if (needsOverride) {
      setIsConfirmOverrideOpen(true);
    } else {
      onGrabPress(release, false);
    }
  }, [needsOverride, release, onGrabPress]);

  const handleConfirmOverride = useCallback(() => {
    setIsConfirmOverrideOpen(false);
    onGrabPress(release, true);
  }, [release, onGrabPress]);

  const handleCancelOverride = useCallback(() => {
    setIsConfirmOverrideOpen(false);
  }, []);

  const flags = release.flags && release.flags !== 'none' ? release.flags : '';
  const rejections = [...release.rejections];

  let grabKind: Kind = kinds.DEFAULT;

  if (grabError) {
    grabKind = kinds.DANGER;
  } else if (needsOverride) {
    grabKind = kinds.WARNING;
  }

  return (
    <TableRow>
      {columns.map(({ name, isVisible }) => {
        if (!isVisible) {
          return null;
        }

        switch (name) {
          case 'protocol':
            return (
              <TableRowCell key={name}>
                <ProtocolLabel protocol={release.protocol} />
              </TableRowCell>
            );
          case 'age':
            return (
              <TableRowCell
                key={name}
                className={styles.nowrap}
                title={release.publishDate}
              >
                {formatAge(release.age, release.ageHours, release.ageMinutes)}
              </TableRowCell>
            );
          case 'title':
            return (
              <TableRowCell key={name} className={styles.title}>
                {release.infoUrl ? (
                  <Link to={release.infoUrl}>{release.title}</Link>
                ) : (
                  release.title
                )}
                {release.contentType === 'game' ? null : (
                  <Label
                    className={styles.flag}
                    kind={kinds.DANGER}
                    size={sizes.SMALL}
                  >
                    {release.contentType}
                  </Label>
                )}
                {flags ? (
                  <Label
                    className={styles.flag}
                    kind={kinds.WARNING}
                    size={sizes.SMALL}
                  >
                    {flags}
                  </Label>
                ) : null}
              </TableRowCell>
            );
          case 'game':
            return (
              <TableRowCell key={name}>{release.gameTitle ?? '-'}</TableRowCell>
            );
          case 'platform':
            return (
              <TableRowCell key={name}>
                <PlatformName
                  platformId={release.platformId ?? release.parsedPlatformId}
                />
              </TableRowCell>
            );
          case 'regions':
            return (
              <TableRowCell key={name}>
                {release.regions.map(getRegionName).join(', ')}
              </TableRowCell>
            );
          case 'languages':
            return (
              <TableRowCell key={name} className={styles.centered}>
                <EpisodeLanguages languages={release.languages} />
              </TableRowCell>
            );
          case 'size':
            return (
              <TableRowCell key={name} className={styles.nowrap}>
                {release.size > 0 ? formatBytes(release.size) : ''}
              </TableRowCell>
            );
          case 'format':
            return (
              <TableRowCell key={name}>
                {release.format === 'unknown' ? '' : release.format}
              </TableRowCell>
            );
          case 'indexer':
            return (
              <TableRowCell key={name}>
                {release.indexer}
                {release.origin ? (
                  <div className={styles.origin}>{release.origin}</div>
                ) : null}
              </TableRowCell>
            );
          case 'peers':
            return (
              <TableRowCell key={name} className={styles.nowrap}>
                {release.protocol === 'torrent'
                  ? `${release.seeders ?? '?'} / ${release.leechers ?? '?'}`
                  : ''}
              </TableRowCell>
            );
          case 'quality':
            return (
              <TableRowCell key={name} className={styles.centered}>
                <EpisodeQuality quality={release.quality} />
              </TableRowCell>
            );
          case 'customFormatScore':
            return (
              <TableRowCell key={name} className={styles.centered}>
                <span
                  title={release.customFormats.map((f) => f.name).join(', ')}
                >
                  {formatCustomFormatScore(
                    release.customFormatScore,
                    release.customFormats.length
                  )}
                </span>
              </TableRowCell>
            );
          case 'matchConfidence':
            return (
              <TableRowCell key={name}>
                <MatchConfidenceLabel
                  confidence={release.matchConfidence}
                  overridden={release.matchOverridden}
                  requested={true}
                  isMatched={!!release.platformReleaseId}
                  ambiguousCandidates={
                    release.matchAmbiguous ? release.matchCandidates.length : 0
                  }
                />
              </TableRowCell>
            );
          case 'rejections':
            return (
              <TableRowCell key={name} className={styles.centered}>
                {rejections.length ? (
                  <Popover
                    anchor={
                      <Icon
                        name={icons.DANGER}
                        kind={
                          release.temporarilyRejected
                            ? kinds.WARNING
                            : kinds.DANGER
                        }
                      />
                    }
                    title={translate('ReleaseRejected')}
                    body={
                      <ul className={styles.rejectionList}>
                        {rejections.map((rejection) => (
                          <li key={rejection}>{rejection}</li>
                        ))}
                      </ul>
                    }
                    position={tooltipPositions.LEFT}
                  />
                ) : null}
              </TableRowCell>
            );
          case 'actions':
            return (
              <TableRowCell key={name} className={styles.actions}>
                <SpinnerIconButton
                  name={isGrabbed ? icons.DOWNLOADING : icons.DOWNLOAD}
                  kind={grabKind}
                  title={
                    grabError ??
                    (needsOverride
                      ? translate('GrabReleaseOverrideTooltip')
                      : translate('AddToDownloadQueue'))
                  }
                  isSpinning={isGrabbing}
                  isDisabled={isGrabbed}
                  onPress={handleGrabPress}
                />
              </TableRowCell>
            );
          default:
            return null;
        }
      })}

      <ConfirmModal
        isOpen={isConfirmOverrideOpen}
        kind={kinds.WARNING}
        title={translate('OverrideMatch')}
        message={translate('OverrideMatchMessage', {
          title: release.title,
          gameTitle,
        })}
        confirmLabel={translate('Grab')}
        onConfirm={handleConfirmOverride}
        onCancel={handleCancelOverride}
      />
    </TableRow>
  );
}

export default GameReleaseRow;
