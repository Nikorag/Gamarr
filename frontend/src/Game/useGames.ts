import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ApiError, urlBase } from 'Utilities/Fetch/fetchJson';
import getQueryString from 'Utilities/Fetch/getQueryString';
import Game, {
  AddGamePayload,
  GameComponent,
  GameLookup,
  Platform,
  PlatformRelease,
} from './Game';
import { LibraryScanReport } from './LibraryScan';

// Gamarr's own resources are served under /api/v1.
export const GAMES_KEY = '/api/v1/game';
export const PLATFORMS_KEY = '/api/v1/platform';
export const LIBRARY_SCAN_KEY = '/api/v1/libraryscan';

type Error = ApiError;

export async function request<T, TData = unknown>(
  path: string,
  method: 'GET' | 'POST' | 'PUT' | 'DELETE' = 'GET',
  body?: TData,
  signal?: AbortSignal
): Promise<T> {
  const response = await fetch(urlBase + path, {
    method,
    signal,
    body: body === undefined ? undefined : JSON.stringify(body),
    headers: {
      Accept: 'application/json',
      'Content-Type': 'application/json',
      'X-Api-Key': window.Sonarr.apiKey,
    },
  });

  const text = await response.text();
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  let json: any = undefined;

  try {
    json = text ? JSON.parse(text) : undefined;
  } catch {
    json = undefined;
  }

  if (!response.ok) {
    // Validation failures come back as an array of { propertyName, errorMessage }.
    const message = Array.isArray(json)
      ? json.map((failure) => failure.errorMessage).join(' ')
      : json?.message;

    throw new ApiError(
      path,
      response.status,
      response.statusText,
      message ? { message, details: '' } : undefined
    );
  }

  return json as T;
}

export function useGames() {
  return useQuery<Game[], Error>({
    queryKey: [GAMES_KEY],
    queryFn: ({ signal }) =>
      request<Game[]>(GAMES_KEY, 'GET', undefined, signal),
  });
}

export function useGame(titleSlug: string) {
  return useQuery<Game, Error>({
    queryKey: [GAMES_KEY, 'slug', titleSlug],
    queryFn: ({ signal }) =>
      request<Game>(
        `${GAMES_KEY}/slug/${encodeURIComponent(titleSlug)}`,
        'GET',
        undefined,
        signal
      ),
  });
}

export function usePlatforms() {
  return useQuery<Platform[], Error>({
    queryKey: [PLATFORMS_KEY],
    queryFn: ({ signal }) =>
      request<Platform[]>(PLATFORMS_KEY, 'GET', undefined, signal),
    staleTime: 5 * 60 * 1000,
  });
}

export interface PlatformFolders {
  emuDeckFolder: string;
  romMSlug: string;
}

// Folder name overrides for the EmuDeck and RomM layouts; a blank name returns to the built-in one.
export function useSetPlatformFolders(platformId: string) {
  const queryClient = useQueryClient();

  return useMutation<Platform, Error, PlatformFolders>({
    mutationFn: (folders) =>
      request<Platform, PlatformFolders>(
        `${PLATFORMS_KEY}/${platformId}/folders`,
        'PUT',
        folders
      ),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: [PLATFORMS_KEY] });
    },
  });
}

export function useGameLookup(term: string) {
  return useQuery<GameLookup[], Error>({
    queryKey: [`${GAMES_KEY}/lookup`, term],
    queryFn: ({ signal }) =>
      request<GameLookup[]>(
        `${GAMES_KEY}/lookup${getQueryString({ term })}`,
        'GET',
        undefined,
        signal
      ),
    enabled: !!term,
    refetchOnWindowFocus: false,
    retry: false,
  });
}

function useInvalidateGames() {
  const queryClient = useQueryClient();

  return () => {
    queryClient.invalidateQueries({ queryKey: [GAMES_KEY] });
    queryClient.invalidateQueries({ queryKey: [`${GAMES_KEY}/lookup`] });
    queryClient.invalidateQueries({ queryKey: [PLATFORMS_KEY] });
  };
}

export function useAddGame() {
  const invalidate = useInvalidateGames();

  return useMutation<Game, Error, AddGamePayload>({
    mutationFn: (payload) =>
      request<Game, AddGamePayload>(GAMES_KEY, 'POST', payload),
    onSuccess: invalidate,
  });
}

export function useUpdateGame() {
  const invalidate = useInvalidateGames();

  return useMutation<Game, Error, Game>({
    mutationFn: (game) =>
      request<Game, Game>(`${GAMES_KEY}/${game.id}`, 'PUT', game),
    onSuccess: invalidate,
  });
}

export function useDeleteGame() {
  const invalidate = useInvalidateGames();

  return useMutation<unknown, Error, { id: number; deleteFiles: boolean }>({
    mutationFn: ({ id, deleteFiles }) =>
      request(`${GAMES_KEY}/${id}${getQueryString({ deleteFiles })}`, 'DELETE'),
    onSuccess: invalidate,
  });
}

export function useUpdatePlatformRelease() {
  const invalidate = useInvalidateGames();

  return useMutation<PlatformRelease, Error, PlatformRelease>({
    mutationFn: (release) =>
      request<PlatformRelease, PlatformRelease>(
        `/api/v1/platformrelease/${release.id}`,
        'PUT',
        release
      ),
    onSuccess: invalidate,
  });
}

export function useSetPlatformReleasesMonitored() {
  const invalidate = useInvalidateGames();

  return useMutation<unknown, Error, { ids: number[]; monitored: boolean }>({
    mutationFn: (payload) =>
      request('/api/v1/platformrelease/monitor', 'PUT', payload),
    onSuccess: invalidate,
  });
}

export const COMPONENTS_KEY = '/api/v1/component';

// The base game, updates and DLC of one platform release.
export function useComponents(platformReleaseId: number, enabled: boolean) {
  return useQuery<GameComponent[], Error>({
    queryKey: [COMPONENTS_KEY, platformReleaseId],
    queryFn: ({ signal }) =>
      request<GameComponent[]>(
        `${COMPONENTS_KEY}${getQueryString({ platformReleaseId })}`,
        'GET',
        undefined,
        signal
      ),
    enabled,
  });
}

export function useSetComponentsMonitored() {
  const queryClient = useQueryClient();

  return useMutation<unknown, Error, { ids: number[]; monitored: boolean }>({
    mutationFn: (payload) =>
      request(`${COMPONENTS_KEY}/monitor`, 'PUT', payload),
    onSuccess: () =>
      queryClient.invalidateQueries({ queryKey: [COMPONENTS_KEY] }),
  });
}

export function useDeletePlatformRelease() {
  const invalidate = useInvalidateGames();

  return useMutation<unknown, Error, { id: number; deleteFiles: boolean }>({
    mutationFn: ({ id, deleteFiles }) =>
      request(
        `/api/v1/platformrelease/${id}${getQueryString({ deleteFiles })}`,
        'DELETE'
      ),
    onSuccess: invalidate,
  });
}

// The last scan of a root folder, or null when it has not been scanned since Gamarr started.
export function useLibraryScanReport(rootFolderPath: string) {
  return useQuery<LibraryScanReport | null, Error>({
    queryKey: [LIBRARY_SCAN_KEY, rootFolderPath],
    enabled: !!rootFolderPath,
    queryFn: async ({ signal }) => {
      try {
        return await request<LibraryScanReport>(
          `${LIBRARY_SCAN_KEY}${getQueryString({ rootFolderPath })}`,
          'GET',
          undefined,
          signal
        );
      } catch (error) {
        if (error instanceof ApiError && error.statusCode === 404) {
          return null;
        }

        throw error;
      }
    },
  });
}
