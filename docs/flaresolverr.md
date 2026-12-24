# FlareSolverr for Direct downloads

RomsFun, one of the Direct sources, sits behind Cloudflare. Cloudflare challenges Gamarr's own requests (on Linux it
checks the TLS client, so even a browser's clearance cookie doesn't get them through), and without help a Direct search
or download from RomsFun fails with `403 (Forbidden)`. [FlareSolverr](https://github.com/FlareSolverr/FlareSolverr) is
a small server that loads pages in a real browser. Gamarr uses it only when Cloudflare challenges a request.

## Use Gamarr's FlareSolverr image

**We recommend `ghcr.io/nikorag/gamarr-flaresolverr:latest` over the official image.**

Some RomsFun ROMs ("Restricted PC") are open to guests only on phones: in a desktop browser, RomsFun asks you to sign
in. Gamarr's image is the official FlareSolverr image plus one addition: when a request asks for it, the browser
presents itself as an Android phone. Gamarr asks for that when it loads RomsFun download pages.

|                                   | Official image | Gamarr image |
|-----------------------------------|----------------|--------------|
| Searches challenged by Cloudflare | Yes            | Yes          |
| Most RomsFun downloads            | Yes            | Yes          |
| "Restricted PC" RomsFun downloads | No (fails with a message saying so) | Yes |

Requests that don't ask for a phone are handled exactly as by the official image, so Prowlarr, Jackett and other apps
can share it. The image is built for amd64 and arm64. `:latest` follows the newest build; `:v3.5.2` pins the
FlareSolverr version it is built on.

## Run it

Docker:

```bash
docker run -d --name flaresolverr --restart unless-stopped -p 8191:8191 ghcr.io/nikorag/gamarr-flaresolverr:latest
```

Docker Compose, next to Gamarr:

```yaml
services:
  flaresolverr:
    image: ghcr.io/nikorag/gamarr-flaresolverr:latest
    container_name: flaresolverr
    restart: unless-stopped
    ports:
      - "8191:8191"
```

Kubernetes: run it as its own Deployment and Service, or as a sidecar container in another pod, with container
port 8191. Gamarr reaches it through that pod's Service, for example `http://prowlarr:8191` for a sidecar in the
Prowlarr pod.

If you already run the official image for other apps, you can replace it with this one.

## Point Gamarr at it

Set **FlareSolverr URL** in both halves of the Direct pair (see [Direct pairs](supported-providers.md#direct-pairs)):

1. **Settings > Download Clients >** your **Direct Download** client: **FlareSolverr URL**, for example
   `http://flaresolverr:8191`. This handles downloads from RomsFun.
2. **Settings > Indexers >** your **Direct** indexer: **FlareSolverr URL**, the same address. This handles searches
   that Cloudflare challenges.

Use an address Gamarr's container can reach: the service name on a shared Docker network or in Kubernetes, otherwise
`http://<host>:8191`. `localhost` means Gamarr's own container.

The download client also has **FlareSolverr Timeout** (advanced settings, 60 seconds by default): how long
FlareSolverr may take to load a page. Raise it if downloads fail with a timeout on a slow machine.

## What to expect

- **Searches are slower.** Each RomsFun search through FlareSolverr takes about 10 to 25 seconds, and a search sends
  one request per query, so an interactive search can take half a minute. Wait for it to finish: searching again
  meanwhile only queues more work.
- **Downloads take a little longer to start.** RomsFun shows a countdown before each download, and Gamarr waits for
  it in the browser.
- **The mirror is chosen for you.** On a RomsFun page with several files, Gamarr prefers retail dumps in the game's
  preferred regions (see [DirectDownload](supported-providers.md#directdownload)).

## Troubleshooting

| In Gamarr's log | Cause | Fix |
|---|---|---|
| `Direct provider romsfun failed ... 403 (Forbidden)` | The Direct indexer has no FlareSolverr URL | Set it on the indexer |
| `RomsFun GET request ... returned 403 (Forbidden). Cloudflare challenged the request: set a FlareSolverr URL ...` | The download client has no FlareSolverr URL | Set it on the client |
| `RomsFun restricts this ROM on desktop browsers to signed-in members ...` | The official FlareSolverr image is in use | Switch to `ghcr.io/nikorag/gamarr-flaresolverr` |
| `Unable to reach FlareSolverr at ...`, or `FlareSolverr failed: ...` with a timeout | Wrong address, or FlareSolverr is down or slow | Check the URL from Gamarr's container; raise **FlareSolverr Timeout** |

FlareSolverr's own log shows each request Gamarr sends (`Incoming request => POST /v1`). If nothing appears there
during a search, Gamarr isn't using it: check the URL on the indexer.

More general help is in [Troubleshooting](troubleshooting.md).
