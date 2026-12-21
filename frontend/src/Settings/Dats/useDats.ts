import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { request } from 'Game/useGames';
import { ApiError, urlBase } from 'Utilities/Fetch/fetchJson';

export const DATS_KEY = '/api/v1/dat';

export type DatSource = 'other' | 'noIntro' | 'redump' | 'tosec';

export interface Dat {
  id: number;
  name: string;
  description?: string;
  version?: string;
  author?: string;
  homepage?: string;
  source: DatSource;
  platformId?: string;
  platformName?: string;
  fileName: string;
  fromFolder: boolean;
  gameCount: number;
  romCount: number;
  added: string;
}

export interface DatConfig {
  datFolder: string;
}

export function useDats() {
  return useQuery<Dat[], ApiError>({
    queryKey: [DATS_KEY],
    queryFn: ({ signal }) => request<Dat[]>(DATS_KEY, 'GET', undefined, signal),
  });
}

export function useDatConfig() {
  return useQuery<DatConfig, ApiError>({
    queryKey: [DATS_KEY, 'config'],
    queryFn: ({ signal }) =>
      request<DatConfig>(`${DATS_KEY}/config`, 'GET', undefined, signal),
  });
}

export function useSaveDatConfig() {
  const queryClient = useQueryClient();

  return useMutation<DatConfig, ApiError, DatConfig>({
    mutationFn: (config) =>
      request<DatConfig, DatConfig>(`${DATS_KEY}/config`, 'PUT', config),
    onSuccess: (config) => {
      queryClient.setQueryData([DATS_KEY, 'config'], config);
    },
  });
}

// Multipart, so it can't go through request(), which sends JSON.
async function uploadDats(files: File[]) {
  const formData = new FormData();

  files.forEach((file) => formData.append('dat', file, file.name));

  const response = await fetch(urlBase + DATS_KEY, {
    method: 'POST',
    body: formData,
    headers: {
      Accept: 'application/json',
      'X-Api-Key': window.Sonarr.apiKey,
    },
  });

  const text = await response.text();
  let json: { message?: string } | Dat[] | undefined = undefined;

  try {
    json = text ? JSON.parse(text) : undefined;
  } catch {
    json = undefined;
  }

  if (!response.ok) {
    const message =
      json && !Array.isArray(json) && json.message ? json.message : undefined;

    throw new ApiError(
      DATS_KEY,
      response.status,
      response.statusText,
      message ? { message, details: '' } : undefined
    );
  }

  return (json ?? []) as Dat[];
}

export function useUploadDats() {
  const queryClient = useQueryClient();

  return useMutation<Dat[], ApiError, File[]>({
    mutationFn: uploadDats,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: [DATS_KEY] }),
  });
}

export function useSetDatPlatform() {
  const queryClient = useQueryClient();

  return useMutation<Dat, ApiError, { dat: Dat; platformId?: string }>({
    mutationFn: ({ dat, platformId }) =>
      request<Dat, Dat>(`${DATS_KEY}/${dat.id}`, 'PUT', {
        ...dat,
        platformId,
      }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: [DATS_KEY] }),
  });
}

export function useDeleteDat() {
  const queryClient = useQueryClient();

  return useMutation<unknown, ApiError, number>({
    mutationFn: (id) => request(`${DATS_KEY}/${id}`, 'DELETE'),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: [DATS_KEY] }),
  });
}
