# ADR 0008: DAT verification and RomM

Status: accepted (2026-12-21)

## DATs

DAT files (No-Intro, Redump, TOSEC) are not freely redistributable, so Gamarr never ships or downloads
them. Users upload them, or point Gamarr at a folder of them. Both formats in use are read: Logiqx XML and
ClrMamePro text. The XML reader ignores DTDs and has no resolver, so a DAT can't make Gamarr read a local
file or a URL. Each DAT is limited to 512 MiB and each zipped pack to 1000 DATs.

A DAT's ROM entries are stored in their own table, indexed by SHA-1, MD5, CRC32 and name. The platform is
recognised from the DAT's name by comparing it with platform names in the registry after normalisation.
A name that matches more than one platform is left unassigned for the user to choose.

## Checking files

A file is checked on import, after any change to the DATs for its platform, and on request. Its stored
hashes are compared with the platform's DATs: SHA-1 first, then MD5, then CRC32 together with size. Files
found by the library scan have no hashes yet and are hashed when first checked. A kept archive is checked
by the CRC32 its directory records for the ROM inside, so it is not unpacked.

The result is a label and nothing else, as agreed: a bad dump is imported and kept like any other file.
Compressed disc images can't be compared, because DATs list the raw tracks.

DAT status is not used in quality or custom-format scoring. Releases are scored before download, when there
is nothing to hash.

## RomM

RomM is a Connect provider. It needs RomM 5.4 or later, the first version with `POST /api/tasks/scan`.
Auth uses a client API token (`rmm_…`) sent as a bearer token. A token needs the `tasks.run` scope, which
RomM gives only to admins, plus `platforms.read`, `roms.read` and `me.read`.

Imports and upgrades queue the platform folder (the last part of the release's library path, which is
RomM's `fs_slug`). The queue is sent as a single `quick` scan with `platform_fs_slugs` once per
download-processing cycle. A 409 means RomM is already scanning and is not treated as an error. Deleting a
game's files queues a scan of the whole library, because the deleted release's folder is no longer known.

RomM has no exact-file-name lookup. "Open in RomM" therefore searches the platform with the file name minus
its tags, matches `fs_name` exactly, and links to `{url}/rom/{id}`.
