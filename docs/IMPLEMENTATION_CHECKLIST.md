# Gamarr implementation checklist

Status of the phased plan. Ticked items are implemented and covered by tests; everything else is still to do.
Gamarr is built from Sonarr (GPL-3.0); upstream copyright and licence notices are retained.

## Phase 0: Repository assessment
- [x] Architecture survey (backend, frontend, datastore, providers, jobs, API)
- [x] Reusable vs TV-specific components identified
- [x] Implementation plan approved
- [x] Architectural decisions recorded (docs/adr)

## Phase 1A: Core transformation
- [x] Game domain models: Game, PlatformRelease, GameFile (multi-part), GameExternalId, regions, release flags
- [x] Migration 219: game tables, platform mappings, metadata source tables
- [x] Platform registry: 41 platforms with IGDB, ScreenScraper, TheGamesDB, EmuDeck and RomM identifiers,
      extensions, archive formats, multi-disc conventions, BIOS files, naming conventions; user overrides
- [x] Metadata source framework: provider definitions, priority, status back-off, rate limiting, timeouts,
      retries, caching, failover, platform-id normalisation, search query parsing ("mario kart n64", "igdb:1074")
- [x] Runtime identity: Gamarr executable, service, process, app-data folder, gamarr.db, gamarr.pid,
      Gamarr__ environment variables, default port 6464 (SSL 6465)
- [x] No calls to Sonarr infrastructure: Sentry opt-in via GAMARR_SENTRY_DSN, in-app updater reports no updates,
      server-side notifications removed, proxy/clock checks use the metadata API, scene-mapping task unscheduled
- [x] Brand: logo (icon, horizontal dark/light/mono, app icon, maskable), favicon, PWA, Windows .ico, macOS .icns
- [x] Design tokens (Styles/Themes/tokens.js), dark default theme, light theme, AA-checked button contrast
- [x] Header, login page, page title, loading messages rebranded
- [x] Remaining TV-only cloud calls removed (1B): SkyHook, services.sonarr.tv scene mappings and daily series, TheXEM,
      MyAnimeList import list; the series refresh task is unscheduled. RetiredSeriesMetadataSource stands in for the
      TV metadata interfaces (it refuses every call, no network) until the TV code goes in 1C
- [ ] Packaging scripts, Debian unit, macOS bundle, Windows installer names (1E)

## Phase 1B: Metadata and library
- [x] IGDB source (Twitch client-credentials, token cache, 401 retry, 4 req/s)
- [x] ScreenScraper source (dev + user credentials, region preference, quota/closed responses as unavailable)
- [x] TheGamesDB source (v1.1 search, box art, cached developer/publisher/genre names)
- [x] Metadata Sources settings UI and API (/api/v1/metadatasource; add, edit, test, priority)
- [x] Game lookup, Add Game flow, duplicate handling (same game + platform + edition is a 409; a new platform joins the game)
- [x] Library (cover grid, compact grid, table, text/platform/status filters, sort), game details (platform
      releases, monitoring, edit, add platform, delete with or without files), scheduled metadata refresh, local covers
- [x] Existing library scan with dry run (Library > Library Scan): <root>/<platform>/<game>, RomM roms/ layouts,
      No-Intro/Redump/TOSEC/GoodTools file-name tags, multi-disc folders, cue/bin and m3u sets, regional variants grouped
      as copies of one game; only an exact title on the same platform matches automatically, ambiguous and unmatched
      games need a choice; import adds the game and records its files; deleting a release never recycles a shared
      platform folder
- [x] Series/season/episode UI routes, sidebar entries and settings links removed
- [ ] V3 series/episode API controllers and the TV backend (parser, decision engine, episode import) go in 1C,
      where the game release pipeline replaces them

Notes:
- Live IGDB and ScreenScraper calls have not been exercised: the fixtures in NzbDrone.Core.Test/Files/GameMetadata are
  synthetic and documented as such. Run a connection test with real credentials before relying on them.
- TheGamesDB keeps one record per game per platform, so a game added from TheGamesDB on two platforms is two lookups;
  Gamarr does not merge different TheGamesDB ids for the same game automatically.
- Scan reports are held in memory: a restart discards the last dry run (scan again).

## Phase 1C-1: Release understanding (ADR 0006)
- [x] Release parser: DAT-style (No-Intro, Redump, TOSEC, GoodTools) and scene names; platform, regions, languages,
      revision, version, disc, edition, image format, flags, release group, naming convention; non-game content
      (soundtracks, manuals, artwork, guides, videos, packs and romsets, BIOS, emulators, cheats, saves, updates, DLC, patches)
- [x] Match engine: exact title or alternative title only, platform must agree (title, indexer category, or the only
      platform), editions, confidence score; never chooses between several candidates; refuses hacks of a game and
      non-game content ("Super Mario 64" never matches "Super Mario 64 DS", "Star Road", the OST or the manual)
- [x] ROM qualities (Bad Dump to Verified Dump) with revisions as upgrades
- [x] Custom format conditions: Region, ROM Flag, Image Format, ROM Revision
- [x] Default custom formats and the Retro Standard / Complete Collector profiles on new installs; profiles from
      before ROM qualities converted (unused Sonarr TV defaults removed)
- [x] Quality profiles in use by platform releases cannot be deleted

## Phase 1C-2: Release acquisition
- [ ] RemoteGame through indexers, decision engine, download clients, queue, history, blocklist, pending releases
- [ ] Search query generation; Newznab/Torznab game categories (platform from category); Prowlarr
- [ ] Decision specifications: match confidence, quality and custom format score, preferred regions and languages,
      variant monitoring, upgrades, size, blocklist, already queued
- [ ] Download client category "gamarr"; RSS sync, scheduled and manual search, interactive search
- [ ] Remove TV acquisition code, TV qualities and the V3 series/episode APIs; profile and quality UI wording for games

## Phase 1D: Import and organisation
- [ ] Safe archive inspection and extraction
- [ ] Format validation, multi-disc grouping, M3U/CUE handling, DAT verification
- [ ] Move/copy/hardlink; EmuDeck, RomM, combined, custom presets
- [ ] RomM integration (heartbeat, scan trigger, platform/ROM lookup)

## Phase 1E: Production readiness
- [ ] Full UI redesign, dashboard
- [ ] Dockerfile (amd64/arm64), Compose, Kubernetes, health endpoint docs
- [ ] End-to-end tests with synthetic ROM fixtures
- [ ] Documentation set and screenshots
- [ ] Dependency upgrades flagged by NuGet audit (MailKit, SixLabors.ImageSharp)
