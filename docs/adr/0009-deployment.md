# ADR 0009: Container image, deployment and image resizing

Status: accepted (2026-12-21)

## Image

The `Dockerfile` at the repository root builds a multi-arch image (linux/amd64, linux/arm64) in three stages:

1. Frontend (Node 20, the version pinned in package.json) builds `_output/UI`.
2. The backend stage uses the .NET 8 SDK on the build machine's architecture and cross-publishes
   `Sonarr.Console` and `Sonarr.Mono` self-contained for the target RID, using the same `PublishAllRids` target
   as CI. `Sonarr.Mono` isn't referenced by the console project: it is loaded at runtime on Linux, so it is
   published alongside it.
3. The runtime is `mcr.microsoft.com/dotnet/runtime-deps:8.0-bookworm-slim`, plus `libsqlite3-0`, which the
   database layer loads from the system, and `curl` for the health check.

The image runs as UID/GID 1000 (overridable with `--user` or a Kubernetes `securityContext`), keeps its data
in `/config`, and expects the library at `/roms` and downloads at `/downloads`. Every config.xml setting can
be given as an environment variable `Gamarr__<Section>__<Name>`. The image sets the port (6464), bind
address, `Update__Mechanism=Docker` (the in-app updater never runs in a container) and no browser launch.
`Gamarr__Log__ConsoleFormat=Clef` switches the console log to structured JSON.

The entrypoint uses exec form, so SIGTERM reaches the .NET host, which stops scheduled work and closes the
database before exiting. `GET /ping` (anonymous) is the health endpoint for Docker's `HEALTHCHECK` and for
Kubernetes probes.

## Verification

Docker isn't available on the development machine, so `.github/workflows/docker.yml` verifies images. It:

- builds amd64 and starts it;
- waits for the health check, then checks `/ping`, that the UI is served and that the config and database are
  created;
- checks that `docker stop` exits cleanly and quickly;
- builds both architectures.

Images are pushed to GHCR only from `main` and `v*` tags.

## Deployment examples

`deploy/compose` has a Compose file with config, ROM and download volumes and a `.env.example`.
`deploy/kubernetes` is a kustomization containing:

- a single-replica Deployment with the `Recreate` strategy, because SQLite allows one writer;
- startup, liveness and readiness probes on `/ping`;
- a non-root, restricted security context;
- a ConfigMap for settings;
- a PVC for config on local storage, and NFS PVs/PVCs for ROMs and downloads;
- a Service and an optional Ingress.

## Upstream CI

Sonarr's workflows that publish to Sonarr's services or act on the Sonarr/Sonarr repository have been removed:

- `deploy.yml` posted releases to services.sonarr.tv;
- `api_docs.yml` opened pull requests on sonarr/sonarr;
- the triage workflows only ran in Sonarr/Sonarr.

The build workflow now runs on `main`, `gamarr/**` and pull requests to `main`, without the deploy and Discord
jobs.

## Image resizing: ImageSharp replaced by SkiaSharp

The NuGet audit fails the build on SixLabors.ImageSharp 3.1.x, which has four high-severity and two moderate
advisories. The fixed releases (3.2 and 4.x) refuse to build without a Six Labors licence key. Gamarr only
uses image processing to make smaller copies of cover art, so it now uses SkiaSharp (MIT) with
`SkiaSharp.NativeAssets.Linux.NoDependencies`.

The resizer reads an image's dimensions before decoding it and refuses anything over 10,000 px on a side or
40 megapixels. Where SkiaSharp has no native build (FreeBSD), resizing switches itself off and the full-size
images are served. MailKit was upgraded from 4.10.0 to 4.18.2 for its advisory.
