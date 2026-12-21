# ADR 0006: One acquisition pipeline, converted to games

Status: accepted (2026-12-21)

Sonarr's acquisition pipeline (indexers, decision engine, download clients, queue, history, blocklist,
pending releases) is typed to TV episodes throughout. Gamarr converts that one pipeline to games instead of
running a second pipeline beside it or adding a shared base type:

- `RemoteGame` (a parsed game release, the matched game and platform release, the indexer release) takes the
  place of `RemoteEpisode`; indexers take game search criteria; decision specifications work on game releases.
- Queue, history, blocklist and pending releases are keyed by game and platform release; the database tables
  change in a migration.
- The TV versions are deleted in the same milestone (1C-2), so no TV acquisition code remains.

Phase 1C is split: 1C-1 adds the parts that stand alone (release parser, match engine, ROM qualities, custom
format conditions, profile presets); 1C-2 converts the pipeline and removes the TV code.

## Qualities

ROM qualities say how far a dump can be trusted, by the scheme that vouches for it: Bad Dump, Incomplete,
Unverified, Scene, GoodTools Verified, TOSEC, and No-Intro / Redump (grouped as Verified Dump). A later
revision ("Rev 1") is the same quality at a higher revision, so it is an upgrade. Image format and compression
(CHD, RVZ, CSO...) are preferences rather than trust, so they are custom format conditions alongside region,
ROM flag (hack, translation, prototype, beta, demo, unlicensed, trainer...) and revision.

## Matching and automation (1C-2)

Every release is matched against the library before any other decision. The decision engine only grabs on its
own when the match is unambiguous and its confidence reaches the configured threshold (Settings > Indexers,
default 80%, never below 50%). Anything else is shown in interactive search with the reason; a person can grab it
for the platform release they are searching, which records the match as overridden.

Gamarr shares download clients with other applications through the "gamarr" category, and only reads downloads in
that category. A download in the category that Gamarr did not grab is imported automatically only when its title
matches a library game unambiguously at or above the confidence threshold; otherwise it waits in the queue for a
manual import. Gamarr never removes or blocklists a download it did not grab. Downloads outside the category
(Sonarr's, Radarr's) are never read. Clients that do not report a download id (blackhole) are linked to
their grab by title within the last 30 days.
