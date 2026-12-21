# Using Gamarr with RomM

[RomM](https://romm.app/) is a self-hosted web library for ROMs. Gamarr works with it in two ways:

1. the **RomM layout** puts games where RomM expects them;
2. the **RomM connection** (Settings > Connect) tells RomM to scan after Gamarr imports or deletes games, and adds
   **Open in RomM** links to Gamarr's Files view.

RomM reads the files; Gamarr doesn't upload anything to RomM. Both apps must see the same folder. The design is
recorded in [ADR 0008](adr/0008-dat-verification-and-romm.md).

- [Requirements](#requirements)
- [Set up the library folder](#set-up-the-library-folder)
- [Create a RomM API token](#create-a-romm-api-token)
- [Add the RomM connection](#add-the-romm-connection)
- [When Gamarr asks RomM to scan](#when-gamarr-asks-romm-to-scan)
- [Open in RomM](#open-in-romm)
- [Several RomM servers](#several-romm-servers)
- [Troubleshooting](#troubleshooting)

## Requirements

- RomM **5.4 or later**. Earlier versions don't have the scan endpoint Gamarr uses, and the connection test refuses
  them.
- A RomM client API token (it starts with `rmm_`) from an **admin** user, with the scopes listed
  [below](#create-a-romm-api-token).
- Gamarr able to reach RomM over HTTP(S), and both apps looking at the same library files.

## Set up the library folder

RomM's usual folder structure ("Structure A") is `library/roms/<platform>/`. In
**Settings > Media Management > Root Folders**, add RomM's `library` folder (as Gamarr sees it) with the **RomM**
layout. Games then go in `<root>/roms/<RomM folder>/`:

```text
library/
└── roms/
    ├── snes/Chrono Trigger (USA).sfc
    ├── n64/Super Mario 64 (USA).z64
    ├── psx/Final Fantasy VII (USA)/
    │   ├── Final Fantasy VII (USA).m3u
    │   ├── Final Fantasy VII (USA) (Disc 1).chd
    │   └── Final Fantasy VII (USA) (Disc 2).chd
    └── sms/Alex Kidd in Miracle World (USA, Europe).sms
```

A game of one file sits directly in the platform folder; a game of several files (discs, cue and tracks) gets its own
folder, which RomM reads as one multi-file game.

The RomM folder names are RomM's platform slugs, checked against RomM's source on 2026-12-21. Those that differ from
Gamarr's platform id:

| Platform | RomM folder |
|----------|-------------|
| Nintendo GameCube | `ngc` |
| Sega 32X | `sega32` |
| Sega Dreamcast | `dc` |
| SNK Neo Geo | `neogeoaes` |
| NEC PC Engine / TurboGrafx-16 | `tg16` |
| NEC PC Engine CD / TurboGrafx-CD | `turbografx-cd` |
| Bandai WonderSwan Color | `wonderswan-color` |

The full list is in [Library organisation](library-organisation.md#platform-folders).

**Sharing a folder with EmuDeck**: RomM also recognises ES-DE folder names. If the same folder is EmuDeck's
`Emulation` folder, use the **EmuDeck folders under roms/** layout instead; see [EmuDeck](emudeck.md#sharing-the-library-with-romm).

**Existing RomM library**: add it as a root folder with the RomM layout and run **Library > Library Scan**. The scan
reads `roms/<platform>` and also RomM's "Structure B" (`<platform>/roms`). Nothing is moved. See
[Getting started](user-guide/getting-started.md#7-bring-in-an-existing-collection).

In Docker, mount the library at a path inside each container; the paths can differ between the Gamarr and RomM
containers as long as they point at the same files.

## Create a RomM API token

In RomM, signed in as an admin, create a client API token with these scopes:

| Scope | Used for |
|-------|----------|
| `tasks.run` | Starting scans. RomM only gives this scope to admins |
| `platforms.read` | Finding RomM's platforms by folder |
| `roms.read` | Finding games for **Open in RomM** |
| `me.read` | Checking the token in **Test** |

Copy the token; it starts with `rmm_`.

## Add the RomM connection

1. Go to **Settings > Connect**, click **+** and choose **RomM**.
2. Fill in:

   | Field | What to enter |
   |-------|---------------|
   | **Name** | Any name, for example "RomM" |
   | **Notification Triggers** | Tick **On Import**, **On Upgrade** and **On Game Delete** |
   | **URL** | RomM's address as Gamarr reaches it, for example `http://romm:8080` |
   | **API Key** | The `rmm_` token |
   | **Scan Changed Platforms Only** | On (default): scan only the platforms whose games changed. Off: scan the whole library each time |
   | **Tags** | Optional: only act for games with these tags |

3. Click **Test**. Gamarr checks, in order, that:
   - the URL answers RomM's heartbeat and reports version 5.4 or later;
   - the token is accepted;
   - the token can see RomM's tasks;
   - RomM's platform list can be read.
4. Click **Save**.

**Scan Changed Platforms Only** sends RomM the platform folder names Gamarr wrote to, so it only works when RomM's
library is the same folder as Gamarr's root folder with the RomM (or EmuDeck-under-roms) layout. If RomM reads the
games from somewhere else with different folder names, turn it off.

## When Gamarr asks RomM to scan

- **On Import** and **On Upgrade**: the game's platform folder is queued.
- **On Game Delete**, when the game's files were deleted: a scan of the whole library is queued, because the deleted
  game's folders are no longer known.

The queue is sent as one **quick** scan each time Gamarr finishes processing downloads, not once per file. A quick
scan adds new files and reconciles known ones with disk without rescanning everything. With
**Scan Changed Platforms Only**, the scan is limited to the queued platform folders.

If RomM is already scanning, it refuses the request; Gamarr logs that RomM will pick up the changes in that or its next
scan, and doesn't treat it as an error.

Games brought in by **Library Scan** don't trigger a RomM scan; RomM already has those files.

## Open in RomM

In a game's page, open a platform release's **Files** view. For each RomM connection, Gamarr looks up the release's
games in RomM and shows **Open {name} in {server}** links that go to the game's page in RomM (`<url>/rom/<id>`).

Gamarr finds the RomM platform by the release's platform folder name, searches it for the file or set-folder name
without tags, and only links a RomM game whose file name matches exactly. A game RomM hasn't scanned yet has no link.
RomM's platform list is cached for ten minutes.

![Files view](images/game-files.png)

## Several RomM servers

Add one RomM connection per server. Each gets its own scans, and the Files view shows a link for each server that has
the game.

## Troubleshooting

| Test message | Cause |
|--------------|-------|
| "RomM client API tokens start with rmm_" | The value isn't a RomM client API token |
| "This doesn't look like RomM: it didn't report a version" | The URL isn't RomM, or a proxy is in the way |
| "RomM x.y is too old; Gamarr needs RomM 5.4.0 or later" | Upgrade RomM |
| "RomM rejected the API token" | The token is wrong, expired or deleted |
| "The API token isn't allowed to do this; it needs the tasks.run, platforms.read and roms.read scopes" | Create a token with the scopes above, as an admin |
| "RomM doesn't have this endpoint; Gamarr needs RomM 5.4 or later" | RomM is older than 5.4 |
| "RomM's scan worker isn't running" | Start RomM's worker |
| "Couldn't connect to RomM: …" | Check the URL, DNS and network between the two |

If RomM doesn't show new games:

- check that RomM's library is the folder Gamarr imports into (compare the paths inside both containers);
- turn **Scan Changed Platforms Only** off if RomM uses different folder names;
- look at **System > Events** in Gamarr for RomM messages, and at RomM's task log.

If RomM uses a different folder name for a platform than Gamarr's default, set it in **Settings > Media Management >
Platform Folders** so both look in the same folder (see
[Library organisation](library-organisation.md#platform-folder-names)).
