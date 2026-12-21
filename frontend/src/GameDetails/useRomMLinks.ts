import { useQuery } from '@tanstack/react-query';
import { request } from 'Game/useGames';
import { ApiError } from 'Utilities/Fetch/fetchJson';

export interface RomMLink {
  serverName: string;
  url: string;
  name: string;
}

// Asks each RomM server under Connect where this release's games are.
function useRomMLinks(platformReleaseId: number, enabled: boolean) {
  return useQuery<RomMLink[], ApiError>({
    queryKey: ['/api/v1/romm/links', platformReleaseId],
    queryFn: ({ signal }) =>
      request<RomMLink[]>(
        `/api/v1/romm/links?platformReleaseId=${platformReleaseId}`,
        'GET',
        undefined,
        signal
      ),
    enabled,
    staleTime: 60 * 1000,
    retry: false,
  });
}

export default useRomMLinks;
