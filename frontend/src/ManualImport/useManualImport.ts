import { useMutation, useQuery } from '@tanstack/react-query';
import { request } from 'Game/useGames';
import { ApiError } from 'Utilities/Fetch/fetchJson';
import getQueryString from 'Utilities/Fetch/getQueryString';
import { ManualImportPayload, ManualImportSource } from './ManualImport';

export const MANUAL_IMPORT_KEY = '/api/v1/manualimport';

export function useManualImportSource(
  downloadId: string | undefined,
  folder: string | undefined,
  platformReleaseId: number | undefined,
  enabled: boolean
) {
  return useQuery<ManualImportSource, ApiError>({
    queryKey: [MANUAL_IMPORT_KEY, downloadId, folder, platformReleaseId],
    queryFn: ({ signal }) =>
      request<ManualImportSource>(
        `${MANUAL_IMPORT_KEY}${getQueryString({
          downloadId,
          folder,
          platformReleaseId,
        })}`,
        'GET',
        undefined,
        signal
      ),
    enabled,
    // The files on disk change as downloads finish; always read them again.
    staleTime: 0,
    gcTime: 0,
    retry: false,
  });
}

export function useManualImport() {
  return useMutation<{ commandId: number }, ApiError, ManualImportPayload>({
    mutationFn: (payload) => request(MANUAL_IMPORT_KEY, 'POST', payload),
  });
}
