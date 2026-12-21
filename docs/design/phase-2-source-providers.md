# Phase 2 design: additional source providers

Status: design only. Nothing here is built. Phase 2 starts only after phase 1 is accepted.

Phase 1 gets games from Usenet and BitTorrent indexers. Phase 2 adds **source providers**: places that offer a game
file for direct download, such as an official store API, a repository the user hosts, or a public archive whose
terms allow automated access. This document covers how they fit into Gamarr, the rules every provider must meet,
and an assessment of the candidate sources named in the original brief.

## Rules every provider must meet

A provider is only added when all of these hold. They are checked when the provider is written and again whenever
the source changes its terms.

1. The source's terms of use allow automated access and downloading by a program acting for the user.
2. An official API is used where one exists. Scraping is a last resort, and only when the terms allow it.
3. `robots.txt` is honoured for any page fetched outside an official API.
4. Authentication is only what the source officially offers (API keys, OAuth). No borrowed browser cookies, no
   shared accounts, no CAPTCHA solving and no getting round rate limits, paywalls, geo-blocks or other access
   controls.
5. The source's published rate limits and bot rules are followed (for example a descriptive `User-Agent`,
   delays between bulk requests, and backing off on `429` and `Retry-After`).
6. Rights are never assumed. Being hosted publicly, or on Archive.org, does not make a game public domain or
   freely redistributable. Providers whose content has mixed rights only offer what the user has chosen to trust
   (see [Archive.org](#archiveorg)).
7. Each provider can be switched off, or fail, without affecting the rest of Gamarr.

## Where providers fit

Phase 1 already has one pipeline: search → parse → match → decide → download → track → import
([ADR 0006](../adr/0006-acquisition-pipeline.md), [ADR 0007](../adr/0007-import-and-layouts.md)). Source providers
join that pipeline rather than running beside it, so the match engine, profiles, queue, history, blocklist, import,
layouts and DAT verification all apply to them unchanged.

```mermaid
flowchart LR
  subgraph Search
    I[Indexers<br/>Newznab / Torznab] --> R[ReleaseInfo]
    S[Source providers] --> R
  end
  R --> M[Match engine] --> D[Decision engine]
  D -->|Usenet / Torrent| C[Download clients]
  D -->|Direct| DD[Direct download client]
  C --> T[Tracked downloads]
  DD --> T
  T --> IM[Import, layouts, DAT verification]
```

Three additions make this work.

### 1. A `Direct` download protocol

`DownloadProtocol` gains `Direct = 3` next to `Usenet` and `Torrent`. Delay profiles, protocol preferences and
the queue treat it like the others. A release with the `Direct` protocol carries a provider id and an opaque
provider release key instead of an NZB or torrent link.

### 2. The source provider interface

A source provider is a new provider type, set up in **Settings › Sources** like indexers and download clients
(the same `ThingiProvider` framework, so it gets settings forms, tests, tags, enable/disable and failure
back-off for free).

```csharp
public interface ISourceProvider : IProvider
{
    SourceProviderCapabilities Capabilities { get; }      // search, availability, auth, checksums, browser use

    // Search and identification
    Task<IList<ReleaseInfo>> Search(GameSearchCriteria criteria);            // DownloadProtocol.Direct releases
    Task<SourceItemMetadata> GetMetadata(string releaseKey);                 // title, platform, region, files, sizes

    // Availability and download
    Task<SourceAvailability> CheckAvailability(string releaseKey);          // available, needs auth, gone
    Task<SourceDownload> ResolveDownload(string releaseKey);                // URL(s), headers, expected checksums

    // Health
    Task<ValidationResult> Test();                                          // credentials and reachability
}
```

How each required capability is covered:

| Capability | Where it lives |
|---|---|
| Search | `Search` returns ordinary `ReleaseInfo`s, so results go through the match engine and show in interactive search with match reasons. |
| Metadata retrieval | `GetMetadata`, used to fill in title, platform, region and file list before matching. |
| Release identification | The provider's release key plus the parsed title. The match engine and confidence threshold decide, exactly as for indexers: ambiguous matches are never grabbed automatically. |
| Availability checking | `CheckAvailability`, called before grabbing and by an RSS-like refresh for monitored games. |
| Download URL resolution | `ResolveDownload`, called at grab time (URLs often expire), never cached. |
| Authentication | Settings fields for officially supported credentials only (API key, OAuth token). Stored like indexer API keys. |
| Rate limiting | Each provider declares its limits; calls go through the existing `IRateLimitService` keyed by provider host. `429`/`Retry-After` pause that provider. |
| Download progress | Reported by the direct download client (below) through the normal queue. |
| Integrity verification | Checksums from `ResolveDownload` (MD5/SHA-1/CRC32/size) are checked after download. Then the phase 1 DAT verification runs on import. A mismatch fails the download and blocklists the release. |
| Provider health | The existing provider status tracking (failure back-off, health check "sources are unavailable due to failures"). |
| Provider configuration | ThingiProvider settings, with per-provider tags, priority and enable switches for RSS, automatic and interactive search. |

### 3. A built-in direct download client

`Direct` releases need a downloader. Gamarr gets a built-in **Direct Download** client that:

- downloads over HTTPS into a staging folder inside a configured download path, with resume support where the
  server allows it;
- runs a small fixed number of downloads at once (default 2), and respects each provider's limits;
- reports progress, speed, time left and errors to the queue like any external client;
- verifies the checksums the provider supplied, then hands the finished folder to the normal import, so
  archives, multi-disc sets, layouts and DAT checks behave the same as for torrents;
- never follows a link to a host other than those the provider declares.

It only handles `Direct` releases and only its own staging folder, so it cannot touch other applications'
downloads.

## Optional browser worker

Some permitted sources may only work in a real browser (pages built by JavaScript, with no API). For those, and
only those, an optional **browser worker** is available:

- It is a **separate container** (`ghcr.io/nikorag/gamarr-browser-worker`), built on Playwright with Chromium.
  Gamarr's own image never includes a browser, and Gamarr runs without it.
- Gamarr talks to it over HTTP on the internal network, authenticated with a shared key. It exposes only
  "render this URL and return the DOM / resolved links" for hosts on the provider's allow-list. It does not run
  arbitrary scripts sent by Gamarr.
- Limits: one browser, a few pages at a time, a page timeout, a memory limit on the container, no persistent
  profile, downloads disabled inside the browser (files are fetched by the direct download client instead).
- It does not solve CAPTCHAs, rotate identities, fake fingerprints or evade bot detection. If a source blocks
  it, the provider reports "access refused" and stops.
- Providers declare in their capabilities whether they need the worker. If none is configured, those providers
  can't be enabled and say why.

## Candidate sources

The original brief listed these candidates. Each was checked against the rules above in December 2026.

### WoWroms

**Not integrated.** The site hosts commercial console ROMs without claiming any licence for them: its disclaimer
says the user must "own a licence for any rom" and that it relies on takedown requests. It has no API, no terms
that permit automated access, and its `/robots.txt` URL returns the home page instead of a robots file, so its
crawling policy can't be read. That fails rules 1, 2, 3 and 6. Gamarr will not ship a provider for it.

### Archive.org

**Possible, with user-chosen collections only.** The Internet Archive has official APIs: item metadata
(`https://archive.org/metadata/{identifier}`) includes per-file size, MD5, SHA-1 and CRC32, which suits the
integrity check, and its developer guide sets out bot rules (descriptive `User-Agent`, delays, honour `429`). But
the rights of each item differ, and the Archive itself "does not assert any new copyright" over what it holds. So:

- the provider never searches the whole Archive; the user lists the collections or item identifiers they have
  checked and trust (for example homebrew or publisher-released collections);
- each result shows its collection and licence field;
- it uses only the official metadata and download endpoints and follows the bot rules.

The Archive's full terms of use and its search API documentation still need a full read before building this.

### itch.io

**Possible for games the user owns.** itch.io's official server-side API uses API keys or OAuth and can list the
games a user owns (`GET /profile/owned-keys`, scope `profile:owned`). Its public documentation does not describe
an endpoint that returns download URLs for those games, so before building this provider we must confirm a
documented, permitted way to download owned uploads (or get written permission). Until then it would only
provide availability, not downloads.

### User-hosted repositories

**Planned.** A provider for repositories the user runs themselves: a plain HTTP(S) directory index, an
OPDS-style feed or a WebDAV share, plus optional checksums (`.md5`, `.sha1` or a DAT next to the files). The user
owns the content and the server, so rules 1 to 6 are met by definition. This is the first provider to build,
because it exercises the whole framework without any third-party terms.

### Other authorised repositories, direct downloads and official distribution sources

**Case by case.** Homebrew archives, publisher re-releases with an API, and official stores are each assessed
against the rules before any work starts. A provider is only written for a source whose terms allow it, and the
assessment is recorded in this document.

## Build order for phase 2

1. `Direct` protocol, provider framework, Settings › Sources, health check. No providers yet.
2. Direct download client with checksums, then import through the existing pipeline.
3. User-hosted repository provider, with end-to-end tests against a local HTTP fixture.
4. Archive.org provider (collections chosen by the user), after reading its terms in full.
5. itch.io provider, only if a permitted download method is confirmed.
6. Browser worker container, only when a permitted source actually needs it.

Each step ships with tests, and documentation that marks anything not yet available.
