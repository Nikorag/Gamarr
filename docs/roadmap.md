# Roadmap

This page summarises what Gamarr does today, what is known to be missing, and what is planned next. The detailed
status is kept in [IMPLEMENTATION_CHECKLIST.md](IMPLEMENTATION_CHECKLIST.md).

## Phase 1: done

Phase 1 turned Sonarr into a game library manager:

- **Core transformation (1A)**: the game domain (games, platform releases, multi-part game files), a registry of 41
  platforms, the metadata source framework, Gamarr's own runtime identity (executable, app-data folder,
  `gamarr.db`, `Gamarr__` environment variables, port 6464), branding, and removal of every call to Sonarr's
  services.
- **Metadata and library (1B)**: IGDB, ScreenScraper and TheGamesDB sources; the Add Game flow; the library and game
  pages; scheduled metadata refresh; and the Library Scan for existing collections. The TV screens and TV backend
  were removed.
- **Release understanding (1C-1)**: the release parser for DAT-style and scene names, the match engine (exact titles
  and platforms only, never guessing between candidates), ROM qualities, ROM custom format conditions and default
  profiles.
- **Release acquisition (1C-2)**: Sonarr's indexer, decision engine, download client, queue, history, blocklist and
  pending release pipeline converted to games, with search templates, per-platform categories, a match confidence
  threshold, Wanted pages, interactive search with manual override, and game notifications.
- **Import and organisation (1D-1)**: safe archive handling, multi-disc and playlist sets, checksums,
  move/copy/hardlink, EmuDeck, RomM, Combined and custom layouts, automatic and manual import.
- **Verification and RomM (1D-2)**: checking files against user-supplied DATs, and RomM scans and links.
- **Production readiness (1E-1, 1E-2)**: the Docker image, Compose and Kubernetes examples, CI, dependency fixes, an
  end-to-end test of the whole workflow, library filters, header search, packaging names, and fixes that stop
  Gamarr touching a Sonarr install on the same machine.

## Known gaps

These are not available in the current version:

- **A Gamarr application in Prowlarr.** Prowlarr syncs indexers to Gamarr through its Sonarr application type, so
  its screens call Gamarr "Sonarr" and offer TV-only options (anime categories) that Gamarr ignores. See
  [Prowlarr](indexers.md#prowlarr).
- **DAT status in scoring.** Verification labels (Verified, Bad dump, Not in DAT) are not used in quality or custom
  format scores. A release can only be checked after it has been downloaded, so this could only rank files already
  in the library. It is left for review.
- **Docker image only.** Releases publish the Linux Docker image. CI has no Windows or macOS runners, so no release
  archives, Windows installer or macOS app are built; the packaging scripts are kept in `distribution/` and
  `.github/actions/package` but are untested, as is the Debian install script.
- **No code signing.** Release builds are not signed, so Windows SmartScreen and macOS Gatekeeper warn on first run.

Other limitations recorded during phase 1:

- Live IGDB and ScreenScraper calls have not been tested against the real services: the test fixtures are
  synthetic. Use the Test button with your own credentials before relying on them.
- TheGamesDB keeps one record per game per platform. A game added from TheGamesDB on two platforms needs two
  lookups, and Gamarr does not merge different TheGamesDB ids for the same game.
- Library Scan reports are held in memory, so a restart discards the last dry run. Scan again.
- rar extraction is covered by name and volume tests only, because no tool here writes rar test files.
- No real indexer or download client has been exercised: acquisition was verified against a stub Torznab indexer
  and a blackhole client, with no ROM content.
- The Docker image is verified by CI only.
- The database migration history has not yet been squashed into a single Gamarr baseline
  ([ADR 0002](adr/0002-database-baseline.md)).

## Phase 2: additional source providers (design only)

Phase 2 is about additional source providers. The design is in
[design/phase-2-source-providers.md](design/phase-2-source-providers.md).

Phase 2 is a design only. It will be built only after phase 1 has been accepted, and only for sources whose terms
permit automated access. Gamarr will not integrate with ROM sites, and it will continue to ship no ROMs, BIOS files
or DAT files.

## Suggesting changes

Open an issue at [github.com/Nikorag/gamarr/issues](https://github.com/Nikorag/gamarr/issues). See
[CONTRIBUTING.md](../CONTRIBUTING.md).
