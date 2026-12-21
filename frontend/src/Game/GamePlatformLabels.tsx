import React from 'react';
import Label from 'Components/Label';
import { sizes } from 'Helpers/Props';
import translate from 'Utilities/String/translate';
import { PlatformRelease } from './Game';
import { getReleaseKind } from './gameStatus';
import { getStatusName } from './regions';

interface GamePlatformLabelsProps {
  releases: PlatformRelease[];
  short?: boolean;
}

function GamePlatformLabels({
  releases,
  short = false,
}: GamePlatformLabelsProps) {
  return (
    <>
      {releases.map((release) => (
        <Label
          key={release.id}
          kind={getReleaseKind(release)}
          size={sizes.SMALL}
          outline={!release.monitored}
          title={`${release.platformName}${
            release.edition ? ` (${release.edition})` : ''
          }: ${
            release.monitored
              ? getStatusName(
                  release.fileCount > 0 ? 'available' : release.status
                )
              : translate('Unmonitored')
          }`}
        >
          {short ? release.platformShortName : release.platformName}
        </Label>
      ))}
    </>
  );
}

export default GamePlatformLabels;
