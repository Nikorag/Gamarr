# Troubleshooting

Start with **System > Status**: problems Gamarr can detect itself are listed there as health checks, each with a
link to [Health checks](health-checks.md).

## Where things are

Gamarr keeps its settings, database, logs and backups in its data folder:

| Install | Data folder |
| --- | --- |
| Docker image | `/config` inside the container (the volume you mounted there) |
| Debian package (systemd unit) | `/var/lib/gamarr` |
| Windows | `C:\ProgramData\Gamarr` |
| Linux and macOS, run by hand | `~/.config/Gamarr` for the user running Gamarr |

Any install can use another folder by starting Gamarr with `-data=<folder>`.

The data folder holds:

- `config.xml`: start-up settings (port, URL base, authentication, API key, log level).
- `gamarr.db`: the database.
- `logs/`: log files.
- `Backups/`: scheduled, manual and pre-update backups.

Settings in `config.xml` can also be given as environment variables named `Gamarr__<Section>__<Name>`, for example
`Gamarr__Server__Port`, `Gamarr__Auth__Method` or `Gamarr__Log__Level`. **An environment variable wins over
`config.xml`**: if a value seems to ignore your edits, check the container's or service's environment.

## Logs

Log files are in the `logs` folder of the data folder:

- `gamarr.txt`: information, warnings and errors.
- `gamarr.debug.txt`: debug detail, written when the log level is Debug or Trace.
- `gamarr.trace.txt`: written only when the log level is Trace.

You can read and download them in **System > Log Files**. In Docker the console output is also in
`docker logs gamarr`. Set `Gamarr__Log__ConsoleFormat=Clef` for JSON console logs.

### Debug logging

Set **Settings > General > Logging > Log Level** to **Debug** (the default) or **Trace**, reproduce the problem, then
read `gamarr.debug.txt` or `gamarr.trace.txt`. Trace logs grow fast; set the level back afterwards. The level can
also be set with `Gamarr__Log__Level`.

When you report a problem at <https://github.com/Nikorag/gamarr/issues>, include the relevant part of the debug log.
Check it first: logs can contain paths, host names and release titles you may not want to share.

## The database is corrupt

Gamarr stops at start-up with "Database file: ... is corrupt, restore from backup if available".

1. Stop Gamarr.
2. Copy the whole data folder somewhere safe before changing anything.
3. Restore a backup: open the newest zip in the `Backups` folder (`scheduled`, `manual` or `update`), and replace
   `gamarr.db` in the data folder with the one in the zip. Delete any `gamarr.db-wal` and `gamarr.db-shm` files next to
   the old database.
4. Start Gamarr.

If Gamarr still starts, you can restore from **System > Backup** instead; restore only accepts a Gamarr backup
(`gamarr.db`), not a Sonarr one.

Without a usable backup you can try to recover the data with the `sqlite3` tool, for example
`sqlite3 gamarr.db ".recover" | sqlite3 gamarr-recovered.db`, then replace `gamarr.db` with the recovered file.

To avoid corruption, keep the data folder on local storage. SQLite is unreliable on network shares (NFS, SMB), so
don't put `/config` on one.

## Authentication is required

Gamarr requires authentication. If none is set up, the web interface shows an **Authentication Required** window
asking you to choose an **Authentication Method** and enter a username and password before you can continue.

- **Forms (Login Page)** is the usual choice.
- **Authentication Required** can be set to **Disabled for Local Addresses**, so devices on your local network don't
  need to log in. Requests from other addresses still do.
- **External** means a reverse proxy in front of Gamarr handles authentication. Only use it if the proxy really does
  authenticate every request; otherwise anyone who can reach Gamarr has full access.

The same settings are in **Settings > General > Security**, or as `Gamarr__Auth__Method` (`Forms` or `External`) and
`Gamarr__Auth__Required` (`Enabled` or `DisabledForLocalAddresses`). The Docker Compose example sets both.

API requests always need the API key (see [API](api.md)).

## I am locked out

If you forgot the username or password:

1. Stop Gamarr.
2. If you set `Gamarr__Auth__Method` as an environment variable (the Docker Compose example does), remove it or set it
   to `None`, because it overrides `config.xml`.
3. Otherwise open `config.xml` in the data folder and change the authentication method to `None`:

   ```xml
   <AuthenticationMethod>None</AuthenticationMethod>
   ```

4. Start Gamarr and open the web interface. The **Authentication Required** window appears: choose **Forms (Login
   Page)** and enter a new username and password.
5. If you removed the environment variable, you can add it back with `Forms` now.

While the method is `None`, anyone who can reach Gamarr can use it, so do this quickly or while Gamarr is not exposed.

## Gamarr cannot see files on a network drive

Gamarr can only use paths it can open itself, as the user it runs as.

- **Docker**: the share must be mounted on the host and passed into the container as a volume. Paths in Gamarr are
  container paths (`/roms`, `/downloads`), not host paths or `\\server\share` paths.
- **Kubernetes**: the example kustomization mounts ROMs and downloads from NFS; check the server and paths in
  `deploy/kubernetes/storage.yaml` and that the pod's user may read and write them.
- **Windows**: mapped drive letters (`Z:\`) belong to the user who mapped them and are not visible to a service.
  Use the UNC path (`\\server\share\games`) instead, and run the Gamarr service as a user that has access to the share.
- **Linux**: mount the share (for example in `/etc/fstab`) with an owner, group or permissions that let Gamarr's user
  read and write. A read-only mount shows up as the [read-only mount](health-checks.md#series-mount-ro) health check.

Keep `config.xml` and `gamarr.db` on local disk even when the library is on a share.

## Imports are not happening

Check, in order:

1. **Completed download handling is on**: **Settings > Download Clients > Completed Download Handling > Enable**.
2. **The queue says why**: open **Activity > Queue**; an item that can't be imported shows a warning icon with the
   reason.
3. **Gamarr can see the files**: the path the download client reports must exist for Gamarr. Look for
   [remote path mapping](health-checks.md#bad-remote-path-mapping) or
   [Docker](health-checks.md#docker-bad-remote-path-mapping) health checks, and see
   [Download clients](download-clients.md#docker-path-tips).
4. **The download is in Gamarr's category**: Gamarr only reads its own category (`gamarr` by default).
5. **The download was grabbed by Gamarr**: a download someone else put in the category is imported automatically only
   when its title matches one game unambiguously and at or above the match confidence threshold. Otherwise use
   **Manual Import** from the queue item.
6. **The files are usable**: empty files, cue sheets pointing at missing tracks, missing discs of a set, encrypted or
   unsafe archives, and archives above the size limits are refused. The reason is on the queue item and in the logs.
7. **Permissions**: Gamarr's user must be able to read the download and write to the root folder.

## Wrong matches

Gamarr only grabs and imports automatically when a release matches exactly one game in your library with enough
confidence (see [How releases are matched](indexers.md#how-releases-are-matched)). If a release is wrong anyway:

- In **Activity > Queue**, remove it with **Blocklist** so it isn't grabbed again; or in **Activity > History**, mark
  the grab as failed.
- Raise **Settings > Indexers > Options > Match Confidence Threshold** if wrong games (sequels, ports, hacks) are
  being grabbed. Below 80% this is more likely.
- Use custom formats and the quality profile to reject the region, flags (hack, translation, beta...) or image format
  you don't want.

If the right release isn't being grabbed because its match is ambiguous or below the threshold, use
**Interactive Search** on the game's page and grab it for the platform release yourself.

If a game was added with the wrong metadata (the wrong game from the source), delete it and add it again. You can
search by id, for example `igdb:1074`, to pick the exact entry.

## Permissions

- **Docker**: the container runs as UID/GID 1000 unless you set another user (`GAMARR_UID`/`GAMARR_GID` in the Compose
  example). That user must own, or be able to read and write, `/config`, `/roms` and `/downloads` on the host.
- **Debian package**: the service runs as the `gamarr` user. Give it access to your library and download folders,
  for example by adding it to a group that owns them.
- The download client must create files that Gamarr's user can read and, for moves, delete. Setting the client's
  umask to `002` with a shared group usually works.

Health checks that point to permissions: [Permissions error](health-checks.md#permissions-error),
[Cannot write recycle bin](health-checks.md#cannot-write-recycle-bin),
[Read-only mount](health-checks.md#series-mount-ro).

## Docker paths

- Paths inside Gamarr are always container paths. Add root folders as `/roms/...`, not as the host path.
- Mount the downloads folder at the same path in Gamarr's container as in the download client's container, or add a
  remote path mapping. See [Docker path tips](download-clients.md#docker-path-tips).
- For hardlinks, `/roms` and `/downloads` must be on one file system and inside one mount.
- Keep `/config` on local storage.

## Port in use

Gamarr listens on port **6464** (6465 for SSL). If it stops at start-up with an "address already in use" error,
another program (or another copy of Gamarr) is using the port, or the user lacks permission to bind it.

- Stop the other program, or choose another port: **Settings > General > Port**, `<Port>` in `config.xml`, or
  `Gamarr__Server__Port`.
- In Docker, change only the host side of the port mapping (for example `"8080:6464"`, or `GAMARR_PORT` in the
  Compose example) and leave the container on 6464.

## Still stuck

Search or open an issue at <https://github.com/Nikorag/gamarr/issues>, with your Gamarr version (**System >
Status**), how you installed it, what you expected, what happened, and the relevant debug log lines.
