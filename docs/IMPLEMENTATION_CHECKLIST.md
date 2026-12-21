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
- [x] V3 series/episode API controllers and the TV backend (parser, decision engine, episode import) removed in 1C-2,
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
- [x] RemoteGame through indexers, decision engine, download clients, queue, history, blocklist, pending releases;
      migration 220 recreates History, Blocklist, PendingReleases and DownloadHistory keyed by game and platform
      release and drops the TV tables
- [x] Search query generation from configurable templates ({Title}, {Platform}, {PlatformShort}, {Region}, {Year};
      unknown tokens rejected); Newznab/Torznab categories per platform (platforms.json), platform inferred from a
      release's category
- [x] Decision specifications: match confidence (configurable threshold, default 80%, never below 50%), quality and
      custom format score, preferred regions (ranking, and "unwanted region" once a copy is held), variant monitoring,
      upgrades, size, blocklist, already queued, delay profiles, release profiles
- [x] Ambiguous or low-confidence matches are never grabbed automatically; interactive search can grab them only by
      overriding the match onto the platform release being searched (recorded in history as a manual match)
- [x] Download client category "gamarr" by default; downloads in the category that Gamarr did not grab are shown
      (optionally), imported automatically only on an unambiguous match at or above the threshold (else manual import),
      and never removed or blocklisted; blackhole downloads (no download id) are linked to their grab by title
- [x] RSS sync, scheduled search (configurable interval, default 24h), automatic search per platform release or
      monitored releases of a game, Wanted (missing / cutoff unmet) with search all, interactive search
- [x] /api/v1: release (search, grab, push), queue (+ details, status, actions), history (+ mark failed), blocklist,
      wanted, parse; V3 TV controllers removed
- [x] Frontend: queue, history, blocklist and their details for games; interactive search with match confidence,
      ambiguity, rejections and manual override; Wanted pages; indexer options (threshold, templates, interval);
      game notification triggers; Test Parsing for game releases; tags show games and platform releases
- [x] Notifications: on grab, game added, game deleted, health, update, manual interaction (Discord, Slack, Telegram,
      Gotify, Pushcut, Notifiarr, Webhook, custom script with Gamarr_* variables)
- [x] TV UI and state removed from reachable code: series, episodes, calendar, import lists, metadata (Kodi etc.),
      auto tagging, episode naming, interactive import (game import UI comes with 1D)
- [ ] Prowlarr: indexers can be added from Prowlarr as individual Torznab/Newznab feeds. Prowlarr's application sync
      has no Gamarr app type, so automatic sync is not available
- [ ] Remaining TV Redux slices that nothing dispatches (Store/Actions series, episode, calendar...) to delete with
      the 1E UI work
- [ ] Help links still point at the Sonarr wiki (17 places) until Gamarr's own docs exist (1E)

Notes:
- Verified against a stub Torznab indexer serving fixture titles (no ROM content) and a blackhole client; no real
  indexer or download client has been exercised.

## Phase 1D: Import and organisation (ADR 0007)

### 1D-1: Import
- [x] Safe archive inspection and extraction (SharpCompress; zip, 7z, rar and multi-volume rar): traversal, absolute
      paths, links, encryption, alternate data streams, entry count, size and compression-ratio limits checked before and while
      extracting; extraction into a staging folder on the destination volume, removed afterwards
- [x] Archives per platform: kept when the platform's emulators load them and they hold one ROM, otherwise extracted;
      setting to always or never extract
- [x] File sets shared with the library scan: multi-disc grouping, cue/gdi/ccd sheets and their tracks, m3u playlists;
      validation (empty files, sheets pointing at missing or outside files, missing discs, sets with no game file);
      .m3u generated for multi-disc sets on playlist platforms
- [x] CRC32, MD5 and SHA-1 of every imported file, stored per part
- [x] Move, copy or hardlink (move for usenet and extracted files; hardlink/copy while a torrent seeds); free-space
      check; Linux permissions; upgrades send the replaced copy to the recycle bin
- [x] Layouts per root folder: EmuDeck, RomM, combined (EmuDeck folders under roms/), custom template with validated
      tokens; folder ids checked against EmuDeck's roms/ folder and RomM's platform slugs (2026-12-21)
- [x] Automatic import of completed downloads; history (imported, file deleted) and download history so a download
      is imported once
- [x] Manual import: /api/v1/manualimport and a queue action to import a download into a chosen platform release,
      choosing which copies to import
- [x] Notifications on import and on upgrade (Discord, Slack, Telegram, Gotify, Pushcut, Notifiarr, Webhook, custom
      script, and the other notifiers)
- [x] Media management settings that do nothing for games removed from the UI (empty series folders, script import,
      extra files, media info, rescan, file date, unmonitor deleted)

Notes:
- rar extraction is covered by name and volume tests only: no tool here writes rar fixtures.
- Verified with synthetic files only (no ROM content).

### 1D-2: Verification and RomM
- [x] DATs supplied by the user only (Settings > DAT Files): upload .dat/.xml or zipped packs, or a watched DAT folder
      read daily and on demand; Gamarr ships and downloads no DATs
- [x] Logiqx XML and ClrMamePro parsers; DTDs ignored and external entities never resolved; size and entry limits
- [x] Platform recognised from the DAT name (No-Intro, Redump, TOSEC naming), changeable by hand; a newer copy of a DAT
      replaces the older one and keeps a hand-picked platform
- [x] Files checked on import, when DATs change, and with "Check against DATs" on the game page: SHA-1, then MD5, then
      CRC32 + size; kept archives by the CRC of the ROM inside; playlists ignored and cue sheets optional
- [x] Labels only (Verified / Bad dump / Not in DAT / Not checked), shown in a Files view per platform release; nothing is
      blocked or removed. Compressed disc images (CHD, RVZ, CSO...) are reported as not comparable
- [ ] Not done: DAT status in quality or custom-format scoring. Releases can't be checked before they are downloaded,
      so this would only rank files already in the library; left for review
- [x] RomM under Settings > Connect (RomM 5.4+): URL and client API token, Test (heartbeat version, token, tasks.run
      scope, platforms), one quick scan per download cycle limited to the changed platform folders, a full scan after
      a game's files are deleted; several servers supported
- [x] "Open in RomM" links on the Files view, found by platform folder and file name

## Phase 1E: Production readiness
- [ ] Full UI redesign, dashboard
- [ ] Dockerfile (amd64/arm64), Compose, Kubernetes, health endpoint docs
- [ ] End-to-end tests with synthetic ROM fixtures
- [ ] Documentation set and screenshots
- [ ] Dependency upgrades flagged by NuGet audit (MailKit, SixLabors.ImageSharp)
