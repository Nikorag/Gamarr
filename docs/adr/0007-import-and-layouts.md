# ADR 0007: Import, archives and library layouts

Status: accepted (2026-12-21)

## Archives

Downloaded archives (.zip, .7z, .rar) are handled per platform. An archive is kept as it is when the platform's
emulators load that archive format (the platform registry's `archiveExtensions`) and it holds a single game set
in a format the platform uses; otherwise it is inspected and extracted. A global setting can force always or
never extracting.

Archives are read with SharpCompress (MIT). Every entry is inspected before anything is written: entries with
absolute paths, drive letters or `..` segments, links, encrypted entries, more than the entry limit, or more
uncompressed data than the size and compression-ratio limits allow reject the whole archive. Extraction writes
into a staging folder on the destination volume (a dot-folder the library scanner ignores) and the result is
moved into place, so a failed extraction never leaves partial files in the library.

## Layouts

The folder layout is chosen per root folder, so one EmuDeck library and one RomM library can exist side by
side. Presets:

| Layout   | Platform folder                       | Root folder is            |
|----------|---------------------------------------|---------------------------|
| EmuDeck  | `<root>/<EmuDeck folder>/`            | EmuDeck's `Emulation/roms` |
| RomM     | `<root>/roms/<RomM slug>/`            | RomM's library folder ("Structure A") |
| Combined | `<root>/roms/<EmuDeck folder>/`       | EmuDeck's `Emulation` folder, also mounted as RomM's library |
| Custom   | a template, e.g. `{PlatformShortName}` | anything                  |

A single-file game is stored directly in the platform folder. A game of several files (multi-disc sets, cue/bin
tracks, games shipped as folders) is stored in its own sub-folder, which RomM reads as one multi-file game.
File names are kept as released: DAT-style names are already canonical. Multi-disc sets for platforms that use
playlists get an `.m3u` listing each disc's entry point.

Folder identifiers were checked against the projects' own sources on 2026-12-21: every registry `emuDeckFolder`
exists in EmuDeck's `roms` template (github.com/dragoonDorise/EmuDeck, `roms/`), and every `romMSlug` is a member
of RomM's `UniversalPlatformSlug` (github.com/rommapp/romm, `backend/utils/platform_slugs.py`). RomM's docs state
it also recognises ES-DE folder names (docs.romm.app, Folder Structure), which is what makes the Combined layout
readable by both.

## Milestones

1D-1: archive inspection and extraction, validation, multi-disc and M3U/CUE handling, checksums, move/copy/hardlink,
layouts, automatic import of completed downloads, manual import.
1D-2: DAT checksum verification and RomM API integration.
