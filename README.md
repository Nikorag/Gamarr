# <img width="24px" src="./Logo/256.png" alt="Gamarr"></img> Gamarr

Gamarr manages a game (ROM) library the way Sonarr manages TV. You add games on the platforms you want, and Gamarr
looks them up in IGDB, ScreenScraper, TheGamesDB, RAWG or Steam, searches your own Newznab and Torznab indexers,
sends releases to your download client, and imports the finished downloads into an EmuDeck, RomM or custom folder
layout. It can check your files against DAT files you supply and tell RomM to rescan when new games arrive. Gamarr is
a fork of [Sonarr](https://github.com/Sonarr/Sonarr).

![Library](docs/images/library.png)

![Game details](docs/images/game-details.png)

## Legal note

Gamarr contains no ROMs, BIOS files or DAT files, and it does not link to or recommend any source of them. You
configure your own indexers and download clients. You are responsible for only acquiring and keeping content
that you have the right to.

## Features

- **Platforms**: a registry of 51 platforms with their IGDB, ScreenScraper, TheGamesDB, EmuDeck and RomM
  identifiers, file extensions, archive formats, multi-disc conventions and BIOS files. Folder names can be
  overridden per install.
- **Metadata**: IGDB, ScreenScraper, TheGamesDB, RAWG and Steam, used in the priority order you set, with failover,
  rate limiting, retries and caching. Search by title, by title and platform ("mario kart n64") or by id ("igdb:1074").
- **Library**: cover grid, compact grid and table views; filters for text, platform, status, region, genre, year,
  quality profile and recently added; a game page with its platform releases, monitoring, editing and deletion;
  scheduled metadata refresh and local cover art. The header search finds games by title, alternative title,
  metadata id or tag.
- **Library scan**: import an existing collection (Library > Library Scan) with a dry run first. It understands
  `<root>/<platform>/<game>` and RomM `roms/` layouts, No-Intro, Redump, TOSEC and GoodTools file names,
  multi-disc folders, cue/bin and m3u sets. Only an exact title on the same platform matches automatically;
  ambiguous and unmatched games wait for your choice.
- **Release parsing and matching**: DAT-style and scene release names (platform, regions, languages, revision,
  disc, edition, image format, flags). Releases are matched on exact title or alternative title and platform.
  Ambiguous or low-confidence matches are never grabbed or imported automatically; hacks, soundtracks, manuals and
  other non-game content are refused.
- **Qualities and profiles**: ROM qualities from Bad Dump to Verified Dump, revisions as upgrades, custom format
  conditions for region, ROM flag, image format and revision, and the Retro Standard and Complete Collector
  profiles on new installs.
- **Acquisition**: Newznab and Torznab indexers with per-platform categories and search templates, RSS sync,
  scheduled search, automatic and interactive search, Wanted (missing and cutoff unmet), queue, history,
  blocklist, pending releases and delay profiles. Gamarr uses its own "gamarr" download client category and never
  removes or blocklists downloads it did not grab.
- **Import**: safe archive inspection and extraction (zip, 7z, rar), archives kept or extracted per platform,
  multi-disc sets and generated `.m3u` playlists, CRC32/MD5/SHA-1 of every file, move, copy or hardlink, upgrades
  to the recycle bin, and manual import from the queue. Optional virus scanning of every file with your own ClamAV
  (clamd): an infected download is failed and nothing from it is imported.
- **Library layouts** per root folder: EmuDeck, RomM, Combined (EmuDeck folders under `roms/`) or a custom template.
- **DAT verification**: upload No-Intro, Redump or TOSEC DATs (or point Gamarr at a folder of them) and files are
  labelled Verified, Bad dump, Not in DAT or Not checked. Labels only: nothing is blocked or removed.
- **RomM**: a Connect provider (RomM 5.4 or later) that triggers a quick scan of the changed platform folders after
  imports, and "Open in RomM" links on a game's files.
- **Notifications**: Discord, Slack, Telegram, Gotify, Pushcut, Notifiarr, Webhook, custom scripts and the other
  notifiers inherited from Sonarr, for grabs, imports, upgrades, added and deleted games, health and manual
  interaction.
- **Deployment**: a multi-arch (amd64/arm64) Docker image that runs as a non-root user, a Compose example, a
  Kubernetes kustomization, a `/ping` health endpoint and configuration through `Gamarr__Section__Name`
  environment variables.
- **No calls home**: Gamarr does not contact Sonarr's services. Error reporting goes only to your own Sentry
  project if you set `GAMARR_SENTRY_DSN`, and the in-app updater never offers updates (update the image or
  package instead).

Known gaps are listed in the [roadmap](docs/roadmap.md).

## Quick start with Docker

Gamarr listens on port 6464. It keeps its settings and database in `/config`, expects your library at `/roms`
and finished downloads at `/downloads`, and runs as UID/GID 1000 unless you choose another user.

```bash
docker run -d \
  --name gamarr \
  --user 1000:1000 \
  -p 6464:6464 \
  -v /path/to/config:/config \
  -v /path/to/roms:/roms \
  -v /path/to/downloads:/downloads \
  --restart unless-stopped \
  ghcr.io/nikorag/gamarr:latest
```

Or with Docker Compose:

```yaml
services:
  gamarr:
    image: ghcr.io/nikorag/gamarr:latest
    container_name: gamarr
    user: "1000:1000"
    restart: unless-stopped
    ports:
      - "6464:6464"
    environment:
      TZ: Etc/UTC
    volumes:
      - ./config:/config
      - ./roms:/roms
      - ./downloads:/downloads
```

### FlareSolverr for Direct downloads

If you use the Direct indexer and download client, also run FlareSolverr. RomsFun, one of the Direct sources, is
behind Cloudflare, and without FlareSolverr its searches and downloads fail. **Use Gamarr's FlareSolverr image,
`ghcr.io/nikorag/gamarr-flaresolverr`: it is recommended over the official image**, which can't download RomsFun's
phone-only ("Restricted PC") ROMs.

```bash
docker run -d --name flaresolverr --restart unless-stopped -p 8191:8191 ghcr.io/nikorag/gamarr-flaresolverr:latest
```

Then set **FlareSolverr URL** on both the Direct indexer and the Direct download client. The
[FlareSolverr guide](docs/flaresolverr.md) covers Compose, Kubernetes and troubleshooting.

A fuller Compose file with a `.env` example is in [deploy/compose](deploy/compose). Then open
`http://<host>:6464`, add a metadata source, a root folder, an indexer and a download client. The
[getting started guide](docs/user-guide/getting-started.md) walks through it.

## Documentation

Installing and running:

- [Installation](docs/installation.md)
- [Docker](docs/docker.md)
- [Kubernetes](docs/kubernetes.md)
- [Configuration](docs/configuration.md)

Using Gamarr:

- [Getting started](docs/user-guide/getting-started.md)
- [Settings](docs/user-guide/settings.md)
- [Metadata providers](docs/metadata-providers.md)
- [Indexers](docs/indexers.md)
- [Download clients](docs/download-clients.md)
- [FlareSolverr for Direct downloads](docs/flaresolverr.md)
- [Library organisation](docs/library-organisation.md)
- [Virus scanning](docs/virus-scanning.md)
- [EmuDeck](docs/emudeck.md)
- [RomM](docs/romm.md)
- [Supported providers](docs/supported-providers.md)
- [Health checks](docs/health-checks.md)
- [Troubleshooting](docs/troubleshooting.md)

Developing Gamarr:

- [API](docs/api.md)
- [Architecture](docs/architecture.md)
- [Development](docs/development.md)
- [Contributing](CONTRIBUTING.md)
- [Roadmap](docs/roadmap.md)
- [Architecture decision records](docs/adr/)

## Support

Report bugs and request features in [GitHub issues](https://github.com/Nikorag/gamarr/issues). Please don't take
Gamarr questions to Sonarr's forums, Discord or issue tracker: Sonarr's team does not support Gamarr.

## Credits

Gamarr is built on [Sonarr](https://github.com/Sonarr/Sonarr). Thank you to the Sonarr team and its
contributors, whose work makes up most of this code base: the host, the download client and indexer
integrations, the queue and history, notifications and much of the user interface.

## Licence

Gamarr is free software under the [GNU General Public License v3.0](LICENSE.md), the same licence as Sonarr.
Sonarr's copyright notice is kept in [COPYRIGHT.md](COPYRIGHT.md):

- Sonarr: copyright 2010-2025 Mark McDowall, Keivan Beigi, Taloth Saldono and contributors
- Gamarr's changes: copyright Gamarr contributors

See the git commit log for all contributors and their contributions.
