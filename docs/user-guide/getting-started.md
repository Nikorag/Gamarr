# Getting started

This walks through setting up a new Gamarr library: where games go, where game information comes from, adding your
first game, and connecting indexers and a download client. If you already have a ROM collection, see
[Bring in an existing collection](#7-bring-in-an-existing-collection) to add it without moving anything.

If Gamarr isn't running yet, start with [Installation](../installation.md).

Gamarr doesn't include or link to any games. You choose the indexers it searches, and you are responsible for only
acquiring content you have the right to.

- [1. Add a root folder](#1-add-a-root-folder)
- [2. Add a metadata source](#2-add-a-metadata-source)
- [3. Check your quality profiles](#3-check-your-quality-profiles)
- [4. Add indexers and a download client](#4-add-indexers-and-a-download-client)
- [5. Add a game](#5-add-a-game)
- [6. The game page](#6-the-game-page)
- [7. Bring in an existing collection](#7-bring-in-an-existing-collection)
- [What happens next](#what-happens-next)

## 1. Add a root folder

A root folder is the top of a game library, for example `/roms` in Docker, or EmuDeck's `Emulation/roms` folder.
Gamarr puts each platform's games in a folder under it.

1. Go to **Settings > Media Management**.
2. Under **Root Folders**, click **Add Root Folder**.
3. Choose the **Path**.
4. Choose the **Layout**. It decides the platform folders:

   | Layout | Super Nintendo games go in | Use it when the root folder is |
   |--------|----------------------------|--------------------------------|
   | **EmuDeck** | `<root>/snes/` | EmuDeck's `Emulation/roms` folder, or any `<root>/<platform>` collection |
   | **RomM** | `<root>/roms/snes/` | RomM's library folder |
   | **EmuDeck folders under roms/** | `<root>/roms/snes/` | EmuDeck's `Emulation` folder, also used as RomM's library |
   | **Custom** | your template, for example `{Manufacturer}/{PlatformName}` | anything else |

   The dialog shows an example folder as you choose. [Library organisation](../library-organisation.md) explains each
   layout and lists every platform's folder name.
5. Click **Add**.

![Media Management settings](../images/media-management.png)

You can have several root folders with different layouts, for example an EmuDeck library and a RomM library. You can
change a root folder's layout later; games already in it stay where they are, and the new layout applies to games
imported afterwards.

In Docker, the root folder path is the path **inside** the container (`/roms`, not the host path).

## 2. Add a metadata source

Gamarr looks up games (titles, platforms, release dates, cover art) in a metadata source. You need at least one, with
your own credentials:

| Source | What you need |
|--------|---------------|
| IGDB | A Twitch developer **Client ID** and **Client Secret** (register an application at dev.twitch.tv) |
| ScreenScraper | ScreenScraper **developer** credentials; a member username and password are optional |
| TheGamesDB | A TheGamesDB **API key** |

1. Go to **Settings > Metadata Sources** and click **+**.
2. Pick a source and fill in the credentials.
3. Click **Test**, then **Save**.

With several sources, Gamarr tries them in **Metadata Source Priority** order (1 is highest) and falls back to the
next when one is unavailable. See [Metadata providers](../metadata-providers.md) for details of each.

## 3. Check your quality profiles

A quality profile decides which releases Gamarr accepts and when it stops upgrading. A new install has three:

- **Retro Standard**: a good playable copy. Accepts Unverified, Scene, GoodTools Verified, TOSEC, No-Intro and
  Redump dumps, and upgrades until it has a No-Intro or Redump (verified) dump. ROM hacks, prototypes and betas,
  demos and trainers are rejected; unlicensed or pirate releases score lower; compressed disc images (CHD, RVZ, CSO,
  NSZ) score higher.
- **Complete Collector**: archival copies. Accepts only GoodTools Verified, TOSEC, No-Intro and Redump dumps, and
  upgrades until verified. Hacks and trainers are rejected; compressed disc images score lower, so uncompressed
  images that can be checked against a DAT are preferred.
- **PC Standard**: for Windows, Mac and Linux games. Accepts a portable game, an installer, a disc image or a GOG
  installer, and upgrades until it has a DRM-free GOG installer. Demos and trainers are rejected.

All three are in **Settings > Profiles**, and you can edit them or make your own. Qualities are explained in
[Settings](settings.md#quality) and the scores in [Custom formats](settings.md#custom-formats).

## 4. Add indexers and a download client

Gamarr searches Newznab (usenet) and Torznab (torrent) indexers and sends what it picks to your download client.

1. **Settings > Indexers**: add your indexers. See [Indexers](../indexers.md).
2. **Settings > Download Clients**: add your download client. Gamarr uses the category `gamarr` by default. See
   [Download clients](../download-clients.md).
3. If the download client sees its files under a different path from Gamarr (common with Docker), add a
   [remote path mapping](settings.md#remote-path-mappings).

You can add games before this step, but Gamarr can't download anything until both are set up.

## 5. Add a game

Go to **Library > Add Game** and type in the search box.

![Add Game](../images/add-game.png)

| You type | Gamarr searches for |
|----------|---------------------|
| `super mario 64` | That title on any platform |
| `mario kart n64` | "mario kart", on Nintendo 64 only |
| `psx final fantasy` | "final fantasy", on PlayStation only |
| `igdb:1074` | IGDB game 1074 exactly |
| `thegamesdb:<id>`, `screenscraper:<id>`, `rawg:<id>`, `steam:<app id>` | That game in TheGamesDB, ScreenScraper, RAWG or Steam |

A platform at the start or end of the search can be its name, short name, id or a common alternative name (`n64`,
`snes`, `Super Famicom`, `genesis`, `Mega Drive`...). Search for a game title, not a ROM file name.

Click a result to add it:

- **Platforms**: tick the platforms you want. The game's platforms that Gamarr supports are listed with their
  release regions and year. **Add another platform…** adds one the source didn't list. A game added on several
  platforms is one game with a **platform release** for each. Results with **No supported platforms** are for
  systems Gamarr doesn't manage.
- **Root Folder**: where the files will go.
- **Quality Profile**: see [step 3](#3-check-your-quality-profiles).
- **Preferred Regions**: the regions you prefer, in order. Used to pick between otherwise equal releases. The
  default is USA, Europe, World, Japan.
- **Variants**: how many copies to keep per platform:
  - **Best release only**: one copy, upgraded when a better one is found;
  - **One per preferred region**: for example one USA and one Europe copy;
  - **All variants**: every regional release, revision and edition the profile allows.
- **Edition**: optional. Keeps different editions of a game on the same platform apart, for example
  "Shindou Edition".
- **Monitored**: monitored platform releases are searched for and upgraded.
- **Tags**: optional, to tie the game to indexers, download clients, delay or release profiles, or connections.

Tick **Start search for missing game** to search your indexers for each monitored platform as soon as it is added.
Otherwise search from the game page, from **Wanted**, or wait for the scheduled search (see
[What happens next](#what-happens-next)).

Click **Add Game** (**Add on N Platforms** when several are ticked). Gamarr remembers these options, including the
search checkbox, for the next game you add.

If the game is already in the library on a platform, that platform is marked **In Library**. Adding it on a new
platform adds a platform release to the existing game rather than a second game.

## 6. The library and the game page

**Library** shows your games as posters, laid out like Sonarr's series list. The bar under each poster counts its
platforms in the library and is coloured by status. The key is at the bottom of the page:

| Colour | Meaning |
| --- | --- |
| Green | Every monitored platform is in the library |
| Red | Monitored platforms are missing. The red part shows how many are in the library; with none, the whole bar is red |
| Orange | No platform is monitored and some are missing |
| Purple | A release is downloading or importing |

The toolbar has:

- **Options** (poster view only): the poster size, the text on the progress bar, and which rows show under each
  poster (title, monitored, quality profile, platforms, tags). Sorting by year, date added, size or platforms adds a
  row for that value.
- **View**: **Posters**, **Compact** or **Table**.
- **Sort**: title, year, date added, platform count or size on disk.
- **Filter**: **All**, **Monitored Only**, **Unmonitored Only**, **Missing Games** or **Available**, and **Custom
  Filters**. A custom filter combines conditions on title, monitored, status, platforms, genres, regions, developer,
  publisher, year, quality profile, date added, size on disk and tags, and is saved for next time.

Gamarr remembers the view, sort, filter and poster options in your browser.

Click a game in the **Library** to open it.

![Game details](../images/game-details.png)

The toolbar has **Refresh** (fetch the metadata again), **Search Monitored** (search for every monitored platform
release), **Add Platform** and **Delete**.

Each platform release row shows its status (Missing, Downloading, Available, Unmonitored...), regions, files and size,
and has these actions:

- the monitor toggle;
- **Automatic Search**: search the indexers and grab the best acceptable release;
- **Interactive Search**: see every release found, with its match confidence and any rejections, and grab one by hand;
- **Files**: the files in the library for this release, with their quality, region, size and DAT check result
  (see [Settings > DAT Files](settings.md#dat-files)). **Check against DATs** checks them again;
- **DLC and updates**: the release's DLC and updates, which are held, and which DLC is monitored. Search for one DLC,
  every monitored DLC, or a newer update (see [Updates and DLC](../library-organisation.md#updates-and-dlc));
- **Edit**: monitoring, Monitor Updates, edition, preferred regions, variants, quality profile, root folder and tags;
- **Delete**: remove this platform release, keeping the game's other platforms.

![Files of a platform release](../images/game-files.png)

Gamarr never grabs a release automatically unless it is sure which game and platform it is. A release that is
ambiguous or below the match threshold can still be grabbed from **Interactive Search**: Gamarr asks you to confirm
**Override Match** first, and records it as a manual match.

## 7. Bring in an existing collection

**Library > Library Scan** finds games already on disk and adds them to the library without moving, renaming or
copying any file.

1. Add the collection's top folder as a root folder ([step 1](#1-add-a-root-folder)) with the layout it already uses.
2. Go to **Library > Library Scan**, choose the **Root Folder**, the **Quality Profile** and whether imported games
   are **Monitored**.
3. Click **Scan (dry run)**. Nothing is changed. Gamarr reads the platform folders and looks each game up in your
   metadata sources.
4. Review the results. Each game found has a status:

   | Status | Meaning | What to do |
   |--------|---------|------------|
   | **Matched** | Exactly one game with this title (or an alternative title) on this platform | Nothing; it is selected for import |
   | **Ambiguous** | Several games with this exact title on this platform | **Choose a match…** |
   | **No exact match** | No game with exactly this title; similar results are suggested | Choose a suggestion, or add it from **Add Game** |
   | **Lookup failed** | The metadata source couldn't be reached | Scan again later |
   | **In library** | Already in the library | Nothing |

5. Select the games you want and click **Import N selected**.

Imported games keep their files where they are, and the files are recorded against the game's platform release.
Their checksums are worked out the first time they are checked against a DAT.

What the scan understands:

- Platform folders named after a platform: its EmuDeck folder name, RomM slug, id, name, short name or alternative
  name (`snes`, `Super Nintendo`, `sfc`...), either directly under the root folder or under `roms/`. RomM's
  `<platform>/roms` layout works too. Folders it can't place are listed as "Not named after a known platform".
- Single files in the platform folder, grouped into one game by title, so "Game (USA)" and "Game (Europe)" are two
  copies of one game.
- A sub-folder of a platform folder as one game, for multi-disc sets and games of several files.
- No-Intro, Redump, TOSEC and GoodTools file-name tags, `.cue`/`.bin`, `.gdi`, `.m3u` and multi-disc sets.
- Folders such as `media`, `images`, `saves`, `states`, `bios` and `cheats`, and folders starting with `.` or `_`,
  are skipped.

Only an exact title on the same platform matches automatically: "Super Mario 64" never matches "Super Mario 64 DS".
A title that matches a game already in the library on another platform adds the platform to that game.

The last scan of each root folder is kept in memory only. After Gamarr restarts, scan again before importing.
See [Library organisation](../library-organisation.md#library-scan) for more.

## What happens next

Once a monitored platform release is missing or below its quality cutoff:

- **RSS sync** checks your indexers' newest releases every 15 minutes (**Settings > Indexers > RSS Sync Interval**).
- **Scheduled search** searches for every monitored missing or cutoff-unmet release every 24 hours
  (**Scheduled Search Interval**).
- **Wanted > Missing** and **Wanted > Cutoff Unmet** list what is outstanding and can search for all of it.

![Wanted > Missing](../images/wanted.png)

When a download finishes, Gamarr imports it: it checks the files, extracts archives where needed, puts the game in
the platform folder, records checksums and checks them against your DATs. Follow it in **Activity > Queue** and
**Activity > History**.

A download Gamarr can't place automatically stays in the queue with a message; use its **Manual Import** action to choose
the game and platform. See [Library organisation](../library-organisation.md) for where files end up.
