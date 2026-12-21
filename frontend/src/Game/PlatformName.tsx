import React, { useMemo } from 'react';
import { usePlatforms } from './useGames';

interface PlatformNameProps {
  platformId?: string;
  edition?: string;
}

function PlatformName({ platformId, edition }: PlatformNameProps) {
  const { data: platforms } = usePlatforms();

  const name = useMemo(
    () => platforms?.find((p) => p.id === platformId)?.name ?? platformId,
    [platforms, platformId]
  );

  if (!platformId) {
    return null;
  }

  return (
    <>
      {name}
      {edition ? ` (${edition})` : ''}
    </>
  );
}

export default PlatformName;
