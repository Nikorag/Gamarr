# ADR 0003: Game domain

Status: accepted (2026-12-21)

- **Game**: the work, independent of platform (title, overview, companies, genres, franchises, artwork).
  Identified by its metadata source and id; other source ids live in `GameExternalIds`.
- **PlatformRelease**: a game on one platform. It is the unit the user monitors, searches, downloads and
  organises (quality profile, root folder, preferred regions/languages, edition, status).
- **GameFile**: one complete copy of a platform release in the library. A copy may be several parts
  (discs, cue/bin tracks, an m3u playlist) which are always kept together; `RelativePath` is the entry point.
- **VariantMonitoring** decides how many copies are kept: best only, one per preferred region, or all variants.
- Platforms are not database rows: a versioned registry ships in `Platforms/platforms.json` and
  `PlatformMappings` stores per-install folder overrides. Provider platform ids are mapped per source because
  IGDB, ScreenScraper and TheGamesDB number platforms differently.
