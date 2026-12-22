# Library organisation

This page explains where Gamarr puts games, how it names and groups their files, and how it reads a collection that
already exists. The design is recorded in [ADR 0007](adr/0007-import-and-layouts.md).

- [Root folders and layouts](#root-folders-and-layouts)
- [Platform folders](#platform-folders)
- [Inside a platform folder](#inside-a-platform-folder)
- [Multi-disc games and playlists](#multi-disc-games-and-playlists)
- [Archives](#archives)
- [What an import does](#what-an-import-does)
- [Several copies of a game](#several-copies-of-a-game)
- [Library scan](#library-scan)
- [Ambiguous matches](#ambiguous-matches)
- [What Gamarr does not do](#what-gamarr-does-not-do)

## Root folders and layouts

A root folder is the top of a library. Each root folder has a **layout**, chosen in
**Settings > Media Management > Root Folders**, which decides the platform folders inside it. Different root folders
can have different layouts, so an EmuDeck library and a RomM library can sit side by side.

| Layout (label in Gamarr) | Platform folder | Point the root folder at |
|--------------------------|-----------------|--------------------------|
| **EmuDeck** | `<root>/<EmuDeck folder>/` | EmuDeck's `Emulation/roms` folder, or any collection laid out as `<root>/<platform>` |
| **RomM** | `<root>/roms/<RomM folder>/` | RomM's library folder (RomM's "Structure A": `library/roms/<platform>`) |
| **EmuDeck folders under roms/** (Combined) | `<root>/roms/<EmuDeck folder>/` | EmuDeck's `Emulation` folder, when the same folder is also RomM's library |
| **Custom** | `<root>/<template>/` | Anything |

The combined layout works for RomM because RomM also recognises ES-DE folder names, which EmuDeck uses.

![Media Management](images/media-management.png)

### Custom templates

A custom layout's **Platform Folder** is a template made of these tokens:

| Token | Super Nintendo | PlayStation |
|-------|----------------|-------------|
| `{PlatformId}` | `snes` | `psx` |
| `{PlatformName}` | `Super Nintendo Entertainment System` | `Sony PlayStation` |
| `{PlatformShortName}` | `SNES` | `PS1` |
| `{EmuDeckFolder}` | `snes` | `psx` |
| `{RomMSlug}` | `snes` | `psx` |
| `{Manufacturer}` | `Nintendo` | `Sony` |

Rules:

- At least one token, so platforms don't share a folder.
- No other tokens, no absolute path, no `.` or `..` segments: the folder must be inside the root folder.
- `/` (or `\`) makes sub-folders. `{Manufacturer}/{PlatformShortName}` gives `Nintendo/SNES` and `Sony/PS1`.
- Characters that aren't allowed in file names (`< > : " / \ | ? *`) become spaces, and trailing dots and spaces are
  removed.

The template is checked when you save. The dialog shows an example folder as you type.

### Changing a layout

Changing a root folder's layout moves nothing. Games already in the library stay where they are, and new imports for
them keep going to the folder they are already in. Games added afterwards use the new layout.

## Platform folders

Gamarr supports 51 platforms. Their folder names come from the platform registry
(`src/NzbDrone.Core/Platforms/platforms.json`). The EmuDeck names were checked against EmuDeck's `roms` folder
template and the RomM names against RomM's platform slugs on 2026-12-21; the PC and current-console rows on
2026-12-22. EmuDeck has no folder for those platforms (its `pc` folder is for DOS games), so the EmuDeck layout uses
the platform id, shown in italics.

"Archives kept" lists the archive formats kept as they are when the archive holds a single ROM (see
[Archives](#archives)). "Multi-disc" is how the platform handles games of several discs: `.m3u` means Gamarr writes
a playlist; "folder" means the discs are kept together in the game's folder.

| Platform | Id | EmuDeck folder | RomM folder | Archives kept | Multi-disc |
|----------|----|----------------|-------------|---------------|------------|
| Nintendo Entertainment System | `nes` | `nes` | `nes` | .zip, .7z | — |
| Super Nintendo Entertainment System | `snes` | `snes` | `snes` | .zip, .7z | — |
| Nintendo 64 | `n64` | `n64` | `n64` | .zip, .7z | — |
| Game Boy | `gb` | `gb` | `gb` | .zip, .7z | — |
| Game Boy Color | `gbc` | `gbc` | `gbc` | .zip, .7z | — |
| Game Boy Advance | `gba` | `gba` | `gba` | .zip, .7z | — |
| Nintendo DS | `nds` | `nds` | `nds` | .zip, .7z | — |
| Nintendo 3DS | `3ds` | `n3ds` | `3ds` | — | — |
| Nintendo GameCube | `gc` | `gc` | `ngc` | — | .m3u |
| Nintendo Wii | `wii` | `wii` | `wii` | — | — |
| Nintendo Wii U | `wiiu` | `wiiu` | `wiiu` | — | — |
| Nintendo Switch | `switch` | `switch` | `switch` | — | — |
| Sony PlayStation | `psx` | `psx` | `psx` | .zip, .7z | .m3u |
| Sony PlayStation 2 | `ps2` | `ps2` | `ps2` | — | .m3u |
| Sony PlayStation 3 | `ps3` | `ps3` | `ps3` | — | folder |
| Sony PlayStation Portable | `psp` | `psp` | `psp` | — | — |
| Sony PlayStation Vita | `psvita` | `psvita` | `psvita` | .zip | — |
| Sega Master System | `sms` | `mastersystem` | `sms` | .zip, .7z | — |
| Sega Mega Drive / Genesis | `genesis` | `genesis` | `genesis` | .zip, .7z | — |
| Sega Mega CD / Sega CD | `segacd` | `segacd` | `segacd` | .zip, .7z | .m3u |
| Sega 32X | `sega32x` | `sega32x` | `sega32` | .zip, .7z | — |
| Sega Saturn | `saturn` | `saturn` | `saturn` | .zip, .7z | .m3u |
| Sega Dreamcast | `dreamcast` | `dreamcast` | `dc` | .zip, .7z | .m3u |
| Sega Game Gear | `gamegear` | `gamegear` | `gamegear` | .zip, .7z | — |
| Atari 2600 | `atari2600` | `atari2600` | `atari2600` | .zip, .7z | — |
| Atari 5200 | `atari5200` | `atari5200` | `atari5200` | .zip, .7z | — |
| Atari 7800 | `atari7800` | `atari7800` | `atari7800` | .zip, .7z | — |
| Atari Lynx | `lynx` | `atarilynx` | `lynx` | .zip, .7z | — |
| Atari Jaguar | `jaguar` | `atarijaguar` | `jaguar` | .zip, .7z | — |
| SNK Neo Geo | `neogeo` | `neogeo` | `neogeoaes` | — | — |
| Arcade | `arcade` | `arcade` | `arcade` | — | — |
| MAME | `mame` | `mame` | `mame` | — | — |
| Commodore 64 | `c64` | `c64` | `c64` | .zip, .7z | .m3u |
| Commodore Amiga | `amiga` | `amiga` | `amiga` | .zip, .7z | .m3u |
| MS-DOS | `dos` | `dos` | `dos` | .zip, .7z | folder |
| NEC PC Engine / TurboGrafx-16 | `pcengine` | `pcengine` | `tg16` | .zip, .7z | — |
| NEC PC Engine CD / TurboGrafx-CD | `pcenginecd` | `pcenginecd` | `turbografx-cd` | .zip, .7z | .m3u |
| Bandai WonderSwan | `wonderswan` | `wonderswan` | `wonderswan` | .zip, .7z | — |
| Bandai WonderSwan Color | `wonderswancolor` | `wonderswancolor` | `wonderswan-color` | .zip, .7z | — |
| MSX | `msx` | `msx` | `msx` | .zip, .7z | .m3u |
| MSX2 | `msx2` | `msx2` | `msx2` | .zip, .7z | .m3u |
| Windows PC | `win` | *`win`* | `win` | — | folder game |
| Mac | `mac` | *`mac`* | `mac` | — | folder game |
| Linux | `linux` | *`linux`* | `linux` | — | folder game |
| Microsoft Xbox | `xbox` | `xbox` | `xbox` | — | — |
| Microsoft Xbox 360 | `xbox360` | `xbox360` | `xbox360` | — | — |
| Microsoft Xbox One | `xboxone` | *`xboxone`* | `xboxone` | — | folder game |
| Microsoft Xbox Series X\|S | `xboxseries` | *`xboxseries`* | `series-x-s` | — | folder game |
| Sony PlayStation 4 | `ps4` | `ps4` | `ps4` | — | — |
| Sony PlayStation 5 | `ps5` | *`ps5`* | `ps5` | — | folder game |
| Nintendo Switch 2 | `switch2` | *`switch2`* | `switch-2` | — | folder game |

Arcade, MAME and Neo Geo list `.zip` and `.7z` as game files: a romset's zip is the game, and its contents are chip
dumps, not separate ROMs. Gamarr keeps these archives whole on import whatever the **Archives** setting, and the
[library scan](#library-scan) picks up existing romsets as they are.

## Platform folder names

The EmuDeck and RomM folder names in the table above are the defaults. If your frontend or RomM install uses a
different name for a platform (for example `ps1` instead of `psx`), change it in **Settings > Media Management >
Platform Folders**. A name is a single folder, not a path, and two platforms can't share one. Games already in the
library stay where they are; imports and library scans from then on use the new name. Root folders with the
**Custom** layout build their folders from their template instead.

## Inside a platform folder

File names are kept exactly as released. DAT-style names (No-Intro, Redump, TOSEC) are already canonical, so Gamarr
does not rename files.

- **A game of one file** goes directly in the platform folder.
- **A game of several files** (discs, a cue sheet and its tracks, a game shipped as several files) goes in its own
  sub-folder, named after the set: the file name without its disc and track tags. RomM reads such a folder as one
  multi-file game.

Example with the EmuDeck layout and the root folder at `/roms`:

```text
/roms/
├── snes/
│   ├── Chrono Trigger (USA).sfc
│   └── Super Mario World (USA).zip                    ← kept archive holding one ROM
├── psx/
│   ├── Final Fantasy VII (USA)/
│   │   ├── Final Fantasy VII (USA).m3u                ← written by Gamarr
│   │   ├── Final Fantasy VII (USA) (Disc 1).chd
│   │   ├── Final Fantasy VII (USA) (Disc 2).chd
│   │   └── Final Fantasy VII (USA) (Disc 3).chd
│   └── Crash Bandicoot (USA)/
│       ├── Crash Bandicoot (USA).cue
│       └── Crash Bandicoot (USA).bin
└── mastersystem/
    └── Alex Kidd in Miracle World (USA, Europe).sms
```

The same games with the RomM layout and the root folder at `/library`:

```text
/library/roms/
├── snes/Chrono Trigger (USA).sfc
├── psx/Final Fantasy VII (USA)/...
└── sms/Alex Kidd in Miracle World (USA, Europe).sms
```

Sub-folders inside a download are not kept: all of a set's files go into the one set folder. If two files of a set
would end up with the same name, the import stops with an error.

## PC games and folder games

On PC (Windows, Mac, Linux) and on Xbox One, Xbox Series, PlayStation 5 and Switch 2, a game is not a ROM. It is a
folder: an installer and its parts, a disc image with its extras, or an installed game. Gamarr treats the whole
download as one copy of the game:

- every file in it belongs to the game except download leftovers (`.nfo`, `.sfv`, `.md5`, `.sha1`, `.url`, `.diz`,
  `.par2`, `.torrent`, `.nzb`, `Thumbs.db`, `.DS_Store`);
- it goes in a folder named after the download, and its sub-folders are kept as they are;
- a download that is only an archive is extracted; archives beside other files are the game's own and stay packed;
- files are not hashed, because there are no DATs for these games to check them against.

The game's starting point, shown on the game page, is its installer (`setup*.exe`, then `install*.exe`), else its
disc image, else the executable nearest the top of the folder.

```text
/roms/win/
├── The Witcher 3 GOG/
│   ├── setup_the_witcher_3_4.04_(12345).exe
│   ├── setup_the_witcher_3_4.04_(12345)-1.bin
│   └── setup_the_witcher_3_4.04_(12345)-2.bin
└── Half-Life/
    ├── hl.exe
    └── valve/...
```

In a [library scan](#library-scan) each folder under a PC platform folder is one game, and a loose file there (an
ISO or an installer) is a game of its own.

## Updates and DLC

Each platform release has a **base game** and can have **updates** and **DLC**. Each is tracked on its own, with its
own files:

- **DLC** is listed from IGDB when a game is refreshed (its DLC and expansions on that platform). New DLC starts
  unmonitored; monitor the DLC you want from **DLC and updates** on the game page. DLC found in your library or in a
  download that IGDB doesn't list is added under its own name.
- **Updates** are known from release and file names only, by their version (`v1.2.3`, `Update 1.04`, `[v196608]`).
  Nothing lists updates ahead of time. A platform release grabs updates newer than the newest one held only when
  **Monitor Updates** is on in its settings (off by default).
- A release named "Game incl. DLC" or "Game + all DLC" is the game itself.

Gamarr reads what a release is from its name: `<game title> <DLC name> DLC`, `<game title> Season Pass`,
`<game title> Update v1.2`. A DLC release must name the DLC; one that says only "DLC" is refused, because Gamarr can't
tell which DLC it is.

Updates and DLC go in the game's own folder, in the layout RomM reads:

```text
/roms/switch/Mario Kart 8 Deluxe/
├── Mario Kart 8 Deluxe [0100152000022000][v0].nsp
├── update/
│   └── Mario Kart 8 Deluxe Update v3.0.1/
│       └── Mario Kart 8 Deluxe [0100152000022800][v196608].nsp
└── dlc/
    └── Mario Kart 8 Deluxe Booster Course Pass/
        └── Mario Kart 8 Deluxe [0100152000023001].nsp
```

The base game's files are never moved. When the game is a single file in the platform folder, a folder named after
the game is made beside it for its updates and DLC. A library scan reads `update/`, `updates/`, `dlc/` and `dlcs/`
folders inside a game's folder the same way.

A DLC never replaces the game or another DLC. A new update keeps the newest **Updates to Keep** updates (default one)
and moves the older ones to the recycling bin. A platform release counts as available, and leaves **Wanted**, only once
it holds the base game.

Automatic and RSS searches look for updates and DLC as releases appear. Gamarr doesn't search for them on a schedule:
use **Search monitored DLC** and **Search for update** on the game page.

## Multi-disc games and playlists

Files are grouped into one game by their name without disc and track tags. `(Disc 1)`, `(Disk 2)`, `(CD 3)`, `(Disc 1 of 2)` and
unbracketed `Game - Disc 1` are recognised, as are track tags such as `(Track 02)`.

For platforms marked `.m3u` above (PlayStation, PlayStation 2, Sega CD, Saturn, Dreamcast, GameCube, PC Engine CD,
Amiga, Commodore 64, MSX, MSX2), a set of two or more discs gets a playlist named after the set, in the set folder,
unless the download already included one. It lists each disc's entry point (its cue sheet, or its image), one per
line, relative to the playlist:

```text
Final Fantasy VII (USA) (Disc 1).chd
Final Fantasy VII (USA) (Disc 2).chd
Final Fantasy VII (USA) (Disc 3).chd
```

Point your emulator frontend at the `.m3u` to get disc swapping.

Before importing a set, Gamarr checks it: empty files, cue/gdi/ccd sheets that point at missing files or outside the
set, missing discs, and sets with no game file are refused with a message in the queue.

## Archives

Downloaded `.zip`, `.7z` and `.rar` archives (including multi-volume rar) are handled according to **Archives** in
**Settings > Media Management**:

- **Keep when the platform loads it** (default): an archive is kept as it is when its format is in the platform's
  "Archives kept" list and it holds exactly one ROM in one of the platform's formats. Anything else (disc images, cue
  sheets, several files, `.rar`) is extracted.
- **Always extract**: every archive is extracted.
- The never-extract option: archives the platform can load are kept; others are not imported and are left for you.

Archives inside archives are not opened. Every archive is checked before extraction (no encrypted entries, links,
absolute paths or `..`, and limits on entry count, size and compression ratio). Extraction goes into a hidden
`.gamarr-staging` folder in the root folder, which the library scan ignores, and the staging folder is removed
afterwards.

## What an import does

When a download finishes (or you import one by hand from the queue), Gamarr:

1. finds the game files for the platform and ignores the rest (`.nfo`, `.txt`, `.sfv`, images, `.par2` and so on);
2. extracts archives as described above;
3. groups files into sets and checks them;
4. checks there is enough free space (**Minimum Free Space**, default 100 MB);
5. moves the files into place. Usenet downloads and extracted files are moved. While a torrent is still seeding,
   the files are hardlinked (if **Use Hardlinks instead of Copy** is on and the download is on the same volume) or
   copied;
6. writes the `.m3u` for multi-disc sets;
7. records CRC32, MD5 and SHA-1 for every file, and checks them against your [DATs](user-guide/settings.md#dat-files);
8. applies permissions if **Set Permissions** is on.

Gamarr never overwrites a file it doesn't know about: if a file is already at the destination and isn't the copy being
replaced, the import stops with a message.

A download holding several games is only imported automatically for the sets whose names match the game. If none
match, you are asked to import it manually.

## Several copies of a game

A platform release can hold more than one copy, depending on its **Variants** setting: the best copy only, one per
preferred region, or every variant. Copies sit side by side in the platform folder (or in their own set folders),
each with its original name, for example `Chrono Trigger (USA).sfc` and `Chrono Trigger (Japan).sfc`.

When an upgrade replaces a copy, the old files go to the recycling bin (**Settings > Media Management**), or are
deleted if no recycling bin is set.

Games added with an **Edition** are kept apart from other editions of the same game on that platform.

## Library scan

**Library > Library Scan** reads a root folder and matches what it finds with your metadata sources. A scan is a dry
run: nothing is added until you import the games you select, and files are never moved, renamed or copied.

How it reads the folder:

- **Platform folders**: folders directly under the root folder, or under its `roms/` folder, named after a platform.
  The name can be the platform's EmuDeck folder, RomM folder, id, name, short name or an alternative name, ignoring
  case and punctuation (`snes`, `SNES`, `Super Nintendo`, `sfc`). If a platform folder contains a `roms` folder,
  that is used instead (RomM's "Structure B": `<platform>/roms`). Folders that aren't recognised are listed as "Not
  named after a known platform".
- **Games**:
  - each sub-folder of a platform folder that contains game files is one game (multi-disc sets, games of several
    files);
  - loose files are grouped by title, with region, revision and other tags removed, so `Tetris (World).gb` and
    `Tetris (Japan).gb` are two copies of one game ("Copies: 2").
- **Ignored**: folders named `media`, `images`, `videos`, `manuals`, `screenshots`, `covers`, `boxart`, `snap`,
  `snaps`, `titles`, `saves`, `states`, `savestates`, `bios`, `cheats`, `downloaded_images`, `downloaded_media`,
  `@eaDir` and `#recycle`, and folders starting with `.` or `_`.
- Only files with the platform's extensions count as game files.

Imported games stay where they are: the platform release records the folder they were found in, and later downloads
for that release go to the same place. The last scan of each root folder is kept in memory; after a restart, scan
again before importing.

## Ambiguous matches

Gamarr never guesses which game a file or release is.

- **Library scan**: a game is matched automatically only when exactly one metadata result on the same platform has
  exactly the same title (or alternative title). "Super Mario 64" never matches "Super Mario 64 DS". If several games
  have the title, the result is **Ambiguous** and you choose one; if none has it exactly, the result is
  **No exact match** with up to five suggestions. Files that belong to a game already in the library are shown as
  **In library**; a game added from search with no files yet is offered as a match, so importing links the files to
  it.
- **Downloads**: a release is grabbed automatically only when it matches one platform release unambiguously, at or
  above the **Match Confidence Threshold** (default 80%). Hacks, soundtracks, manuals, BIOS packs and other non-game
  content never match a game. Anything uncertain can only be grabbed from **Interactive Search**, by confirming
  **Override Match**.
- **Imports**: a finished download that Gamarr didn't grab is imported automatically only on an unambiguous match at
  or above the threshold. Otherwise it waits in **Activity > Queue** for **Manual Import**.

## What Gamarr does not do

- It doesn't rename files or reorganise games already in the library when you change a layout.
- It doesn't manage BIOS files. The platform registry knows which BIOS files platforms use, but Gamarr never
  downloads, copies or checks them, and releases that are BIOS packs are rejected.
- It doesn't convert disc images (for example to CHD or RVZ). Compressed images can be preferred with custom formats.
- It doesn't write frontend metadata (gamelists, artwork folders) for EmuDeck, ES-DE or RetroArch.
