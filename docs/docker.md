# Running Gamarr in Docker

Gamarr's image is `ghcr.io/nikorag/gamarr`. It is built from the [`Dockerfile`](../Dockerfile) at the root of the
repository for `linux/amd64` and `linux/arm64`. The design is described in
[ADR 0009](adr/0009-deployment.md).

- [Image tags](#image-tags)
- [Quick start](#quick-start)
- [Docker Compose](#docker-compose)
- [Volumes](#volumes)
- [User and permissions](#user-and-permissions)
- [Environment variables](#environment-variables)
- [Health check](#health-check)
- [Paths between the download client and Gamarr](#paths-between-the-download-client-and-gamarr)
- [Upgrading](#upgrading)
- [Building the image yourself](#building-the-image-yourself)

## Image tags

Images are published by releases and from the `main` branch:

| Tag | What it is |
|-----|------------|
| `latest` | The newest release. Use this (or a version) unless you want to test changes |
| `X.Y.Z`, `X.Y`, `X` | A release (`vX.Y.Z`) |
| `nightly` | The newest nightly pre-release: `main` as it was that morning |
| `nightly-YYYYMMDD` | A particular nightly (`nightly-YYYYMMDD.N` for a later run the same day) |
| `main` | Every push to `main`, untested beyond CI. For development |

`latest` appears with the first release; until then use `nightly`.

## Quick start

```sh
docker run -d --name gamarr \
  --restart unless-stopped \
  -p 6464:6464 \
  -e TZ=Europe/London \
  -v /srv/gamarr/config:/config \
  -v /mnt/nas/roms:/roms \
  -v /mnt/nas/downloads:/downloads \
  ghcr.io/nikorag/gamarr:latest
```

Open `http://<host>:6464` and follow [First run](installation.md#first-run).

## Docker Compose

[`deploy/compose`](../deploy/compose) contains `compose.yaml` and `.env.example`:

```sh
cd deploy/compose
cp .env.example .env    # then edit it
docker compose up -d
```

The settings in `.env` (paths are on the Docker host):

| Variable | Default | Meaning |
|----------|---------|---------|
| `GAMARR_IMAGE` | `ghcr.io/nikorag/gamarr:latest` | Image to run |
| `GAMARR_PORT` | `6464` | Host port published to the container's 6464 |
| `GAMARR_UID`, `GAMARR_GID` | `1000` | User and group the container runs as |
| `TZ` | `Etc/UTC` | Time zone |
| `GAMARR_CONFIG` | `./config` | Host folder mounted at `/config` |
| `GAMARR_ROMS` | `./roms` (example: `/mnt/nas/roms`) | Host folder mounted at `/roms` |
| `GAMARR_DOWNLOADS` | `./downloads` (example: `/mnt/nas/downloads`) | Host folder mounted at `/downloads` |
| `GAMARR_LOG_FORMAT` | `Standard` | `Standard` or `Clef` (JSON) console logs |

The Compose file also sets `Gamarr__Auth__Method` (default `Forms`) and `Gamarr__Auth__Required` (default
`DisabledForLocalAddresses`), from `GAMARR_AUTH_METHOD` and `GAMARR_AUTH_REQUIRED` if you add them to `.env`. It
gives the container 60 seconds to stop cleanly (`stop_grace_period`).

To build from your checkout instead of pulling, uncomment the `build:` section in `compose.yaml` and run
`docker compose build`.

## Volumes

| Path in the container | What goes there | Notes |
|-----------------------|-----------------|-------|
| `/config` | `config.xml`, the database `gamarr.db`, `logs.db`, logs, backups, cover art | Keep it on **local disk**. SQLite is unreliable over NFS or SMB. |
| `/roms` | Your game library | Add `/roms` (or a folder inside it) as a root folder in **Settings > Media Management**. |
| `/downloads` | Your download client's finished downloads | Mount it at the same path the download client uses; see [below](#paths-between-the-download-client-and-gamarr). |

Only `/config` is declared as a `VOLUME` in the image. `/roms` and `/downloads` are empty folders owned by the
container user until you mount something over them.

If `/roms` and `/downloads` are on the same file system, and you mount one parent folder that holds both, Gamarr can
hardlink files from seeding torrents instead of copying them (**Use Hardlinks instead of Copy** in
Settings > Media Management). Two separate bind mounts are two different mount points inside the container, and
hardlinks can't cross mount points, even when the host folders are on the same disk.

## User and permissions

The image runs as UID 1000, GID 1000 (user `gamarr`). It never runs as root, so it cannot change the ownership of
your files at startup. Make sure that user can read and write:

- the `/config` folder;
- your ROM library;
- your download client's completed-downloads folder (Gamarr moves or copies files out of it).

To run as a different user, use `--user`:

```sh
docker run --user 1001:100 ...
```

In Compose, set `GAMARR_UID` and `GAMARR_GID` in `.env`.

## Environment variables

Every setting in `config.xml` can be given as an environment variable named `Gamarr__<Section>__<Name>` (two
underscores). Environment variables win over `config.xml`. The full list is in
[Configuration](configuration.md#environment-variables).

The image already sets:

| Variable | Value | Why |
|----------|-------|-----|
| `Gamarr__Server__Port` | `6464` | Port inside the container |
| `Gamarr__Server__BindAddress` | `*` | Listen on all interfaces |
| `Gamarr__Update__Mechanism` | `Docker` | Updates come from new images |
| `Gamarr__App__LaunchBrowser` | `false` | No browser in a container |
| `TZ` | `Etc/UTC` | Override with your time zone |

Common additions:

| Variable | Example | Effect |
|----------|---------|--------|
| `Gamarr__Auth__Method` | `Forms` | Login page (`None`, `Basic`, `Forms`, `External`) |
| `Gamarr__Auth__Required` | `DisabledForLocalAddresses` | Or `Enabled` |
| `Gamarr__Auth__ApiKey` | 32 hex characters | Fixes the API key instead of generating one |
| `Gamarr__Server__UrlBase` | `/gamarr` | Serve under a path behind a reverse proxy |
| `Gamarr__Log__ConsoleFormat` | `Clef` | One JSON object per log line on stdout |
| `Gamarr__Log__Level` | `debug` | Log level for the log files |

The entrypoint is `/app/bin/Gamarr -nobrowser -data=/config`. It uses exec form, so `docker stop` sends SIGTERM to
Gamarr itself, which finishes its work and closes the database before exiting.

### Error reporting

The image sends no error reports anywhere by default. If you run your own [Sentry](https://sentry.io) project you
can set `GAMARR_SENTRY_DSN` to its DSN; Gamarr then reports errors there (while **Send Anonymous Usage Data** is
on in Settings > General) and nowhere else.

## Health check

The image has a `HEALTHCHECK` that requests `http://127.0.0.1:6464/ping` (plus the URL base, if you set
`Gamarr__Server__UrlBase`) every 30 seconds, with a 5-second timeout, 3 retries and a 60-second start period.
`/ping` needs no authentication. The Compose file defines the same check.

`docker ps` shows the container as `healthy` once Gamarr is serving requests.

## Paths between the download client and Gamarr

Gamarr asks the download client where a finished download is, then opens that path itself. If the download client
runs in a different container (or on a different machine), the path it reports must also exist inside the Gamarr
container.

**The simple fix: use the same path everywhere.** If qBittorrent saves to `/downloads/complete/gamarr` inside its
container, mount the same host folder at `/downloads` in Gamarr:

```yaml
services:
  qbittorrent:
    volumes:
      - /mnt/nas/downloads:/downloads
  gamarr:
    volumes:
      - /mnt/nas/downloads:/downloads
      - /mnt/nas/roms:/roms
```

**When the paths can't match**, add a remote path mapping in
**Settings > Download Clients > Remote Path Mappings** (see [Settings](user-guide/settings.md#remote-path-mappings)):

| Field | Example |
|-------|---------|
| Host | The host name you entered for the download client, for example `qbittorrent` |
| Remote Path | The path the client reports, for example `/data/torrents/` |
| Local Path | Where Gamarr sees the same folder, for example `/downloads/` |

Download clients use the category `gamarr` by default, so Gamarr's downloads are kept apart from other apps'.

## Upgrading

The in-app updater does nothing in a container: Gamarr never offers updates in **System > Updates**. Upgrade by
pulling a new image and recreating the container. Your data stays in `/config`.

```sh
# Compose
docker compose pull
docker compose up -d

# docker run
docker pull ghcr.io/nikorag/gamarr:latest
docker stop gamarr && docker rm gamarr
docker run -d --name gamarr ...   # same options as before
```

Database migrations run automatically when the new version starts. To be able to roll back, pin a version tag
(`ghcr.io/nikorag/gamarr:X.Y.Z`) and keep a backup from **System > Backup**.

## Building the image yourself

```sh
docker build -t gamarr .
# or for both architectures
docker buildx build --platform linux/amd64,linux/arm64 -t gamarr:dev .
```

The build stages run on your machine's own architecture and cross-compile for the target, so no emulation is
needed. Pass `--build-arg VERSION=X.Y.Z.W` to stamp a version into the build.
