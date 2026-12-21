# Using Gamarr with EmuDeck

[EmuDeck](https://www.emudeck.com/) sets up emulators and frontends (such as ES-DE and Steam ROM Manager) on a Steam
Deck or another PC, and reads games from one folder per platform under `Emulation/roms`. Gamarr can fill that folder
directly.

- [Choose the layout](#choose-the-layout)
- [Where the Emulation folder is](#where-the-emulation-folder-is)
- [Folder names](#folder-names)
- [Multi-disc games](#multi-disc-games)
- [Archives](#archives)
- [Bringing in the games you already have](#bringing-in-the-games-you-already-have)
- [Sharing the library with RomM](#sharing-the-library-with-romm)
- [What Gamarr doesn't do for EmuDeck](#what-gamarr-doesnt-do-for-emudeck)

## Choose the layout

In **Settings > Media Management > Root Folders**, add a root folder with the **EmuDeck** layout and point it at
EmuDeck's `roms` folder. Gamarr then puts each platform's games in `<root>/<EmuDeck folder>/`:

```text
Emulation/roms/
├── snes/Chrono Trigger (USA).sfc
├── n64/Super Mario 64 (USA).z64
├── psx/Final Fantasy VII (USA)/Final Fantasy VII (USA).m3u
└── mastersystem/Alex Kidd in Miracle World (USA, Europe).sms
```

If you want the root folder to be the `Emulation` folder itself, use **EmuDeck folders under roms/** instead: it adds
the `roms/` level for you. That layout is mainly for sharing the folder with RomM (see
[below](#sharing-the-library-with-romm)).

## Where the Emulation folder is

EmuDeck creates its `Emulation` folder where you told it to during setup: in your home folder (on a Steam Deck,
`/home/deck/Emulation`) or on an SD card or external drive (on a Steam Deck, under `/run/media/...`). Check the
location in EmuDeck before you set up Gamarr.

Gamarr usually runs on another machine (a server or NAS), not on the Deck. Typical setups:

- Keep the library on the server, run Gamarr there with the library as its root folder, and copy or sync the games
  to the Deck (for example with Syncthing or rsync).
- Share the library from the server and mount it on the Deck, with EmuDeck pointed at the mount.
- Run Gamarr on the same PC as EmuDeck and point the root folder straight at `Emulation/roms`.

Whichever you choose, the root folder in Gamarr is the path **as Gamarr sees it** (in Docker, inside the container),
and the user Gamarr runs as must be able to write there.

## Folder names

Gamarr uses EmuDeck's folder names, checked against EmuDeck's `roms` template on 2026-12-21. Most are the platform's
usual short id; the ones that differ from Gamarr's own platform id are:

| Platform | EmuDeck folder |
|----------|----------------|
| Nintendo 3DS | `n3ds` |
| Sega Master System | `mastersystem` |
| Atari Lynx | `atarilynx` |
| Atari Jaguar | `atarijaguar` |

The full list, with each platform's RomM folder too, is in
[Library organisation](library-organisation.md#platform-folders).

Gamarr only creates a platform folder when it imports the first game for that platform. EmuDeck creates its own
folders for every system, so they will usually already be there.

## Multi-disc games

For PlayStation, PlayStation 2, Sega CD, Saturn, Dreamcast, GameCube, PC Engine CD, Amiga, Commodore 64 and MSX,
Gamarr keeps a multi-disc game in its own folder and writes an `.m3u` playlist that lists the discs. Point ES-DE or
RetroArch at the `.m3u` for disc swapping.

A game shipped as a cue sheet and tracks also gets its own folder, so the cue sheet still finds its tracks. Some
frontends list the `.cue`, `.bin` and `.m3u` files separately; hide them in the frontend if you see duplicates.

See [Library organisation](library-organisation.md#multi-disc-games-and-playlists).

## Archives

With the default **Archives** setting, a zip or 7z holding one cartridge ROM is kept as it is for platforms whose
emulators load archives (NES, SNES, N64, Game Boy, Mega Drive and others). Disc images are always extracted. You can
change this to always extract in **Settings > Media Management**.

## Bringing in the games you already have

If your EmuDeck `roms` folder already has games, add it as a root folder with the EmuDeck layout and run
**Library > Library Scan**. The scan recognises EmuDeck's folder names, skips folders such as `media`,
`downloaded_media`, `saves`, `states` and `bios`, and adds the games you select without moving any files. See
[Getting started](user-guide/getting-started.md#7-bring-in-an-existing-collection).

## Sharing the library with RomM

[RomM](https://romm.app/) also recognises ES-DE folder names, which EmuDeck uses. To have one copy of your games used
by both:

1. Add the root folder with the **EmuDeck folders under roms/** layout and point it at the `Emulation` folder. Games go
   in `Emulation/roms/<EmuDeck folder>/`.
2. Mount the same `Emulation` folder as RomM's library.
3. Add RomM under **Settings > Connect** so RomM scans after each import. See [RomM](romm.md).

## What Gamarr doesn't do for EmuDeck

- **BIOS files**: Gamarr doesn't download, copy or check BIOS files, and it never puts anything in EmuDeck's `bios`
  folder. Releases that are BIOS packs are rejected. Add the BIOS files you need with EmuDeck's own tools.
- **Frontend data**: Gamarr doesn't write ES-DE gamelists, artwork or Steam shortcuts. Rescan in ES-DE or run Steam ROM
  Manager after new games arrive.
- **Saves and states**: Gamarr never touches them.
- **Renaming**: files keep their released names; Gamarr doesn't rename them to suit a frontend.
