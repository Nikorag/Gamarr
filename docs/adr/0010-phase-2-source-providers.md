# ADR 0010: Source providers join the existing pipeline

Status: proposed (2026-12-21). Design only; to be built in phase 2 after phase 1 is accepted.

Additional download sources (user-hosted repositories, Archive.org collections the user chooses, official store
APIs) are added as a new provider type that returns ordinary releases with a new `Direct` download protocol,
downloaded by a built-in direct download client. They go through the same match engine, decision engine, queue,
import, layouts and DAT verification as indexer releases, so ambiguous matches are never grabbed automatically.

A provider is only written for a source whose terms allow automated access, using official APIs where they exist,
with no CAPTCHA solving or access-control circumvention. Browser rendering, if ever needed, runs in a separate
optional container, never in Gamarr's image.

WoWroms was assessed and rejected. Details, the interface and the build order are in
[docs/design/phase-2-source-providers.md](../design/phase-2-source-providers.md).
