# Deploying Gamarr

- `compose/`: Docker Compose. Copy `.env.example` to `.env`, set the paths and UID/GID, then `docker compose up -d`.
- `kubernetes/`: a kustomization. Edit the NFS server and paths in `storage.yaml`, then
  `kubectl apply -k deploy/kubernetes`.

Both use the image built from the `Dockerfile` at the repository root, published to
`ghcr.io/nikorag/gamarr` by the Docker workflow (registry paths are lower case), or build locally with
`docker build -t gamarr .`.

The container:

- listens on port 6464 and answers `GET /ping` for health checks;
- keeps its settings, database and logs in `/config`, which belongs on local storage because SQLite is
  unreliable over NFS or SMB;
- expects your library at `/roms` and finished downloads at `/downloads`. Mount downloads at the same path your
  download client reports, or add a remote path mapping in Settings > Download Clients;
- runs as UID/GID 1000 unless you choose another user;
- takes any setting as an environment variable `Gamarr__<Section>__<Name>`, for example `Gamarr__Server__UrlBase`,
  `Gamarr__Auth__ApiKey` or `Gamarr__Log__ConsoleFormat=Clef` for JSON logs.

See docs/adr/0009-deployment.md for the reasoning behind these choices.
