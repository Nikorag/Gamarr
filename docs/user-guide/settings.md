# Settings

This page has one section for each page under **Settings** in the sidebar, in the same order. Help links in Gamarr
open the matching section here.

![Settings](../images/settings.png)

Some options are only shown after you click **Show Advanced** in the toolbar. They are marked *(advanced)* below.
Remember to click **Save** after changing anything.

- [Media Management](#media-management)
- [DAT Files](#dat-files)
- [Metadata Sources](#metadata-sources)
- [Profiles](#profiles)
- [Quality](#quality)
- [Custom Formats](#custom-formats)
- [Indexers](#indexers)
- [Download Clients](#download-clients)
- [Connect](#connect)
- [Tags](#tags)
- [General](#general)
- [UI](#ui)

## Media Management

How downloads are imported into the library, and where the library is.

![Media Management](../images/media-management.png)

### Importing

| Setting | Default | What it does |
|---------|---------|--------------|
| **Archives** | Keep when the platform loads it | **Keep when the platform loads it**: a zip or 7z is kept as it is when the platform's emulators load that archive format and it holds a single ROM; anything else is extracted. **Always extract**: extract every archive. The third option never extracts: archives the platform can't load are left for you to handle (**Never extract**). Arcade and Neo Geo romsets are always kept whole. |
| **Skip Free Space Check** *(advanced)* | off | Turn on if Gamarr can't read the free space of your root folder (some network shares) |
| **Minimum Free Space** *(advanced)* | 100 MB | An import that would leave less free space than this is refused |
| **Use Hardlinks instead of Copy** *(advanced)* | on | While a torrent is still seeding, hardlink its files into the library instead of copying them. Only works when the download and the library are on the same volume |
| **Updates to Keep** | 1 | How many updates of each platform release to keep. When a newer update is imported, older ones go to the recycling bin. 0 keeps every update |

Archives are always checked before anything is extracted. Encrypted archives, links, paths that point outside the
archive and archives that expand far beyond their own size are refused. Extraction happens in a staging folder
(`.gamarr-staging`) inside the root folder and the files are moved into place afterwards, so a failed extraction
never leaves partial files in the library. See [Library organisation](../library-organisation.md#archives) for which
platforms keep archives.

### Virus Scanning

| Setting | Default | What it does |
|---------|---------|--------------|
| **Scan Imports** | off | Scan every file with ClamAV (clamd) before importing it. A download with an infected file is marked as failed and nothing from it is imported |
| **Host**, **Port** | port 3310 | Where clamd listens |
| **Scan Method** | Send files to clamd | Send each file over the connection, or let clamd read it from the same path (clamd must see Gamarr's download and root folders) |
| **When a Scan Can't Finish** | Hold the import | Hold the import and retry, or import anyway, when clamd can't be reached, reports an error or a file is over its limits |

**Test** checks the connection and that clamd has virus definitions. See [Virus scanning](../virus-scanning.md) for
running clamd and its size limits.

### File Management

All *(advanced)*.

| Setting | Default | What it does |
|---------|---------|--------------|
| **Propers and Repacks** | Prefer and Upgrade | Gamarr treats a ROM revision (`Rev 1`, `Rev A`) as a newer revision of the same quality. **Prefer and Upgrade** grabs later revisions as upgrades; **Do not Upgrade Automatically** prefers them but doesn't replace a copy you have; **Do not Prefer** ignores revisions so custom format scores decide |
| **Recycling Bin** | empty | Folder that replaced or deleted files are moved to. Empty means files are deleted |
| **Recycling Bin Cleanup** | 7 days | Files older than this are removed from the recycling bin. 0 turns cleanup off |

### Permissions

Linux and macOS only, all *(advanced)*.

| Setting | Default | What it does |
|---------|---------|--------------|
| **Set Permissions** | off | Run chmod/chown on imported files and folders |
| **chmod Folder** | `755` | Octal mode for folders; files get the same without execute bits |
| **chown Group** | empty | Group name or gid to give imported files |

These only work when the user running Gamarr owns the files. It's usually better to have the download client set
the right permissions and group.

### Root Folders

Each root folder is the top of a game library. **Add Root Folder** asks for:

- **Path**: the folder. In Docker, the path inside the container.
- **Layout**: where each platform's games go: **EmuDeck**, **RomM**, **EmuDeck folders under roms/** or **Custom**.
- **Platform Folder** (Custom only): a template using `{PlatformId}`, `{PlatformName}`, `{PlatformShortName}`,
  `{EmuDeckFolder}`, `{RomMSlug}` and `{Manufacturer}`. It must contain at least one token, stay inside the root
  folder (no `..` and no absolute path) and use no other tokens. `/` makes sub-folders.

An **Example** shows where a platform's games would go. The list shows each root folder's layout and free space;
use its edit button to change its layout. Changing it doesn't move anything: games already there stay where they are,
and the new layout applies to games imported from then on.

[Library organisation](../library-organisation.md) has every layout's folder names.

### Platform Folders

The folder each platform's games go in for the **EmuDeck**, **EmuDeck folders under roms/** and **RomM** layouts. Use a
platform's edit button to change its **EmuDeck Folder** or **RomM Folder**, for example to match a RomM install that
uses `ps1` for the PlayStation. A name is one folder, not a path, and two platforms can't use the same one. **Reset to
Default** goes back to Gamarr's name. Games already in the library stay where they are; imports and library scans
from then on use the new folder.

## DAT Files

DAT files list known good dumps, published by No-Intro, Redump and TOSEC. Gamarr compares your files' checksums with
them and labels each file. Gamarr doesn't include or download any DATs: get them from their publishers and add them
here.

![DAT Files](../images/dat-files.png)

- **Upload DATs**: add `.dat` or `.xml` files, or a `.zip` of them. Both Logiqx XML and ClrMamePro formats are read.
  A DAT can be up to 512 MiB and a zip can hold up to 1000 DATs.
- **DAT Folder**: Gamarr reads every `.dat`, `.xml` and `.zip` in this folder daily. **Read folder now** reads it
  straight away. Leave it empty if you only upload.
- The list shows each DAT's **Name**, **Platform**, **Contents** (number of entries) and where it was **Added from**.
- **Platform** is recognised from the DAT's name, for example "Nintendo - Super Nintendo Entertainment System". If it
  isn't recognised, or matches more than one platform, choose it in the list (**Choose a platform**). A newer copy of
  the same DAT replaces the old one and keeps a platform you chose.
- **Delete DAT**: removes it. Files it verified are checked again against the remaining DATs.

Files are checked when they are imported, whenever a DAT for their platform is added, changed or removed, and when you
click **Check against DATs** in a platform release's **Files** view. Gamarr compares SHA-1 first, then MD5, then CRC32
together with size. A kept archive is checked by the CRC32 of the ROM inside, without unpacking it.

| Label | Meaning |
|-------|---------|
| **Verified** | The file is in a DAT for its platform |
| **Bad dump** | A DAT lists the file as a bad dump |
| **Not in DAT** | There are DATs for the platform, and the file isn't in them |
| **Not checked** | No DAT for the platform yet, or the file can't be compared |

Labels are information only. Nothing is blocked, removed or re-downloaded because of a label, and DAT results don't
affect quality or custom format scores. Compressed disc images (CHD, RVZ, CSO and similar) can't be compared, because
DATs list the uncompressed tracks. `.m3u` playlists are not checked.

## Metadata Sources

Where Gamarr looks up games: titles, alternative titles, platforms, release dates, regions, developers, genres and
cover art. Click **+** to add a source; **Test All Metadata Sources** checks every one.

| Source | Settings |
|--------|----------|
| **IGDB** | **Twitch Client ID**, **Twitch Client Secret**; **API URL** and **Token URL** *(advanced)* |
| **ScreenScraper** | **Developer ID**, **Developer Password**, **Software Name** *(advanced, default `Gamarr`)*, optional member **Username** and **Password**, **Language** (default `en`), **API URL** *(advanced)* |
| **TheGamesDB** | **API Key**; **API URL** *(advanced)* |

Every source also has:

- **Enable Search**: use it when you search in **Add Game** and in the library scan.
- **Enable Refresh**: use it when refreshing games already in the library.
- **Metadata Source Priority**: 1 (highest) to 50 (lowest), default 25. Sources are tried in order; when one is
  unavailable, Gamarr moves on to the next.

See [Metadata providers](../metadata-providers.md) for how to get credentials and how each source behaves.

## Profiles

### Quality Profiles

A quality profile lists the qualities a platform release may have, in order, and the quality to stop upgrading at
(the cutoff). It also gives each custom format a score.

- **Upgrades Allowed**: keep looking for better copies until the cutoff is reached.
- **Upgrade Until**: the cutoff quality.
- **Minimum Custom Format Score**: releases scoring less are rejected.
- **Upgrade Until Custom Format Score** and **Minimum Custom Format Score Increment**: when to stop upgrading by
  score, and how much better a new release must score to count as an upgrade.
- **Qualities**: tick the allowed qualities and drag them into order; you can group qualities so they count as equal.

New installs start with **Retro Standard**, **Complete Collector** and **PC Standard** (see
[Getting started](getting-started.md#3-check-your-quality-profiles)). A profile used by any platform release can't
be deleted.

### Delay Profiles

Wait before grabbing, in case a better release appears, and choose between usenet and torrents:

- **Preferred Protocol**, **Usenet Delay** and **Torrent Delay** (minutes);
- **Bypass if Highest Quality** and a custom format score that bypasses the delay;
- **Tags**: which games the profile applies to. The profile without tags applies to everything else.

### Release Profiles

Require or reject words in release titles:

- **Must Contain**: the release must contain at least one of these terms.
- **Must Not Contain**: the release is rejected if it contains any of them.
- **Indexer**: limit the profile to one indexer.
- **Tags**: limit it to games with these tags; blank applies it to every game.

Terms are case-insensitive. Use custom formats when you want to prefer rather than require.

## Quality

The quality definitions. Gamarr gives each release a ROM quality from its name: how far the dump can be trusted,
according to the naming scheme that vouches for it.

| Quality | Given to |
|---------|----------|
| **Bad Dump** | Releases marked as bad dumps (`[b]`) |
| **Incomplete** | Releases marked as incomplete |
| **Unverified** | GoodTools names without `[!]`, and names with no recognised scheme |
| **Scene** | Scene-style release names |
| **GoodTools Verified** | GoodTools names with `[!]` |
| **TOSEC** | TOSEC names |
| **No-Intro** | No-Intro names, and DAT-style names (`Title (Region)`) on cartridge and digital platforms |
| **Redump** | Redump names, and DAT-style names on disc platforms |
| **Portable** | PC: a game that runs from its folder without installing (`Portable` in the name) |
| **Installer** | PC: an installer (`setup.exe`, `Installer` in the name) |
| **Disc Image** | PC: a disc image (`ISO` in the name, or an `.iso` file) |
| **GOG Installer** | PC: a DRM-free GOG offline installer (`GOG` in the name, or GOG's `setup_<game>_<version>_(<build>).exe`) |

No-Intro and Redump are grouped as **Verified Dump** and rank equally. A revision (`Rev 1`) is a newer revision of
the same quality (see **Propers and Repacks** under [Media Management](#file-management)).

The four PC qualities apply to Windows, Mac and Linux games only; on other platforms a release keeps its ROM
quality. When a PC release's name says nothing, Gamarr looks at the files once they are imported: a GOG installer, an
installer, a disc image, or otherwise a portable game.

Installs from before PC support get the PC qualities added to every profile, not allowed, and a **PC Standard**
profile: any PC quality allowed, upgrading until a GOG installer, with demos and trainers rejected. Use it for your
PC games' platform releases. If you delete it, it stays deleted.

The quality comes from the release's name, before anything is downloaded. Whether the file really matches a DAT is
shown separately, in the [DAT check](#dat-files).

Each quality has a minimum, preferred and maximum size. ROM qualities have no limits by default, because a game's
size doesn't depend on its quality. The list still contains Sonarr's video qualities (SDTV, WEBDL-1080p and so on).
Game releases are never given those, so you can ignore them.

## Custom Formats

A custom format is a set of conditions. A release that meets them gets the score the quality profile gives that
format. Scores add up, and decide between releases of the same quality, which releases are rejected
(**Minimum Custom Format Score**) and when upgrading stops.

Conditions written for games:

| Condition | Matches when |
|-----------|--------------|
| **Region** | The release is for this region (USA, Europe, Japan, World, and 28 others) |
| **ROM Flag** | The release has this flag: Verified, Bad Dump, Overdump, Alternate, Hack, Translation, Prototype, Beta, Demo, Sample, Homebrew, Unlicensed, Pirate, Trained, Fixed, Kiosk, Aftermarket, Virtual Console, Incomplete |
| **Image Format** | The release is in this format: ROM, ISO, CUE, CHD, RVZ, CSO, PBP, WBFS, GDI, NSP, XCI, NSZ, CIA, PKG |
| **ROM Revision** | The release is at least this revision (`Rev 1` is 1, `Rev B` is 2, no revision is 0) |

Conditions kept from Sonarr: **Release Title** (regular expression), **Release Group**, **Size**, **Indexer Flag**
and **Language**.

Each condition can be:

- **Negate**: the condition counts when it does *not* match.
- **Required**: this condition must match. Otherwise any one matching condition of the same kind is enough.

New installs have these formats, used by the two starting profiles:

| Format | Conditions |
|--------|------------|
| ROM Hack | ROM Flag: Hack |
| Fan Translation | ROM Flag: Translation |
| Prototype or Beta | ROM Flag: Prototype, or Beta |
| Demo or Sample | ROM Flag: Demo, or Sample |
| Unlicensed or Pirate | ROM Flag: Unlicensed, or Pirate |
| Trainer | ROM Flag: Trained |
| Compressed Disc Image | Image Format: CHD, RVZ, CSO or NSZ |

Retro Standard scores ROM Hack, Prototype or Beta, Demo or Sample and Trainer at -10000 (never grabbed), Unlicensed or
Pirate at -10 and Compressed Disc Image at +10. Complete Collector scores ROM Hack and Trainer at -10000 and Compressed
Disc Image at -10. Fan Translation scores 0 in both.

Custom formats can be exported and imported as JSON (**Custom Format JSON**).

## Indexers

Your Newznab (usenet) and Torznab (torrent) indexers, and the options that control searching. See
[Indexers](../indexers.md) for adding indexers and how releases are matched. Prowlarr can sync its indexers to Gamarr
through its **Sonarr** application type; see [Prowlarr](../indexers.md#prowlarr).

### Options

| Setting | Default | What it does |
|---------|---------|--------------|
| **Minimum Age** *(advanced)* | 0 | Usenet only: minutes an NZB must be old before it is grabbed |
| **Retention** *(advanced)* | 0 | Usenet only: your provider's retention in days; 0 is unlimited |
| **Maximum Size** *(advanced)* | 0 | Largest release to grab, in MB; 0 is unlimited |
| **RSS Sync Interval** *(advanced)* | 15 | Minutes between RSS checks. 0 turns RSS off, which stops all automatic grabbing from RSS |
| **Scheduled Search Interval** | 24 | Hours between searches for every monitored game that is missing or below its cutoff. 0 turns it off |
| **Match Confidence Threshold** | 80 | Releases matched with less confidence (percent) are never downloaded automatically. It can't be set below 50. They can still be grabbed from Interactive Search |
| **Search Query Templates** | `{Title}` and `{Title} {PlatformShort}` | One query per line. Every query is sent to each indexer and duplicate results are merged |

Template tokens: `{Title}` (the game's title), `{Platform}` (for example "Nintendo 64"), `{PlatformShort}` ("N64"),
`{Region}` (the first preferred region) and `{Year}`. A template with a token that has no value for a game is
skipped. Unknown tokens are refused when you save.

## Download Clients

Your download clients (qBittorrent, Transmission, Deluge, SABnzbd, NZBGet, Blackhole folders and others; see
[Download clients](../download-clients.md)). Clients that support categories use `gamarr` by default.

### Completed Download Handling

| Setting | Default | What it does |
|---------|---------|--------------|
| **Enable** | on | Import finished downloads automatically |
| **Redownload Failed** | on | When a download fails, search for a different release |
| **Redownload Failed from Interactive Search** | on | The same, for releases you grabbed from Interactive Search |

A download in Gamarr's category that Gamarr didn't grab is imported automatically only if it matches one platform
release unambiguously and at or above the match threshold. Otherwise it waits in the queue for manual import. Gamarr
never removes or blocklists such downloads. To see them in **Activity > Queue**, turn on **Show Unknown Game Items** in
the queue's options.

### Remote Path Mappings

Use a remote path mapping when the download client reports paths that don't exist where Gamarr runs: the client is
on another machine, or in another container with different mounts.

| Field | What to enter |
|-------|---------------|
| **Host** | The host exactly as you entered it in the download client's settings |
| **Remote Path** | The folder as the download client sees it, for example `/data/torrents/` |
| **Local Path** | The same folder as Gamarr sees it, for example `/downloads/` |

Gamarr replaces the remote path with the local path when it opens a finished download. If you can, it is simpler to
mount the folder at the same path in both places; see the
[Docker guide](../docker.md#paths-between-the-download-client-and-gamarr).

## Connect

Connections tell other apps and services when something happens in Gamarr. Click **+** to add one.

Available: Apprise, Custom Script, Discord, Email, Gotify, Join, Mailgun, Notifiarr, ntfy.sh, Prowl, Pushbullet, Pushcut,
Pushover, RomM, SendGrid, Signal, Simplepush, Slack, Telegram, Twitter and Webhook.

**Notification Triggers** (each connection offers the ones it supports):

| Trigger | When |
|---------|------|
| **On Grab** | A release is sent to the download client |
| **On Import** | A game's files are imported |
| **On Upgrade** | An import replaces an existing copy |
| **On Game Add** | A game is added to the library |
| **On Game Delete** | A game is removed |
| **On Health Issue** / **On Health Restored** | A health check fails or recovers (optionally including warnings) |
| **On Application Update** | Gamarr was updated |
| **On Manual Interaction Required** | A download needs manual import |

Custom scripts receive details in environment variables starting with `Gamarr_`. Use **Test** to check a connection
before saving.

### RomM

The RomM connection asks a [RomM](https://romm.app/) server (5.4 or later) to scan its library after Gamarr imports
or deletes games, and adds **Open in RomM** links to a platform release's **Files** view. See [RomM](../romm.md) for
setting it up and the token it needs.

## Tags

Tags link games and platform releases to other settings. A tag can be on:

- games and platform releases;
- indexers and download clients (used only for games with the tag);
- delay profiles and release profiles (applied only to games with the tag);
- connections (notify only about games with the tag).

The **Tags** page lists every tag and what uses it. Click a tag to see the details. A tag can only be deleted when
nothing uses it.

## General

### Host

| Setting | Default | What it does |
|---------|---------|--------------|
| **Bind Address** *(advanced)* | `*` | IP address to listen on, `localhost`, or `*` for every interface |
| **Port Number** | 6464 | HTTP port |
| **URL Base** *(advanced)* | empty | Path prefix for a reverse proxy, for example `/gamarr` |
| **Instance Name** *(advanced)* | `Gamarr` | Name in the browser tab and for syslog |
| **Application URL** *(advanced)* | empty | Gamarr's external address, used in links Gamarr sends out |
| **Enable SSL** *(advanced)* | off | Serve HTTPS on **SSL Port** (6465) with the **SSL Cert Path** (`.pfx`) and **SSL Cert Password** |
| **Open browser on start** *(advanced)* | on | Desktop installs only |

Changes to the host settings need a restart. These settings are stored in `config.xml`; see
[Configuration](../configuration.md).

### Security

- **Authentication**: **Forms (Login Page)**, **Basic (Browser Popup)**, **External** or **None**.
- **Authentication Required**: **Enabled**, or **Disabled for Local Addresses**.
- **Username**, **Password**, **Password Confirmation**.
- **API Key**: used by tools and scripts that call Gamarr's API. **Reset API Key** makes a new one; anything using
  the old one stops working.
- **Certificate Validation** *(advanced)*: how strictly Gamarr checks HTTPS certificates of indexers, download clients
  and other services.

See [Configuration](../configuration.md#authentication).

### Proxy

Send Gamarr's outgoing requests through an HTTP(S) or SOCKS proxy: **Use Proxy**, **Proxy Type**, **Hostname**,
**Port**, **Username**, **Password**, **Ignored Addresses** (comma-separated, `*.` for sub-domains) and **Bypass Proxy
for Local Addresses**.

### Logging

**Log Level** (Info, Debug or Trace) and **Log Size Limit** *(advanced)*, the size of a log file in MB before it
rotates (default 1). See [Configuration](../configuration.md#logging).

### Analytics

**Send Anonymous Usage Data**. Gamarr has no analytics service and sends nothing to the project or to Sonarr. The
setting only matters if you have set `GAMARR_SENTRY_DSN` to your own Sentry project: then it
decides whether errors are sent there. See [Configuration](../configuration.md#error-reporting).

### Updates

Gamarr's in-app updater never offers updates. **System > Updates** always shows no new version, and the update
settings here (**Branch**, **Automatic**, **Mechanism**, **Script Path**) have no effect.

Update Gamarr the way you installed it:

- Docker: pull the new image and recreate the container ([Docker](../docker.md#upgrading)).
- Kubernetes: change the image tag and apply ([Kubernetes](../kubernetes.md#upgrading)).
- Linux, Windows, macOS: install the new release archive, installer or app ([Installation](../installation.md#updating)).

### Backups

| Setting | Default | What it does |
|---------|---------|--------------|
| **Folder** *(advanced)* | `Backups` | Where backups go. A relative path is inside the data folder |
| **Interval** *(advanced)* | 7 days | Time between automatic backups |
| **Retention** *(advanced)* | 28 days | Automatic backups older than this are deleted |

Backups hold the database and `config.xml`, not your games. Make, download and restore backups in **System > Backup**.
A restore only accepts a Gamarr backup (`gamarr.db`), never a Sonarr one.

## UI

| Setting | What it does |
|---------|--------------|
| **Short Date Format**, **Long Date Format**, **Time Format** | How dates and times are shown |
| **Show Relative Dates** | "Today", "Yesterday" and so on instead of dates |
| **Theme** | Dark (default), light, or Auto to follow your system |
| **Enable Color-Impaired Mode** | Styles that make colour-coded information easier to tell apart |
| **UI Language** | Language of the web interface |

These settings are stored per Gamarr install, not per browser.
