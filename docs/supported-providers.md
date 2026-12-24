# Supported providers

Every indexer, download client and connection Gamarr offers, with a short description. The **More Info** links in
Gamarr's settings open the matching section of this page. Headings use the provider's internal name; the name shown
in Gamarr follows in the text.

Most of these providers come from Sonarr, the project Gamarr is based on, and work as they do there. Gamarr only
supports Newznab and Torznab categories, a `gamarr` download category by default, and game events in notifications.
During development only a stub Torznab indexer and a blackhole client were exercised end to end; the other providers
use Sonarr's code unchanged apart from those defaults.

Metadata sources (IGDB, ScreenScraper, TheGamesDB) are described in [Metadata providers](metadata-providers.md).

## Indexers

See [Indexers](indexers.md) for set-up, categories and matching.

### Newznab

**Newznab**: a usenet indexer with a Newznab API. Supports RSS, automatic and interactive search. Default categories
1000 (Console) and 4050 (PC Games). Also used for Prowlarr's per-indexer Newznab feeds.

### Torznab

**Torznab**: a torrent indexer with a Torznab API (Jackett, Prowlarr or a tracker's own). Supports RSS, automatic and
interactive search, minimum seeders and seed goals. Don't use Jackett's "all" endpoint; add each tracker separately.

### IPTorrents

**IP Torrents**: the IPTorrents RSS feed. RSS only, no search.

### Torrentleech

**TorrentLeech**: the TorrentLeech RSS feed. RSS only, no search.

### TorrentRssIndexer

**Torrent RSS Feed**: any torrent RSS feed. RSS only, no search.

### DirectIndexer

Searches the configured Direct source targets for a game. Existing preferred targets stay first for their platforms;
RomsFun is also searched where it has a matching platform catalog. See [Direct pairs](#direct-pairs).

## Download clients

See [Download clients](download-clients.md) for categories, completed download handling and paths.

### Sabnzbd

**SABnzbd** (usenet). Category `gamarr` by default; the category must exist in SABnzbd and must not have sorting
enabled.

### Nzbget

**NZBGet** (usenet). Category `gamarr` by default.

### NzbVortex

**NZBVortex** (usenet). Uses the category as the NZBVortex group, `gamarr` by default.

### UsenetDownloadStation

**Download Station** (usenet), on a Synology NAS. Uses the category as a sub-folder of the download folder.

### Pneumatic

**Pneumatic** (usenet): writes `.strm` files for Kodi's Pneumatic add-on. It has no category and is of little use
for games.

### UsenetBlackhole

**Usenet Blackhole**: saves `.nzb` files into a folder for another program to download, and watches a folder for
finished downloads.

### QBittorrent

**qBittorrent** (torrent). Category `gamarr` by default, with an optional post-import category.

### Transmission

**Transmission** (torrent). Transmission 4.0 and later uses labels for the category; older versions use a sub-folder.

### Deluge

**Deluge** (torrent). Uses the Label plugin for the category, `gamarr` by default.

### RTorrent

**rTorrent** (torrent). Uses a label for the category, `gamarr` by default.

### UTorrent

**uTorrent** (torrent). Uses a label for the category, `gamarr` by default.

### Vuze

**Vuze** (torrent), through its Transmission-compatible interface. No labels: the category is a sub-folder.

### Flood

**Flood** (torrent). Uses tags, `gamarr` by default.

### Hadouken

**Hadouken** (torrent). Category `gamarr` by default.

### Aria2

**Aria2** (torrent). Has no category support, so Gamarr sees every download in it. Use an Aria2 instance of its own.

### TorrentDownloadStation

**Download Station** (torrent), on a Synology NAS. Uses the category as a sub-folder of the download folder.

### TorrentFreeboxDownload

**Freebox Download** (torrent), on a Freebox router. Uses the category as a sub-folder of the download folder.

### TorrentBlackhole

**Torrent Blackhole**: saves `.torrent` files (and optionally magnet links) into a folder for another program, and
watches a folder for finished downloads. Downloads are linked to Gamarr's grab by title, since there is no download
id.

### DirectDownload

Downloads releases from the Direct source targets, including RomsFun pages. See [Direct pairs](#direct-pairs).

A RomsFun game page lists several files (mirrors). The client tries retail dumps before demos, kiosk builds, betas,
prototypes, hacks and translations, and among those it follows the game's **Preferred Regions** (USA, Europe, World,
Japan when none are set). If a mirror fails, it moves on to the next best.

RomsFun sits behind Cloudflare, which challenges Gamarr's own requests (on Linux, whatever cookie they carry). Set the
client's **FlareSolverr URL** to a [FlareSolverr](https://github.com/FlareSolverr/FlareSolverr) server: when RomsFun
is challenged, the download page is loaded in FlareSolverr's browser instead. Some RomsFun ROMs ("Restricted PC") are
open to guests only on phones, so use Gamarr's FlareSolverr image, which loads RomsFun as a phone:

```
docker run -d --name flaresolverr -p 8191:8191 ghcr.io/nikorag/gamarr-flaresolverr:latest
```

It is the official FlareSolverr image plus phone emulation for requests that ask for it, so other apps can share it.
With the official image, Restricted PC ROMs fail with a message saying so. The Direct indexer has its own
**FlareSolverr URL** setting for searches that Cloudflare challenges. The [FlareSolverr guide](flaresolverr.md) covers setup and
troubleshooting.

The **RomsFun Browser Cookie** and **RomsFun Browser User-Agent** settings remain for setups where Cloudflare lets
Gamarr's requests through with a browser's clearance cookie. Use the User-Agent from the same browser as the cookie.

## Direct pairs

Direct releases use their own protocol, `Direct`, next to Usenet and torrents. A Direct indexer and a Direct
download client always work as a pair:

- A Direct indexer must name its **Paired Download Client**: a Direct download client that no other indexer uses.
  Add the client first, then the indexer.
- Releases from a Direct indexer download only with its paired client, and a Direct client downloads nothing
  else, even from a manual grab.
- A paired client can't be deleted on its own. Deleting the indexer deletes its client too.
- A Direct client with no indexer shows **Not paired**, and a health check warns about it.
- Delay profiles don't hold Direct releases back, and blocklisting works by release title as for Usenet.

## Connections

Connections are set up in **Settings > Connect**. Each one can be sent: on grab, on import, on upgrade, on game
added, on game deleted, on health issue, on health restored, on application update and on manual interaction
required, depending on what the service supports.

### RomM

**RomM**: asks a RomM server (5.4 or later) to scan its library after Gamarr imports games, and runs a full scan after
a game's files are deleted. Enter the RomM **URL** and a client API token with the `tasks.run` scope. **Test** checks
the server version, the token, its scope and the platforms. By default only the platform folders that changed are
scanned (one quick scan per download cycle). You can add several RomM servers. Game pages show **Open in RomM** links,
found by platform folder and file name.

### Webhook

**Webhook**: posts a JSON payload describing each event to a URL of your choice.

### CustomScript

**Custom Script**: runs a script on the Gamarr host for each event, with the details in `Gamarr_*` environment
variables.

### Discord

**Discord**: posts to a Discord channel through a webhook.

### Slack

**Slack**: posts to a Slack channel through an incoming webhook.

### Telegram

**Telegram**: sends messages through a Telegram bot.

### Gotify

**Gotify**: sends push notifications to a Gotify server.

### Pushcut

**Pushcut**: sends notifications to the Pushcut iOS app.

### Notifiarr

**Notifiarr**: sends events to Notifiarr.

### Apprise

**Apprise**: sends notifications through an Apprise API server, which can forward them to many services.

### Email

**Email**: sends email through an SMTP server.

### MailGun

**Mailgun**: sends email through Mailgun.

### SendGrid

**SendGrid**: sends email through SendGrid.

### Ntfy

**ntfy.sh**: sends push notifications through ntfy.sh or your own ntfy server.

### Join

**Join**: sends notifications to devices through Join.

### Prowl

**Prowl**: sends push notifications to iOS through Prowl.

### PushBullet

**Pushbullet**: sends push notifications through Pushbullet.

### Pushover

**Pushover**: sends push notifications through Pushover.

### Signal

**Signal**: sends messages through a signal-cli REST API server.

### Simplepush

**Simplepush**: sends push notifications through Simplepush.

### Twitter

**Twitter**: posts or sends direct messages through the Twitter API. Twitter's API access rules have changed since
this provider was written for Sonarr; it has not been tested with Gamarr.
