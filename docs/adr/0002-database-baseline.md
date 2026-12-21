# ADR 0002: Database baseline

Status: accepted (2026-12-21)

Gamarr does not upgrade Sonarr databases. It uses its own app-data folder and `gamarr.db`, so an existing Sonarr
install on the same machine is never touched.

Game tables are added by migration 219 on top of the inherited migrations. TV tables stay until the code
that uses them is replaced (1B/1C); a later migration drops them and the migration history is then squashed
into a single Gamarr baseline before the first release.
