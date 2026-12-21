# Download clients

Gamarr sends the releases it grabs to a download client, follows them in the queue, and imports the finished files
into your library. Add clients in **Settings > Download Clients**.

## Supported clients

Usenet:

- SABnzbd
- NZBGet
- NZBVortex
- Download Station (Synology, usenet)
- Pneumatic
- Usenet Blackhole

Torrent:

- qBittorrent
- Transmission
- Deluge
- rTorrent
- uTorrent
- Vuze
- Flood
- Hadouken
- Aria2
- Download Station (Synology, torrent)
- Freebox Download
- Torrent Blackhole

These are the download clients Gamarr inherits from Sonarr. Only a blackhole client has been exercised end to end
during development; the others use Sonarr's code with Gamarr's category defaults. See
[Supported providers](supported-providers.md) for a short note on each.

Each client has the usual Sonarr settings (host, port, credentials, priority), plus:

- **Client Priority**: when several clients of one protocol are enabled, the lowest number is used first.
- **Tags**: limit a client to games with a matching tag.
- **Remove Completed** and **Remove Failed**: see [Completed download handling](#completed-download-handling).

## Categories

Every client that supports categories, labels or tags defaults to the category **`gamarr`** (qBittorrent, SABnzbd,
NZBGet, NZBVortex, Deluge, rTorrent, uTorrent, Transmission, Flood, Hadouken). Clients that only support folders
(Download Station, Freebox Download) use the category as a sub-folder of the download folder.

Keep the category set. With a category, Gamarr only asks the client for (or only reads) downloads in that category,
so it does not see or touch downloads that belong to Sonarr, Radarr or anything else using the same client in their
own categories:

- Gamarr adds its grabs to the category.
- Downloads outside the category are not read at all.
- A download that someone else put in the `gamarr` category is shown in the queue (if **Show Unknown Game Items** is
  on in the queue options). It is imported automatically only when its title matches one game in your library
  unambiguously and at or above the **Match Confidence Threshold** (see [Indexers](indexers.md#how-releases-are-matched)).
  Otherwise it waits for a manual import.
- Gamarr never marks as failed, blocklists or removes a download it did not grab.

If you clear the category, most clients return every download to Gamarr, including other applications'. Gamarr then
shows them in the queue but never imports one it didn't grab, because nothing marks it as Gamarr's. Give Gamarr
its own category, and don't share it with Sonarr or Radarr.

Some notes per client:

- **Transmission**: Transmission 4.0 and later supports labels, which Gamarr uses as the category. Older versions
  (and Vuze) have no labels, so the category becomes a sub-folder of the download directory. Category and Directory
  can't both be set.
- **SABnzbd**: the category must exist in SABnzbd, and Gamarr's category must not have TV, movie or date sorting
  enabled. **Test** reports both.
- **Aria2** and **Pneumatic** have no category support. Don't point Gamarr at an Aria2 instance that other
  applications also use.
- **Blackhole** clients write the `.nzb` or `.torrent` into a folder for another program to pick up, and watch a
  second folder for finished downloads. Those downloads have no download id, so Gamarr links them to its grab by
  title within the last 30 days.

### Post-import category

qBittorrent and some other torrent clients have a **Post-Import Category**. Gamarr moves the torrent to this category
after importing it, so it can keep seeding without being processed again. Leave it blank to keep the same category.

## Completed download handling

**Settings > Download Clients > Completed Download Handling > Enable** turns on automatic import. When it is on,
Gamarr checks its clients regularly and imports each finished download:

- Archives (zip, 7z, rar) are kept when the platform's emulators load them and they hold one game, otherwise
  extracted, after safety checks (paths, links, encryption, size and compression limits).
- Multi-disc sets, cue/gdi/ccd sheets and m3u playlists are checked for missing or empty files.
- Files are moved (usenet, extracted files) or hardlinked/copied (torrents that are still seeding) into the root
  folder's layout. CRC32, MD5 and SHA-1 are recorded for each file.
- A download is imported once. If an import fails, the queue item says why and you can use **Manual Import** from the
  queue to choose the platform release and copies to import.

Per client:

- **Remove Completed**: remove downloads from the client's history after Gamarr has imported them. Torrents are only
  removed once they have reached the client's seeding goals. Only downloads Gamarr grabbed are removed: one you put in
  the `gamarr` category by hand stays in the client after it is imported.
- **Remove Failed**: remove failed downloads from the client.

In **Options**, **Redownload Failed** searches again for a release when a grabbed download fails.

Turn the client's own "remove completed" off: if the client deletes downloads before Gamarr imports them, a health
check warns you ([Download client removes completed downloads](health-checks.md#download-client-removes-completed-downloads)).

## Remote path mappings

The download client reports where it saved each download. Gamarr must be able to open that path itself. When the
client runs on another computer, or in another container that sees the files at a different path, add a mapping in
**Settings > Download Clients > Remote Path Mappings**:

- **Host**: the client's host name exactly as entered in the client settings.
- **Remote Path**: the path the client reports, for example `/data/downloads/`.
- **Local Path**: the same folder as Gamarr sees it, for example `/downloads/`.

You do not need a mapping when Gamarr and the client see the downloads at the same path.

## Docker path tips

The Gamarr container uses three volumes:

- `/config`: settings, database (`gamarr.db`) and logs. Keep it on local storage: SQLite is unreliable over NFS or
  SMB.
- `/roms`: your game library; add it (or a folder in it) as a root folder in **Settings > Media Management**.
- `/downloads`: finished downloads.

The simplest set-up is to mount the downloads folder at the **same path in both containers**, so the path the client
reports also exists in Gamarr's container. For example, if qBittorrent saves to `/downloads/gamarr`, mount the same
host folder at `/downloads` in both containers. If the paths differ, add a remote path mapping.

To have Gamarr hardlink rather than copy finished torrents, `/roms` and `/downloads` must be on the same file system,
and ideally under one shared host folder mounted once (for example `/data` containing `downloads` and `roms`).
Two separate bind mounts are treated as different file systems by the kernel, so hardlinks between them fail and
Gamarr copies instead.

The container runs as UID/GID 1000 unless you choose another user (`GAMARR_UID` / `GAMARR_GID` in the Compose
example). That user needs read and write access to `/roms` and `/downloads`, and the download client must write files
that this user can read.

Don't download into a root folder: a health check warns when a client saves into a library root folder
([Downloads in root folder](health-checks.md#downloads-in-root-folder)).

If something doesn't import, see [Troubleshooting](troubleshooting.md#imports-are-not-happening).
