# Architecture

Gamarr is a fork of Sonarr v5. It keeps Sonarr's host, provider framework, scheduler, indexer and download client
integrations, queue, history and notifications, and replaces the TV domain with a game domain. This page explains
how the pieces fit together and where to find them. The reasons behind the main choices are in the
[architecture decision records](adr/).

## Process model

Gamarr runs as a single .NET 8 process:

- An ASP.NET Core host (`src/NzbDrone.Host`) serves the REST APIs, the built frontend (`_output/UI`) and a
  SignalR hub at `/signalr/messages`.
- Background work runs in the same process: a command queue and a scheduler (`src/NzbDrone.Core/Jobs`) run RSS
  sync, scheduled searches, metadata refresh, download monitoring, DAT folder refresh, health checks, housekeeping
  and backups.
- Data is stored in SQLite (`gamarr.db` in the data folder, next to `config.xml`). The PostgreSQL support
  inherited from Sonarr (the `Postgres*` settings) is still in the code and CI runs the unit tests against
  PostgreSQL, but the deployment examples and documentation use SQLite.
- The React frontend talks to the REST APIs and listens on SignalR for changes (commands, queue, games, health),
  so pages update without polling.

```mermaid
flowchart LR
    Browser["Browser<br/>React + TypeScript"]
    subgraph Gamarr["Gamarr process (.NET 8)"]
        Host["ASP.NET Core host<br/>/api/v1, /api/v3, /api/v5, /ping"]
        Hub["SignalR hub<br/>/signalr/messages"]
        Core["NzbDrone.Core<br/>services, commands, scheduler"]
        DB[("SQLite<br/>gamarr.db")]
    end
    Meta["IGDB / ScreenScraper / TheGamesDB"]
    Idx["Newznab / Torznab indexers"]
    DL["Download clients"]
    RomM["RomM"]
    FS["Library and download folders"]

    Browser -- REST --> Host
    Hub -- events --> Browser
    Host --> Core
    Core --> Hub
    Core --> DB
    Core --> Meta
    Core --> Idx
    Core --> DL
    Core --> RomM
    Core --> FS
```

Gamarr makes no calls to Sonarr's infrastructure ([ADR 0004](adr/0004-no-upstream-services.md)): no Sentry unless
`GAMARR_SENTRY_DSN` is set, no update checks against Sonarr's servers, and no server-side notifications.

## Solution layout

The solution is `src/Sonarr.sln`. Internal project, assembly and namespace names stay `Sonarr.*` and
`NzbDrone.*`; only what users and operators see is called Gamarr (executables, service, app-data folder, database,
environment variables, UI). Renaming thousands of files would hide the functional changes and make upstream fixes
impossible to merge ([ADR 0001](adr/0001-keep-internal-names.md)).

| Project (folder)              | What it holds |
|-------------------------------|---------------|
| `NzbDrone.Console`            | The console entry point. Builds as `Gamarr` (`Gamarr.Console.exe` on Windows). |
| `NzbDrone`                    | The Windows tray application, also built as `Gamarr`. |
| `NzbDrone.Host`               | ASP.NET Core startup, dependency injection, authentication, SignalR registration. |
| `NzbDrone.Core`               | Domain and services: games, platforms, metadata, parsing, decisions, indexers, download clients, import, verification, notifications, database. |
| `NzbDrone.Common`             | Shared infrastructure: HTTP client, disk access, processes, environment and startup arguments. |
| `Gamarr.Api.V1`               | Gamarr's own REST API under `/api/v1` (games, platforms, platform releases, lookup, metadata sources, releases, queue, history, blocklist, wanted, parse, manual import, library scan, DATs, RomM). |
| `Sonarr.Api.V3`               | Upstream API kept for the retained settings and system screens (indexers, download clients, notifications, profiles, custom formats, root folders, tags, config, system, logs, health, commands). |
| `Sonarr.Api.V5`               | Upstream v5 endpoints that are still used (logs, update settings). |
| `Sonarr.Http`                 | Controller base classes, authentication, serving the frontend. |
| `NzbDrone.SignalR`            | The SignalR message hub. |
| `NzbDrone.Mono`, `NzbDrone.Windows` | Platform-specific code (loaded at runtime on Linux/macOS and Windows). |
| `NzbDrone.Update`             | The updater assembly (`Sonarr.Update`). Gamarr's in-app updater reports no updates; Gamarr is updated through its image or package. |
| `*.Test`, `NzbDrone.Test.Common` | Unit and integration tests and test helpers. |

## Game domain

The domain lives in `src/NzbDrone.Core/Games`, with the platform registry in `src/NzbDrone.Core/Platforms`
([ADR 0003](adr/0003-game-domain.md)).

- **Game** (`Game.cs`): the work, independent of platform: title, alternative titles, overview, year, developers,
  publishers, genres, game modes, franchises, images, tags. It is identified by the metadata source and id it was
  added from (`MetadataSource`, `MetadataId`).
- **GameExternalId** (`GameExternalId.cs`): the game's ids in other sources.
- **PlatformRelease** (`PlatformRelease.cs`): a game on one platform. This is the unit you monitor, search,
  download and organise. It holds the platform id, edition, regional releases, monitoring, variant monitoring,
  preferred regions and languages, quality profile, root folder, path and status (`GameStatus`: Missing,
  Downloading, Available, DownloadFailed and others).
- **VariantMonitoring** (`VariantMonitoring.cs`): how many copies to keep: the best only, one per preferred
  region, or all variants.
- **GameFile** (`GameFile.cs`): one complete copy of a platform release in the library. A copy can have several
  parts (`GameFilePart`: discs, cue/bin tracks, an m3u playlist) that are always kept together; `RelativePath` is
  the entry point. Each part stores its size, disc number, CRC32, MD5 and SHA-1. The file also records regions,
  languages, revision, edition, ROM flags, quality, the release it came from and its verification label.
- **Platform registry** (`Platforms/platforms.json`, `PlatformRegistry.cs`): platforms are not database rows. The
  registry ships with the application and describes 51 platforms: names and alternative names, manufacturer,
  provider ids per metadata source (IGDB, ScreenScraper, TheGamesDB, RAWG and Steam number platforms differently), EmuDeck folder,
  RomM slug, file and archive extensions, multi-disc convention, BIOS files and naming conventions.
  `PlatformMappings` in the database stores per-install folder overrides.

```mermaid
erDiagram
    Game ||--o{ PlatformRelease : "is released on"
    Game ||--o{ GameExternalId : "has ids in"
    PlatformRelease ||--o{ GameFile : "has copies"
    GameFile ||--|{ GameFilePart : "made of"
    PlatformRelease }o--|| QualityProfile : "uses"
    PlatformRelease }o..|| Platform : "platform id (registry, not a table)"
```

## Metadata framework

Metadata sources are in `src/NzbDrone.Core/GameMetadata`. They use Sonarr's provider framework
(`ThingiProvider`), the same one indexers and download clients use, so they are configured, tested and ordered
from the UI (Settings > Metadata Sources, `/api/v1/metadatasource`).

- `IGameMetadataSource` is the contract: a `SourceKey` ("igdb"), `Search` and `GetGame`.
- `GameMetadataSourceBase<TSettings>` provides the shared plumbing: a per-source rate limit shared by every
  thread, request timeouts, bounded retries for transient failures, and status back-off when a source keeps
  failing.
- Implementations: `Igdb`, `ScreenScraper`, `TheGamesDb`, `Rawg`, `Steam`.
- `GameLookupService` searches the enabled sources in priority order, falls over to the next one when a source is
  unavailable, caches results (searches for 30 minutes, games for 6 hours) and normalises each source's platform
  ids through the platform registry.
- `GameSearchQuery` parses what the user typed: a plain title, a title with a platform ("mario kart n64") or an
  id lookup ("igdb:1074").

The scheduled `RefreshGameCommand` refreshes game metadata every 12 hours.

## Acquisition pipeline

Sonarr's single acquisition pipeline was converted from TV episodes to games rather than duplicated
([ADR 0006](adr/0006-acquisition-pipeline.md)).

```mermaid
flowchart LR
    A["Indexers<br/>RSS sync / search"] --> B["Release parser<br/>GameReleaseParser"]
    B --> C["Match engine<br/>GameReleaseMatcher"]
    C --> D["Decision engine<br/>DownloadDecisionMaker"]
    D -->|approved, unambiguous| E["Download client"]
    D -->|ambiguous or rejected| I["Interactive search<br/>(manual override)"]
    I --> E
    E --> F["Tracked downloads<br/>queue"]
    F --> G["Import<br/>GameImportService"]
    G --> H["Library + verification<br/>+ RomM scan"]
```

1. **Indexers** (`src/NzbDrone.Core/Indexers`, Newznab and Torznab): RSS sync and searches. Search queries
   come from `IndexerSearch` (`GameSearchCriteria`, `SearchQueryBuilder`), which fills the configurable templates
   (`{Title}`, `{Platform}`, `{PlatformShort}`, `{Region}`, `{Year}`) and uses the per-platform Newznab/Torznab
   categories from the registry.
2. **Parser** (`Games/Releases/GameReleaseParser.cs`, `RomQualityParser.cs`): reads DAT-style (No-Intro, Redump,
   TOSEC, GoodTools) and scene release names into a `ParsedGameRelease`: title, platform, regions, languages,
   revision, version, disc, edition, image format, flags, group, and whether it is non-game content
   (soundtrack, manual, BIOS, pack and so on).
3. **Match engine** (`Games/Releases/GameReleaseMatcher.cs`): matches the parsed release to a library game and
   platform release by exact title or alternative title, with the platform agreeing. It returns a confidence and
   never chooses between several candidates. `RemoteGameBuilder` produces the `RemoteGame` (parsed release, matched
   game and platform release, indexer release) that the rest of the pipeline uses.
4. **Decision engine** (`src/NzbDrone.Core/DecisionEngine`): specifications decide whether a `RemoteGame` can be
   grabbed: match confidence (`MatchConfidenceSpecification`, threshold set under Settings > Indexers, default
   80%, never below 50%), quality and custom format score, unwanted region, upgrades, size, blocklist, queue,
   delay and release profiles. Only unambiguous matches at or above the threshold are grabbed automatically.
5. **Download clients** (`src/NzbDrone.Core/Download/Clients`): Sonarr's clients, using the "gamarr" category by
   default.
6. **Tracked downloads** (`Download/TrackedDownloads`, `CompletedDownloadService.cs`): the queue. Gamarr reads only
   downloads in its category. A download it did not grab is imported automatically only on an unambiguous,
   above-threshold match, and is never removed or blocklisted. Blackhole downloads are linked to their grab by
   title.
7. **Import**: see below. History, blocklist and pending releases are keyed by game and platform release.

## Import and layouts

Import lives in `src/NzbDrone.Core/Games/Import` ([ADR 0007](adr/0007-import-and-layouts.md)).

- `GameImportService` imports completed downloads and manual imports (`ManualImportService`).
- `ArchiveHandling` and `Archives/` inspect archives (zip, 7z, rar) with SharpCompress before anything is written,
  rejecting path traversal, links, encrypted entries and archives over the entry, size or compression-ratio
  limits. Archives are kept when the platform's emulators load them and they hold one ROM, otherwise extracted into
  a staging folder on the destination volume.
- `GameFileSets` and `DiscSheets` group multi-disc sets, cue/gdi/ccd sheets and their tracks, and m3u playlists,
  validate them and write `.m3u` files for multi-disc sets on playlist platforms.
- `FileHasher` records CRC32, MD5 and SHA-1 for every part.
- Files are moved, copied or hardlinked depending on the download (hardlink or copy while a torrent seeds).
  Upgrades send the replaced copy to the recycle bin.
- `LibraryLayout` and `GamePathBuilder` decide the platform folder per root folder: EmuDeck, RomM, Combined or a
  custom template with the tokens `{PlatformId}`, `{PlatformName}`, `{PlatformShortName}`, `{EmuDeckFolder}`,
  `{RomMSlug}` and `{Manufacturer}`.

The library scan (`Games/LibraryScan`) reads an existing collection with the same file-set code and
`RomFileNameParser`, produces a report (a dry run), and imports the games you confirm. Reports are kept in memory.

## Verification

DAT verification lives in `src/NzbDrone.Core/Games/Verification`
([ADR 0008](adr/0008-dat-verification-and-romm.md)).

- `DatParser` reads Logiqx XML (DTDs ignored, no external entities) and ClrMamePro DATs, with size and entry limits.
- `DatService` stores uploaded DATs and those found in a watched DAT folder (`RefreshDatFolderCommand`, daily and
  on demand). `DatPlatformMatcher` recognises the platform from the DAT name.
- `GameFileVerificationService` compares file hashes with the platform's DATs (SHA-1, then MD5, then CRC32 with
  size) on import, after DAT changes and on request, and stores a label: Verified, Bad dump, Not in DAT or Not
  checked. Labels never block or remove anything, and they are not used in scoring.

Gamarr ships and downloads no DAT files.

## Notifications and RomM

Notifications are Sonarr's Connect providers (`src/NzbDrone.Core/Notifications`), with game events: grab, import,
upgrade, game added, game deleted, health, manual interaction. Custom scripts receive `Gamarr_*` environment
variables.

RomM (`Notifications/RomM`) is a Connect provider rather than a separate integration:

- `RomMProxy` calls RomM's API with a client API token (RomM 5.4 or later).
- After imports and upgrades it queues the changed platform folders and sends one quick scan per
  download-processing cycle. Deleting a game's files triggers a full scan.
- `RomMLinkService` finds a file in RomM by platform folder and file name for the "Open in RomM" links
  (`/api/v1/romm`).

## Frontend

The frontend is in `frontend/src`: React and TypeScript, built with webpack into `_output/UI`.

- Routes are in `frontend/src/App/AppRoutes.tsx` and the sidebar in
  `frontend/src/Components/Page/Sidebar/PageSidebar.tsx`.
- Gamarr's own screens use [TanStack Query](https://tanstack.com/query) (react-query) hooks against `/api/v1`:
  library (`GameIndex`), game details (`GameDetails`), Add Game (`AddGame`), Library Scan (`LibraryScan`), Wanted
  (`GameWanted`), manual import (`ManualImport`), DAT files (`Settings/Dats`). The hooks are next to the screens,
  for example `Game/useGames.ts` and `Game/useReleases.ts`.
- Screens kept from Sonarr use the Redux store (`frontend/src/Store`): settings, system, and the queue, history and
  blocklist, whose Redux actions now call `/api/v1`.
- SignalR messages (`Components/SignalRListener.tsx`) update both the react-query cache and the Redux store.
- UI text comes from `src/NzbDrone.Core/Localization/Core/en.json` through `translate()`.
- The look is Sonarr's layout with the Gamarr logo and purple accents; colours are defined in
  `frontend/src/Styles/Themes`.

## Database and migrations

Migrations are in `src/NzbDrone.Core/Datastore/Migration` and run on start-up.

- Gamarr uses its own app-data folder and `gamarr.db`. It never opens or upgrades a Sonarr database, so a Sonarr
  install on the same machine is not touched ([ADR 0002](adr/0002-database-baseline.md)).
- Gamarr's migrations sit on top of the inherited Sonarr migrations: 219 adds the game tables, platform mappings
  and metadata source tables; 220 recreates history, blocklist, pending releases and download history for games
  and drops the TV tables; 221 adds library layouts; 222 adds DAT files.
- ADR 0002 plans to squash the migration history into a single Gamarr baseline before the first release. That has
  not been done yet.

## Decision records

- [0001: Keep internal project and namespace names](adr/0001-keep-internal-names.md)
- [0002: Database baseline](adr/0002-database-baseline.md)
- [0003: Game domain](adr/0003-game-domain.md)
- [0004: No calls to Sonarr services](adr/0004-no-upstream-services.md)
- [0005: Default port 6464](adr/0005-port.md)
- [0006: One acquisition pipeline, converted to games](adr/0006-acquisition-pipeline.md)
- [0007: Import, archives and library layouts](adr/0007-import-and-layouts.md)
- [0008: DAT verification and RomM](adr/0008-dat-verification-and-romm.md)
- [0009: Container image, deployment and image resizing](adr/0009-deployment.md)
