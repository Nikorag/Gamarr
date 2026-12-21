# Running Gamarr on Kubernetes

[`deploy/kubernetes`](../deploy/kubernetes) is a [kustomization](https://kustomize.io) that runs Gamarr with its
configuration on local storage and the ROM library and downloads on NFS. The reasoning is in
[ADR 0009](adr/0009-deployment.md).

- [What it creates](#what-it-creates)
- [Before you apply](#before-you-apply)
- [Apply](#apply)
- [Storage](#storage)
- [Settings and secrets](#settings-and-secrets)
- [Probes](#probes)
- [One replica, Recreate strategy](#one-replica-recreate-strategy)
- [Security context](#security-context)
- [Ingress](#ingress)
- [Download client paths](#download-client-paths)
- [Upgrading](#upgrading)

## What it creates

Everything goes in the `gamarr` namespace.

| File | Resource |
|------|----------|
| `namespace.yaml` | Namespace `gamarr` |
| `configmap.yaml` | ConfigMap `gamarr`: environment variables for Gamarr |
| `storage.yaml` | PVC `gamarr-config` (2Gi, ReadWriteOnce, default storage class); NFS PersistentVolumes and PVCs `gamarr-roms` (1Ti) and `gamarr-downloads` (500Gi), ReadWriteMany |
| `deployment.yaml` | Deployment `gamarr`: one replica, `Recreate` strategy, probes, non-root security context |
| `service.yaml` | Service `gamarr` on port 6464 (ClusterIP) |
| `ingress.yaml` | Optional Ingress; **not** listed in `kustomization.yaml` until you uncomment it |

The image is `ghcr.io/nikorag/gamarr`, with the tag set in `kustomization.yaml` (`newTag: latest`).

## Before you apply

1. **NFS**: in `storage.yaml`, replace `nas.example.lan`, `/export/roms` and `/export/downloads` with your NFS
   server and exports, and adjust the sizes. Or replace the two PersistentVolumes with your own storage class.
2. **Config storage**: `gamarr-config` uses the cluster's default storage class. It must be block or local storage,
   not NFS or SMB (see [Storage](#storage)).
3. **Settings**: review `configmap.yaml` (time zone, authentication, URL base).
4. **API key** (optional): create the `gamarr` secret described in [Settings and secrets](#settings-and-secrets).
5. **Ingress** (optional): edit `ingress.yaml` and uncomment it in `kustomization.yaml`.

## Apply

```sh
kubectl apply -k deploy/kubernetes
kubectl -n gamarr rollout status deployment/gamarr
```

Without an ingress, reach the web interface with a port-forward:

```sh
kubectl -n gamarr port-forward svc/gamarr 6464:6464
```

Then open `http://localhost:6464` and follow [First run](installation.md#first-run).

## Storage

Gamarr keeps its settings and its SQLite database in `/config`. SQLite relies on file locking that NFS and SMB don't
provide reliably, and a database on a network share can be corrupted. So:

- `/config` → `gamarr-config`, a ReadWriteOnce claim on local or block storage;
- `/roms` → `gamarr-roms`, NFS, ReadWriteMany;
- `/downloads` → `gamarr-downloads`, NFS, ReadWriteMany.

Both NFS claims bind to their volume by name (`volumeName`) with an empty `storageClassName`, and the volumes use
`persistentVolumeReclaimPolicy: Retain`, so deleting the claims never deletes your files.

To have Gamarr hardlink files from seeding torrents instead of copying them, the ROMs and downloads must be on the
same file system and the same mount inside the container. With two separate NFS volumes, Gamarr copies. To get
hardlinks, mount one export that contains both folders and point the root folder and the download client at
sub-folders of it.

## Settings and secrets

The ConfigMap is loaded as environment variables (`envFrom`). Any `config.xml` setting can be set there as
`Gamarr__<Section>__<Name>`; see [Configuration](configuration.md#environment-variables). The example sets:

```yaml
TZ: Etc/UTC
Gamarr__Log__ConsoleFormat: Clef        # JSON logs, one event per line
Gamarr__Auth__Method: Forms
Gamarr__Auth__Required: Enabled
# Gamarr__Server__UrlBase: /gamarr      # when served under a path
```

The Deployment also reads `Gamarr__Auth__ApiKey` from key `api-key` of a Secret named `gamarr`. The reference is
optional: without the secret, Gamarr generates its own API key and stores it in `config.xml`. To fix the key (for
example so other tools can be configured before Gamarr starts):

```sh
kubectl -n gamarr create secret generic gamarr --from-literal=api-key=$(openssl rand -hex 16)
```

Changes to the ConfigMap or Secret take effect when the pod restarts:

```sh
kubectl -n gamarr rollout restart deployment/gamarr
```

## Probes

All three probes call `GET /ping` on the `http` port. `/ping` needs no authentication.

| Probe | Settings |
|-------|----------|
| Startup | every 5 s, up to 60 failures (5 minutes for the first start and database migrations) |
| Liveness | every 30 s, 5 s timeout, restarts after 3 failures |
| Readiness | every 10 s, 5 s timeout |

If you set a URL base, `/ping` answers with a redirect to `<url base>/ping`. Kubernetes counts a redirect as a
success, so the probes keep working; you can also change their `path` to `/gamarr/ping`.

The pod has `terminationGracePeriodSeconds: 60`. Gamarr stops cleanly on SIGTERM, closing the database before it
exits.

Resources: requests of 100m CPU and 256Mi memory, and a 1Gi memory limit. Large imports (extracting big archives,
hashing disc images) are the heaviest work; raise the limit if the pod is killed for memory.

## One replica, Recreate strategy

`replicas: 1` and `strategy: Recreate` are required, not tuning:

- SQLite allows one writer. Two pods on the same config volume would corrupt the database.
- A rolling update would start the new pod before stopping the old one. `Recreate` stops the old pod first.
- `gamarr-config` is ReadWriteOnce, so a second pod on another node couldn't mount it anyway.

Don't scale the Deployment or add a HorizontalPodAutoscaler.

## Security context

The pod runs as UID/GID 1000 (`runAsNonRoot`), with `fsGroup: 1000` (applied only when the volume's root ownership
doesn't match, `fsGroupChangePolicy: OnRootMismatch`) and the `RuntimeDefault` seccomp profile. The container
drops all capabilities and can't escalate privileges.

`fsGroup` does not change ownership on NFS volumes. Make sure UID or GID 1000 can read and write your NFS exports,
or change `runAsUser`, `runAsGroup` and `fsGroup` to match the owner of your files.

## Ingress

`ingress.yaml` is an example for ingress-nginx with TLS:

- host `gamarr.example.lan`, path `/`, to the `gamarr` service's `http` port;
- TLS with the secret `gamarr-tls`.

Change the host, `ingressClassName` and TLS secret, then uncomment `- ingress.yaml` in `kustomization.yaml`.

To serve Gamarr under a path (for example `https://example.com/gamarr`), set `Gamarr__Server__UrlBase: /gamarr` in
the ConfigMap and use `/gamarr` as the Ingress path.

## Download client paths

Gamarr opens finished downloads at the path the download client reports. If the download client runs in the same
cluster and mounts the downloads volume at `/downloads` too, nothing else is needed. Otherwise add a remote path
mapping in **Settings > Download Clients** ([Settings](user-guide/settings.md#remote-path-mappings)); the
[Docker guide](docker.md#paths-between-the-download-client-and-gamarr) has an example.

## Upgrading

Gamarr's in-app updater never offers updates. Upgrade by changing the image: set `newTag` in `kustomization.yaml` to
the new version and apply again.

```sh
kubectl apply -k deploy/kubernetes
kubectl -n gamarr rollout status deployment/gamarr
```

Database migrations run when the new version starts; the startup probe allows five minutes for them.

The Deployment uses `imagePullPolicy: IfNotPresent`, so with the `latest` tag a node that already has an older
`latest` won't pull the new one, and a restart keeps the old version. Pin version tags, or set
`imagePullPolicy: Always` and run `kubectl -n gamarr rollout restart deployment/gamarr` if you track `latest`.
