import { useMutation, useQuery } from '@tanstack/react-query';
import { ApiError } from 'Utilities/Fetch/fetchJson';
import { PlatformRelease } from './Game';
import GameRelease, { GrabReleasePayload } from './GameRelease';
import { request } from './useGames';

export const RELEASES_KEY = '/api/v1/release';

// Searching hits every indexer, so it only runs when asked and the results are never reused.
export function useReleaseSearch(platformReleaseId: number, enabled: boolean) {
  return useQuery<GameRelease[], ApiError>({
    queryKey: [RELEASES_KEY, platformReleaseId],
    queryFn: ({ signal }) =>
      request<GameRelease[]>(
        `${RELEASES_KEY}?platformReleaseId=${platformReleaseId}`,
        'GET',
        undefined,
        signal
      ),
    enabled,
    staleTime: 0,
    gcTime: 0,
    retry: false,
    refetchOnWindowFocus: false,
  });
}

export function useGrabRelease() {
  return useMutation<GrabReleasePayload, ApiError, GrabReleasePayload>({
    mutationFn: (payload) =>
      request<GrabReleasePayload, GrabReleasePayload>(
        RELEASES_KEY,
        'POST',
        payload
      ),
  });
}

export interface WantedItem {
  gameId: number;
  gameTitle: string;
  sortTitle: string;
  year: number;
  platformRelease: PlatformRelease;
}

export const WANTED_KEY = '/api/v1/wanted';

export type WantedKind = 'missing' | 'cutoff';

export function useWanted(kind: WantedKind) {
  return useQuery<WantedItem[], ApiError>({
    queryKey: [WANTED_KEY, kind],
    queryFn: ({ signal }) =>
      request<WantedItem[]>(`${WANTED_KEY}/${kind}`, 'GET', undefined, signal),
  });
}

export function useParseRelease(title: string) {
  return useQuery<GameRelease, ApiError>({
    queryKey: ['/api/v1/parse', title],
    queryFn: ({ signal }) =>
      request<GameRelease>(
        `/api/v1/parse?title=${encodeURIComponent(title)}`,
        'GET',
        undefined,
        signal
      ),
    enabled: title.length > 0,
    retry: false,
  });
}
