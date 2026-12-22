# Metadata providers

Gamarr looks up game information (titles, alternative titles, platforms, release dates, developers, publishers,
genres, overviews and artwork) from online metadata sources. Five sources are supported:

| Source | What you need | Rate limit Gamarr applies |
| --- | --- | --- |
| IGDB | A Twitch application's Client ID and Client Secret | 1 request every 260 ms (IGDB allows 4 per second) |
| ScreenScraper | ScreenScraper developer credentials; a member account is optional | 1 request every 1.2 seconds |
| TheGamesDB | A TheGamesDB API key | 1 request every 500 ms |
| RAWG | A RAWG API key | 1 request every 500 ms |
| Steam | Nothing: the Steam store's public API needs no key | 1 request every 1.5 seconds (Steam allows about 200 game lookups in 5 minutes) |

Gamarr does not ship any credentials. None of the sources is enabled until you turn it on, and all but Steam need
your own credentials.

Live IGDB, ScreenScraper and RAWG calls have not been tested against the real services during development (the
test fixtures are synthetic). Use **Test** with your real credentials before you rely on a source.

## Where to set them up

Go to **Settings > Metadata Sources**. Each source has an entry; open it to enter credentials and choose how it is
used:

- **Enable Search**: use this source when you search for games to add.
- **Enable Refresh**: use this source when refreshing metadata for games already in your library.
- **Metadata Source Priority**: 1 (highest) to 50 (lowest), default 25.
- **Test** checks the credentials with a small real request.

The same settings are available through the API at `/api/v1/metadatasource` (see [API](api.md)).

## IGDB

IGDB uses Twitch developer credentials.

1. Sign in at <https://dev.twitch.tv/console> and register an application (IGDB's own guide:
   <https://api-docs.igdb.com/#account-creation>).
2. Copy the application's Client ID and generate a Client Secret.
3. In **Settings > Metadata Sources > IGDB**, fill in **Twitch Client ID** and **Twitch Client Secret**, then
   **Test**.

Gamarr exchanges the client credentials for an access token at `https://id.twitch.tv/oauth2/token` and caches the
token until it expires. If IGDB rejects a token early, Gamarr fetches a new one once and retries. The advanced
fields **API URL** (default `https://api.igdb.com/v4`) and **Token URL** only need changing if you use a proxy.

IGDB provides titles, alternative names, platforms, release dates per region, developers, publishers, porting
companies, genres, game modes, franchises, covers, screenshots and artwork.

Gamarr's proxy and system-clock health checks also contact `https://api.igdb.com/v4/`, because it is a server
Gamarr needs to reach anyway.

## ScreenScraper

ScreenScraper needs developer credentials on every request. They are issued per application on request through
ScreenScraper's forum (<https://www.screenscraper.fr/forumsujets.php?frub=12>).

Fields in **Settings > Metadata Sources > ScreenScraper**:

- **Developer ID** and **Developer Password** (required).
- **Software Name** (advanced, default `Gamarr`; required).
- **Username** and **Password**: an optional ScreenScraper member account. Members get more requests per day and
  more threads. If you enter a username, the password is required.
- **Language**: a two-letter language code for overviews and genres (default `en`), falling back to English.
- **API URL** (advanced, default `https://api.screenscraper.fr/api2`).

One ScreenScraper game is one title on one system. ScreenScraper is strong on retro platforms, regional titles and
box art. It provides regional titles (used as alternative titles), regional release dates, overviews, developers,
publishers, genres, and box art, fan art, screenshots and wheel logos. Where a field is given per region, Gamarr
prefers World, then USA, Europe, United Kingdom, ScreenScraper's own region, then Japan.

When ScreenScraper reports that its API is closed, that the software is blocked, or that your quota is used up
(HTTP 423, 426, 430 or 431), Gamarr treats the source as unavailable and moves on to the next one.

## TheGamesDB

1. Request an API key at <https://api.thegamesdb.net/key.php>. Keys have a monthly request allowance.
2. In **Settings > Metadata Sources > TheGamesDB**, enter the **API Key**, then **Test**.

The advanced **API URL** defaults to `https://api.thegamesdb.net`.

TheGamesDB provides titles, alternative titles, overviews, developers, publishers, genres and front box art. It
returns developers, publishers and genres as ids; Gamarr looks the names up and caches those tables for a day to
save your allowance.

TheGamesDB keeps one record per game per platform. A game added from TheGamesDB on two platforms is two lookups, and
Gamarr does not merge different TheGamesDB ids for the same game automatically.

## RAWG

1. Sign in at <https://rawg.io> and create an API key at <https://rawg.io/apidocs>. Keys are free for personal use
   and have a monthly request allowance.
2. In **Settings > Metadata Sources > RAWG**, enter the **API Key**, then **Test**.

The advanced **API URL** defaults to `https://api.rawg.io/api`.

RAWG provides titles, alternative names, overviews, release dates per platform, developers, publishers, genres,
background art and screenshots, and lists DLC and expansions (RAWG calls them additions). It covers PC, the
current consoles and most retro consoles; arcade, MAME, DOS, the Commodore 64, the PC Engine, WonderSwan, MSX and
the Switch 2 have no RAWG platform, so a search restricted to one of those skips RAWG. RAWG has no box art: a game
added from RAWG gets fan art but no poster.

When RAWG knows a game's Steam store page, Gamarr records the Steam app id as an external id. RAWG's terms ask for a
link back to RAWG wherever its data is shown; Gamarr keeps each RAWG game's rawg.io page in the game's links.

## Steam

Steam needs no account or key. Turn on **Enable Search** or **Enable Refresh** in **Settings > Metadata Sources >
Steam** and **Test** it.

Steam only knows PC games, on Windows, macOS and Linux. Searches restricted to any other platform skip Steam. Steam
provides titles, short descriptions, release dates, developers, publishers, genres, game modes, the portrait library
capsule (as the poster), the store header (as the banner), background art and screenshots. Store pages that are not
games (soundtracks, tools, videos) can appear in search results, because Steam's search does not say which is
which; the game details do, and DLC is marked as DLC.

The advanced settings are **Store Country** (default `us`), the two-letter code of the store to look in, since
not every game is sold in every country, and **API URL** (default `https://store.steampowered.com`).

## Priority and failover

When you search for a game to add, Gamarr asks the sources with **Enable Search** turned on, lowest priority number
first:

- If a source answers (even with no results), its results are used and the remaining sources are not asked.
- If a source is unavailable (network error, timeout, server error, rate limit or quota exhausted after retries),
  Gamarr logs a warning and tries the next source.
- If every source fails, the search shows an error listing each failure.
- If no source has **Enable Search** on, searching fails with "No metadata source is enabled for search. Add one
  under Settings > Metadata Sources."

A game keeps the source it was added from. Refreshing it asks that same source, which must still have **Enable
Refresh** or **Enable Search** turned on; refresh does not switch to another source.

Each request has a 20 second timeout. Rate-limit responses, server errors and network failures are retried up to
three times with a growing pause (1 s, 2 s, honouring the server's Retry-After, never more than 30 s). A source
that keeps failing is put in a back-off period and skipped until it ends, as indexers are. Authentication failures
(HTTP 401 or 403) are not retried: check your credentials.

Search results are cached for 30 minutes and game details for 6 hours. A refresh of a game in your library always
bypasses the cache.

## Search tips

The Add Game search box accepts:

- a title, for example `mario kart`;
- a title with a platform name, for example `mario kart n64`. Gamarr also searches the title alone restricted to
  that platform, because sources rarely match the platform as typed;
- an id lookup as `source:id`, for example `igdb:1074`. The sources are `igdb`, `screenscraper`, `thegamesdb`, `rawg` and `steam`.

Results whose title (or an alternative title) matches what you typed exactly are listed first.

## Scheduled refresh

A scheduled task runs every 12 hours. It refreshes games that have not been refreshed for 7 days, and games released
within the last year (or with no release date) that have not been refreshed for 12 hours. You can refresh a game by
hand from its page.
