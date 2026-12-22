# API

Gamarr has an HTTP JSON API. The web interface uses it for everything, so anything you can do in the interface you
can do through the API.

- `/api/v1/...` is Gamarr's own API for games, platforms, releases, the queue, history and other game features.
- `/api/v3/...` is the part of Sonarr's API that Gamarr keeps for settings and system screens (indexers, download
  clients, connections, profiles, configuration, commands, health, logs, backups). Sonarr's TV endpoints (series,
  episodes, calendar and so on) have been removed.

The examples use `http://localhost:6464` and `YOUR_API_KEY`. If you set a URL base (**Settings > General > URL
Base**), put it before `/api`, for example `http://localhost:6464/gamarr/api/v1/game`.

## Authentication

Every API request needs your API key, from **Settings > General > Security > API Key** (or `ApiKey` in `config.xml`,
or the `Gamarr__Auth__ApiKey` environment variable). Send it in one of these ways:

- the `X-Api-Key` header (preferred);
- the `apikey` query parameter, for example `?apikey=YOUR_API_KEY`;
- an `Authorization: Bearer YOUR_API_KEY` header.

```sh
curl -H "X-Api-Key: YOUR_API_KEY" http://localhost:6464/api/v3/system/status
```

Treat the key like a password: it gives full control of Gamarr. If it leaks, reset it in **Settings > General**.

### Unauthenticated endpoints

- `GET /ping` (and `HEAD /ping`) answers without authentication and is meant for health checks. The Docker image's
  health check uses it.
- `/initialize.json` is used by the web interface when it starts. It is internal and not part of the API.

## Gamarr API (`/api/v1`)

Ids in paths are numbers unless noted. `{id}` routes on resources that have them follow the usual pattern:
`GET /api/v1/<resource>/{id}`.

### Games and platforms

| Route | Verbs | Purpose |
| --- | --- | --- |
| `/api/v1/game` | GET, POST | List games (optional `platformId`); add a game |
| `/api/v1/game/{id}` | GET, PUT, DELETE | Get, update or delete a game (`deleteFiles=true` also deletes its files) |
| `/api/v1/game/slug/{titleSlug}` | GET | Get a game by its title slug |
| `/api/v1/game/lookup` | GET | Search the metadata sources: `term=mario kart n64` or `term=igdb:1074` |
| `/api/v1/platformrelease` | GET | List platform releases (optional `gameId`) |
| `/api/v1/platformrelease/{id}` | GET, PUT, DELETE | Get, update or delete a game's release on one platform (`deleteFiles=true` to delete files) |
| `/api/v1/platformrelease/monitor` | PUT | Set monitoring for several platform releases: `{"ids": [1, 2], "monitored": true}` |
| `/api/v1/component` | GET | The base game, updates and DLC of a game (`gameId`) or a platform release (`platformReleaseId`), with their files |
| `/api/v1/component/monitor` | PUT | Monitor DLC or updates: `{"ids": [5], "monitored": true}`. The base game is monitored through its platform release |
| `/api/v1/platform` | GET | List the platform registry |
| `/api/v1/platform/{id}` | GET | Get one platform by its string id, for example `n64` |
| `/api/v1/metadatasource` | GET, POST | List or add metadata sources |
| `/api/v1/metadatasource/{id}` | GET, PUT, DELETE | Get, update or delete a metadata source |
| `/api/v1/metadatasource/schema` | GET | The available sources and their fields |
| `/api/v1/metadatasource/test`, `/testall` | POST | Test one source (body: the source) or all of them |
| `/api/v1/metadatasource/bulk` | PUT, DELETE | Edit or delete several sources |

To add a game, look it up first and post the source and id you picked:

```sh
curl -H "X-Api-Key: YOUR_API_KEY" \
  "http://localhost:6464/api/v1/game/lookup?term=igdb:1074"

curl -X POST -H "X-Api-Key: YOUR_API_KEY" -H "Content-Type: application/json" \
  -d '{
        "source": "igdb",
        "sourceId": "1074",
        "platforms": [{ "platformId": "n64" }],
        "monitored": true,
        "qualityProfileId": 1,
        "rootFolderPath": "/roms",
        "searchOnAdd": false
      }' \
  http://localhost:6464/api/v1/game
```

Adding the same game, platform and edition again returns `409 Conflict`. Adding the same game on a new platform adds
that platform to the existing game.

### Releases and search

| Route | Verbs | Purpose |
| --- | --- | --- |
| `/api/v1/release` | GET | Interactive search for one platform release (`platformReleaseId`), or the indexers' recent feeds when it is left out |
| `/api/v1/release` | POST | Grab a release from the last search (body: a result from GET). Set `shouldOverride` and `overridePlatformReleaseId` to grab a release that is ambiguous, below the threshold or unmatched for a platform release you choose |
| `/api/v1/release/push` | POST | Push a release found elsewhere: `title`, `downloadUrl` or `magnetUrl`, `protocol`, `publishDate`, and optionally `indexer` or `indexerId`. It goes through the same matching and decisions as RSS sync |
| `/api/v1/parse` | GET | Parse and match a release title: `title=...` |
| `/api/v1/wanted/missing` | GET | Monitored platform releases with no file |
| `/api/v1/wanted/cutoff` | GET | Monitored platform releases below their profile's cutoff |

Search results are cached briefly; grab soon after searching, or search again if you get "Couldn't find requested
release in cache".

```sh
curl -H "X-Api-Key: YOUR_API_KEY" \
  "http://localhost:6464/api/v1/release?platformReleaseId=12"
```

### Queue, history and blocklist

| Route | Verbs | Purpose |
| --- | --- | --- |
| `/api/v1/queue` | GET | The queue, paged (`page`, `pageSize`, `sortKey`, `sortDirection`). Filters: `gameIds`, `platformIds`, `protocol`, `status`, `quality`, `languages`; `includeUnknownGameItems=true` to include downloads Gamarr did not grab |
| `/api/v1/queue/{id}` | DELETE | Remove an item: `removeFromClient`, `blocklist`, `skipRedownload`, `changeCategory` |
| `/api/v1/queue/bulk` | DELETE | Remove several items (body: `{"ids": [...]}`, same query options) |
| `/api/v1/queue/details` | GET | Queue items for a game (`gameId`) or platform releases (`platformReleaseIds`) |
| `/api/v1/queue/status` | GET | Counts and status for the sidebar badge |
| `/api/v1/queue/grab/{id}` | POST | Grab a pending (delayed) release now |
| `/api/v1/queue/grab/bulk` | POST | Grab several pending releases |
| `/api/v1/manualimport` | GET | What a download (`downloadId`) or folder (`folder`) holds for a platform release (`platformReleaseId`) |
| `/api/v1/manualimport` | POST | Import it: `downloadId` or `sourcePath`, `platformReleaseId`, optionally `setNames` (which copies), `componentId` (import them as the base game or one DLC instead of reading it from the names) and `transfer` |
| `/api/v1/history` | GET | History, paged, with filters |
| `/api/v1/history/since` | GET | History since `date`, optional `eventType` |
| `/api/v1/history/game` | GET | History for `gameId`, optional `platformReleaseId` and `eventType` |
| `/api/v1/history/failed/{id}` | POST | Mark a grab as failed (blocklists it and, if set, searches again) |
| `/api/v1/blocklist` | GET | The blocklist, paged; filters `gameIds`, `protocols` |
| `/api/v1/blocklist/{id}` | DELETE | Remove one entry |
| `/api/v1/blocklist/bulk` | DELETE | Remove several entries (body: `{"ids": [...]}`) |

```sh
curl -H "X-Api-Key: YOUR_API_KEY" \
  "http://localhost:6464/api/v1/queue?page=1&pageSize=20"
```

### Library scan, DATs and RomM

| Route | Verbs | Purpose |
| --- | --- | --- |
| `/api/v1/libraryscan` | GET | The last library scan report for `rootFolderPath` (reports are kept in memory and lost on restart) |
| `/api/v1/dat` | GET | List DAT files |
| `/api/v1/dat` | POST | Upload `.dat`/`.xml` files or zipped packs (multipart form) |
| `/api/v1/dat/{id}` | PUT, DELETE | Change a DAT (for example its platform) or delete it |
| `/api/v1/dat/config` | GET, PUT | DAT settings, such as the watched DAT folder |
| `/api/v1/romm/links` | GET | "Open in RomM" links for a `platformReleaseId` |

```sh
curl -X POST -H "X-Api-Key: YOUR_API_KEY" \
  -F "file=@/path/to/your.dat" \
  http://localhost:6464/api/v1/dat
```

## Retained Sonarr endpoints (`/api/v3`)

These work as in Sonarr's v3 API:

| Route | Purpose |
| --- | --- |
| `/api/v3/indexer` | Indexers (also `/schema`, `/test`, `/testall`, `/bulk`) |
| `/api/v3/downloadclient` | Download clients (same sub-routes) |
| `/api/v3/notification` | Connections, including RomM (same sub-routes) |
| `/api/v3/remotepathmapping` | Remote path mappings |
| `/api/v3/rootfolder` | Root folders |
| `/api/v3/qualityprofile`, `/api/v3/qualitydefinition` | Quality profiles and ROM quality definitions |
| `/api/v3/customformat` | Custom formats |
| `/api/v3/delayprofile`, `/api/v3/releaseprofile` | Delay and release profiles |
| `/api/v3/tag`, `/api/v3/tag/detail` | Tags |
| `/api/v3/config/host`, `/config/ui`, `/config/indexer`, `/config/downloadclient`, `/config/mediamanagement` | Settings pages. `config/indexer` holds the match confidence threshold, search query templates and scheduled search interval |
| `POST /api/v3/config/mediamanagement/virusscan/test` | Tests a clamd connection: body `{ "virusScanHost", "virusScanPort", "virusScanMethod" }`; returns `{ "isValid", "message" }` (400 when it fails). The virus scanning settings themselves are part of `config/mediamanagement` |
| `/api/v3/command` | Start and follow background commands (see below) |
| `/api/v3/health` | Current health check results |
| `/api/v3/system/status` | Version, paths and runtime information |
| `/api/v3/system/task` | Scheduled tasks |
| `/api/v3/system/backup` | Backups |
| `/api/v3/log`, `/api/v3/log/file` | Logs |
| `/api/v3/diskspace`, `/api/v3/filesystem` | Disk space and the folder browser |

### Commands

Searches, refreshes, scans and verification run as commands. Post the command name and its options to
`/api/v3/command`, then poll `GET /api/v3/command/{id}` for its status.

| Name | Options |
| --- | --- |
| `GameSearch` | `platformReleaseIds` |
| `DlcSearch` | `componentIds` (DLC to search for) |
| `UpdateSearch` | `platformReleaseIds` |
| `MissingGameSearch` | none |
| `CutoffUnmetGameSearch` | none |
| `RssSync` | none |
| `RefreshGame` | `gameIds` (empty: all games due a refresh) |
| `LibraryScan` | `rootFolderPath` |
| `VerifyGameFiles` | `gameIds` and/or `platformIds` (empty: every file) |
| `RefreshDatFolder` | none |

```sh
curl -X POST -H "X-Api-Key: YOUR_API_KEY" -H "Content-Type: application/json" \
  -d '{"name": "GameSearch", "platformReleaseIds": [12]}' \
  http://localhost:6464/api/v3/command
```

## OpenAPI

There is no OpenAPI description of the `/api/v1` API yet. The file `src/Sonarr.Api.V3/openapi.json` in the repository
is Sonarr's own v3 description: it still lists the removed TV endpoints and doesn't describe Gamarr, so don't rely on
it. The tables above are the reference.

## Live updates

The web interface receives changes over SignalR at `/signalr/messages`, authenticated with the same API key. It is
meant for the interface; use polling for scripts.
