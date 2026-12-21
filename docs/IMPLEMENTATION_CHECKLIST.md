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
- [ ] Remaining TV-only cloud calls (SkyHook series lookup, MyAnimeList list) go with the TV code in 1B/1C
- [ ] Packaging scripts, Debian unit, macOS bundle, Windows installer names (1E)

## Phase 1B: Metadata and library
- [ ] IGDB source (Twitch client-credentials, 4 req/s)
- [ ] ScreenScraper source (dev + user credentials)
- [ ] TheGamesDB source
- [ ] Metadata Sources settings UI and API
- [ ] Game lookup, Add Game flow, duplicate handling
- [ ] Library (cover grid, compact grid, table, filters), game details
- [ ] Existing library scan with dry run
- [ ] Remove series/season/episode UI and APIs

## Phase 1C: Release acquisition
- [ ] Release parser (No-Intro, Redump, TOSEC, GoodTools, scene), region/language/revision/disc detection
- [ ] Match engine with confidence and ambiguity rejection
- [ ] Search query generation; Newznab/Torznab game categories; Prowlarr
- [ ] ROM qualities, custom format conditions, Retro Standard / Complete Collector presets
- [ ] Download client category "gamarr"; RSS, scheduled search, upgrades, blocklist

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
