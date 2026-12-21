# Indexers

Indexers are where Gamarr looks for releases. Gamarr does not include or recommend any indexer and does not link to
ROMs. You add the indexers you use yourself, and you are responsible for only acquiring content you have the right
to.

Add indexers in **Settings > Indexers**. The supported indexer types are listed in
[Supported providers](supported-providers.md).

## Newznab and Torznab

Newznab (usenet) and Torznab (torrent) are the main indexer types. Both take:

- **URL**: the indexer's base URL.
- **API Path** (advanced, default `/api`).
- **API Key**.
- **Categories**: the Newznab categories to search. New indexers default to **1000 (Console)** and **4050 (PC
  Games)**. At least one category is required.
- **Additional Parameters** (advanced): extra query parameters appended to every request, in the form `&name=value`.

Torznab indexers also have **Minimum Seeders** and seed ratio/time settings, and an option to reject blocklisted
torrent hashes.

Each indexer has three switches:

- **Enable RSS**: include the indexer in RSS sync.
- **Enable Automatic Search**: use it when Gamarr searches on its own (on add, scheduled search, Wanted, the
  **Automatic Search** button).
- **Enable Interactive Search**: use it for **Interactive Search**.

The other upstream indexer types (IPTorrents, TorrentLeech, Torrent RSS Feed) only support RSS, not search.

### Categories and platforms

Gamarr searches with the generic Newznab text search (`t=search&q=...`) because the Newznab specification has no
game-specific search type.

Some platforms have their own Newznab console subcategory in Gamarr's platform registry:

| Platform | Category |
| --- | --- |
| Nintendo DS | 1010 |
| Sony PlayStation Portable | 1020 |
| Nintendo Wii | 1030 |
| Sony PlayStation 3 | 1080 |
| Nintendo 3DS | 1110 |
| Sony PlayStation Vita | 1120 |
| Nintendo Wii U | 1130 |

When you search for one of these platforms, Gamarr narrows the search to the platform's category if the indexer
offers it (according to its capabilities) and it falls within the categories you configured (or their parent, such
as 1000). Otherwise it searches all the categories configured for the indexer. Every other platform is searched in
the configured categories.

A release's indexer category is also used to tell which platform it is for: a result in category 1010 is a Nintendo
DS release even if its title does not say so.

## Prowlarr

Prowlarr has no Gamarr application type, but its **Sonarr** application type works with Gamarr: Gamarr serves the
same API, and Prowlarr then adds, updates and removes Gamarr's indexers itself.

1. In Gamarr, copy the API key from **Settings > General**.
2. In Prowlarr, go to **Settings > Apps**, add a **Sonarr** application and fill in:
   - **Prowlarr Server**: Prowlarr's address as Gamarr reaches it, such as `http://prowlarr:9696`.
   - **Sonarr Server**: Gamarr's address as Prowlarr reaches it, such as `http://gamarr:6464`.
   - **API Key**: Gamarr's API key.
   - **Sync Categories** (shown with **Show Advanced**): replace the TV categories with the game ones you want,
     such as **Console** (1000) and its subcategories, and **PC/Games** (4050).
   - **Anime Sync Categories**: clear them. Gamarr ignores this setting.
3. **Test**, then **Save**. Prowlarr syncs every indexer that has at least one of the sync categories.

Prowlarr's screens call the application "Sonarr"; name it "Gamarr" to tell it apart from a real Sonarr. The synced
indexers appear in Gamarr as "<indexer> (Prowlarr)".

To use only some Prowlarr indexers, add each one by hand instead: copy its Torznab (torrent) or Newznab (usenet) feed
URL from Prowlarr, add a **Torznab** or **Newznab** indexer in Gamarr with that URL and Prowlarr's API key, choose
the categories and **Test**. Indexers added this way are not synced.

## Indexer options

**Settings > Indexers > Options** holds settings that apply to all indexers:

- **Minimum Age**, **Retention**, **Maximum Size**: as in Sonarr.
- **RSS Sync Interval**: minutes between RSS syncs (default 15). Zero disables RSS sync, which stops all automatic
  grabbing from new releases.
- **Match Confidence Threshold**: releases matched with less confidence than this are never downloaded
  automatically (default 80%, never below 50%). See [Matching](#how-releases-are-matched).
- **Search Query Templates**: one search per line. Tokens: `{Title}` (the game's title on this platform),
  `{Platform}` (for example "Nintendo 64"), `{PlatformShort}` (for example "N64"), `{Region}` (the first preferred
  region), `{Year}`. Unknown tokens are rejected. The default is:

  ```
  {Title}
  {Title} {PlatformShort}
  ```

  A template whose tokens have no value for a release (no preferred region, no year) is skipped. Every remaining
  query is sent to each indexer and the results are combined.
- **Scheduled Search Interval**: hours between searches for every monitored game that is missing or below its
  cutoff (default 24). Zero disables it.

## How release titles are parsed

Each release title is parsed for:

- the title and, where present, the platform;
- regions, languages, revision ("Rev 1") and version;
- disc number, edition and image format (for example CHD, RVZ, CSO);
- flags such as hack, translation, prototype, beta, demo, unlicensed or trainer;
- the release group and naming convention: No-Intro, Redump, TOSEC, GoodTools, or scene-style names;
- content that is not a game: soundtracks, manuals, artwork, guides, videos, packs and romsets, BIOS files,
  emulators, cheats, saves, updates, DLC and patches.

You can try a title with the **Test Parsing** button in **Settings > Custom Formats** (or
`GET /api/v1/parse?title=...`).

The parsed release gets a ROM quality (Bad Dump up to Verified Dump for No-Intro / Redump) that quality profiles and
custom formats use.

## How releases are matched

Every release is matched against your library before anything else is decided. The match engine is deliberately
strict:

- Non-game content (soundtracks, manuals, packs, updates, BIOS files and so on) is refused.
- The title must equal the game's title, or one of its alternative titles, once normalised. A title with extra words
  is a different game: "Super Mario 64" never matches "Super Mario 64 DS" or "Super Mario 64 - Star Road".
- The platform must agree. It can come from the release title, from the indexer category, or, if neither says,
  from the game being in your library on only one platform.
- ROM hacks only match games that are themselves mods.
- Several editions of a game on one platform are told apart by the edition the release names.
- If more than one library entry fits, the match is **ambiguous** and nothing is chosen.

Each match gets a confidence score from 0 to 100.

Gamarr grabs a release automatically (RSS sync, automatic search) only when the match is **unambiguous** and its
confidence is at or above the **Match Confidence Threshold**. Ambiguous and low-confidence matches are never grabbed
automatically. They are shown in Interactive Search with the reason.

## RSS sync

RSS sync runs every **RSS Sync Interval** minutes. It reads the recent releases of every indexer with **Enable RSS**
on, in the indexer's configured categories, and grabs releases that match a monitored platform release and pass
the profile and decision rules.

## Automatic search

Automatic search asks every indexer with **Enable Automatic Search** on for one platform release, using the search
query templates. It runs:

- when you add a game with the option to start searching;
- from the **Automatic Search** button on a game's page, or **Search Monitored** for all monitored releases of a game;
- from **Wanted > Missing** and **Wanted > Cutoff Unmet** (**Search All**);
- on the **Scheduled Search Interval**.

The best release that is unambiguously matched, above the threshold and accepted by the profile is grabbed.

## Interactive search

**Interactive Search** on a game's page lists every result from indexers with **Enable Interactive Search** on,
with its match confidence, whether it is ambiguous, and any rejections. You can grab any result yourself. A result
that is ambiguous, below the threshold or not matched at all can be grabbed for the platform release you are
searching: Gamarr records this as a manual match override in history.

## Health checks

If no indexer has RSS, automatic search or interactive search enabled, or indexers keep failing, a warning appears
in **System > Status**. See [Health checks](health-checks.md).
