import React, { useMemo } from 'react';
import Link from 'Components/Link/Link';
import { useGames } from './useGames';

interface GameTitleLinkProps {
  gameId?: number;
  title?: string;
  fallback?: string;
}

// Links to a game's page by id; activity rows carry the id and title but not the slug.
function GameTitleLink({ gameId, title, fallback }: GameTitleLinkProps) {
  const { data: games } = useGames();

  const game = useMemo(
    () => games?.find((g) => g.id === gameId),
    [games, gameId]
  );

  if (!game) {
    return <>{title ?? fallback ?? ''}</>;
  }

  return <Link to={`/game/${game.titleSlug}`}>{game.title}</Link>;
}

export default GameTitleLink;
