# Health checks

Gamarr checks its own set-up regularly and shows problems in **System > Status** (and with a badge in the sidebar).
Each message has a link to its section on this page. You can also be notified of health issues through a connection
in **Settings > Connect** ("On Health Issue").

Health checks run at start-up, every 6 hours, and when a related setting changes. Use the refresh button in
**System > Status** to run them again after fixing something.

For problems that don't show up as a health check, see [Troubleshooting](troubleshooting.md).

## Metadata sources

### No metadata sources available with search enabled

No metadata source is enabled with **Enable Search** turned on. Gamarr needs one to add games, to match releases and
files in your library to games, and to scan an existing library: until there is one, adding a game finds nothing and
the library scan fails. Add IGDB, ScreenScraper or TheGamesDB in **Settings > Metadata Sources** and turn on
**Enable Search**. See [Metadata providers](metadata-providers.md).

### Metadata sources are unavailable due to failures

Every metadata source with search enabled has stopped being used for a while because its requests failed. Gamarr
backs off for longer each time and tries again later. Check the source's credentials with **Test** in
**Settings > Metadata Sources**, and look at the logs for the error.

## Indexers

### Indexers are unavailable due to failures

Messages: "All indexers are unavailable due to failures", "Indexers unavailable due to failures: ...", the same with
"for more than 6 hours", "All rss-capable indexers are temporarily unavailable due to recent indexer errors" or
"All search-capable indexers are temporarily unavailable due to recent indexer errors".

Gamarr stopped using one or more indexers for a while because their requests failed. It backs off for longer each
time a request fails and tries again later. Check the indexer's URL and API key with **Test** in
**Settings > Indexers**, check that the indexer (or Prowlarr/Jackett in front of it) is running, and look at the
logs for the error. If you use Prowlarr's feeds, check the indexer in Prowlarr too.

### No indexers available with RSS sync enabled, Gamarr will not grab new releases automatically

No enabled indexer has **Enable RSS** turned on, so RSS sync never finds new releases. Turn on **Enable RSS** for at
least one indexer in **Settings > Indexers**, if it supports RSS.

### No indexers available with automatic search enabled, Gamarr will not provide any automatic search results

No enabled indexer has **Enable Automatic Search** turned on. Searches on add, scheduled searches, Wanted and the
**Automatic Search** button find nothing. Turn it on for at least one indexer that supports search.

### No indexers available with interactive search enabled

No enabled indexer has **Enable Interactive Search** turned on, so **Interactive Search** finds nothing. Turn it on
for at least one indexer that supports search.

### Invalid indexer download client setting

Message: "Indexers with invalid download clients: ...".

An indexer is set to send its releases to a specific download client that no longer exists or is disabled. Edit the
indexer in **Settings > Indexers** and choose another download client, or none.

### Jackett all endpoint used

Message: "Indexers using the unsupported Jackett 'all' endpoint: ...".

The indexer points at Jackett's "all" aggregate feed. It mixes trackers with different categories and rules, which
breaks category-based platform detection and failure handling. Add each Jackett tracker as its own Torznab indexer
instead.

## Download clients

### No download client is available

No download client is enabled, so Gamarr can't download anything it grabs. Add or enable one in
**Settings > Download Clients**. See [Download clients](download-clients.md).

### Unable to communicate with download client

Message: "Unable to communicate with *name*. *error*".

Gamarr could not reach the client. Check that it is running, the host and port (from Gamarr's point of view: in
Docker, use the client's container or host name, not `localhost`), the credentials and SSL setting, then **Test**.

### Download clients are unavailable due to failures

Messages: "All download clients are unavailable due to failures" or "Download clients unavailable due to failures:
...".

Requests to the client kept failing, so Gamarr is backing off. Fix the cause (see the logs and **Test**), then wait
or run the health check again.

### Download client removes completed downloads

Message: "Download client *name* is set to remove completed downloads. This can result in downloads being removed
from your client before Gamarr can import them."

The download client deletes finished jobs itself (for example SABnzbd's or NZBGet's history clean-up), so they may be
gone before Gamarr imports them. Turn that off in the client and let Gamarr remove downloads after import with
**Remove Completed** in the client's settings in Gamarr.

### Download folder and library folder not different folders

Message: "Download client *name* has *sorting* sorting enabled for Gamarr's category. You should disable sorting in
your download client to avoid import issues."

The client (for example SABnzbd) sorts or renames downloads in Gamarr's category, so the files are no longer where
Gamarr expects them. Turn off TV, movie and date sorting for the `gamarr` category in the client.

### Downloads in root folder

Message: "Download client *name* places downloads in the root folder *path*. You should not download to a root
folder."

The client saves downloads straight into one of your library root folders. Gamarr would treat unfinished downloads as
library files. Point the client at a separate downloads folder outside every root folder.

### Completed/Failed download handling

Messages: "Enable Completed Download Handling if possible", with "(Sabnzbd)", "(Nzbget)" or "(Multi-Computer
unsupported)".

Completed download handling is off, but your download client supports it. Turn it on in **Settings > Download
Clients > Completed Download Handling** so Gamarr imports finished downloads by itself. "Multi-Computer unsupported"
means the client is on another machine: you will also need the download folder shared with Gamarr and, usually, a
remote path mapping.

### Completed download handling is disabled

Message: "Enable Completed Download Handling".

Gamarr isn't importing finished downloads. Turn on **Settings > Download Clients > Completed Download Handling >
Enable**.

## Paths and remote path mappings

These checks compare the folders your download clients report with what Gamarr can see. They only run while
completed download handling is on.

### Bad remote path mapping

Messages such as "Remote download client *name* places downloads in *path* but this directory does not appear to
exist. Likely missing or incorrect remote path mapping." or "... but this is not a valid *OS* path."

The client is on another computer and reports a path Gamarr can't use. Add or correct a mapping in **Settings >
Download Clients > Remote Path Mappings** that turns the client's path into the path where Gamarr sees the same
folder. See [Remote path mappings](download-clients.md#remote-path-mappings).

### Docker bad remote path mapping

Messages starting "You are using docker; download client *name* places downloads in *path* but ...".

Gamarr runs in a container and the client's download path doesn't exist inside it. Mount the downloads folder into
Gamarr's container at the same path the client uses, or add a remote path mapping from the client's path to the
container path. See [Docker path tips](download-clients.md#docker-path-tips).

### Bad download client settings

Message: "Local download client *name* places downloads in *path* but this is not a valid *OS* path. Review your
download client settings."

The client runs on the same machine but reports a path for a different operating system (for example a Windows path
on Linux). Fix the download folder in the client's own settings.

### Permissions error

Messages: "Download client *name* places downloads in *path* but Gamarr cannot see this directory. You may need to
adjust the folder's permissions." or "Gamarr can see but not access download directory ...".

The folder exists but the user Gamarr runs as can't read it. Give that user (UID/GID 1000 in the Docker image unless
you changed it) read and write access, and make the download client create files that user can read.

### Missing root folder

Messages: "Missing root folder: *path*" or "Multiple root folders are missing: ...".

A root folder used by games in your library doesn't exist or can't be reached, for example a network share that isn't
mounted or a Docker volume that is missing. Mount it again, or move the affected games to another root folder.

<a id="series-mount-ro"></a>

### Library mount is read-only

Message: "Mount containing a game path is mounted read-only: ..." (the anchor keeps Sonarr's name, `series-mount-ro`,
so older links still work).

A folder that holds games in your library is on a read-only mount, so Gamarr can't import, upgrade or delete files
there. Remount it read-write (in Docker, remove `:ro` from the volume).

### Cannot write recycle bin

Message: "Unable to write to configured recycling bin folder: *path*. Ensure this path exists and is writable by the
user running Gamarr".

Gamarr moves replaced and deleted files to the recycle bin set in **Settings > Media Management**. Create the folder
and give Gamarr's user write access, or clear the setting.

## Virus scanning

### Virus scanning is on but clamd can't be used

Message: "Virus scanning is on but clamd can't be used: *reason*".

Gamarr couldn't reach clamd at the host and port in **Settings > Media Management > Virus Scanning**, or clamd has no
virus definitions loaded. Imports are held (or imported unscanned, if **When a Scan Can't Finish** is set to import
anyway) until it can. Check that clamd is running and listening on TCP, and use **Test**. clamd takes a minute or two
to load its definitions after starting. See [Virus scanning](virus-scanning.md).

### clamd's virus definitions are out of date

Message: "clamd's virus definitions are from *date*. Check that freshclam is running".

The definitions are more than 3 days old. freshclam, which updates them, usually runs alongside clamd (the
`clamav/clamav` image runs it); check its logs and that it can reach ClamAV's update servers.

## Connections

### Notifications are unavailable due to failures

Messages: "All notifications are unavailable due to failures" or "Notifications unavailable due to failures: ...".

Sending to a connection kept failing, so Gamarr is backing off. Check its settings with **Test** in **Settings >
Connect** and look at the logs. For RomM, check the URL, that the token is valid and has the `tasks.run` scope.

## System

### Invalid API key

Message: "Please update your API key to be at least 20 characters long. You can do this via settings or the config
file".

The API key is too short. Generate a new one in **Settings > General > Security**, or set a longer value in
`config.xml` (`ApiKey`) or with the `Gamarr__Auth__ApiKey` environment variable. Update any tools that use the old
key.

<a id="system-time-off"></a>

### System time is off

Message: "System time is off by more than 1 day. Scheduled tasks may not run correctly until the time is corrected".

Gamarr compared its clock with the `Date` header from IGDB's API server (`https://api.igdb.com/v4/`) and found more
than a day's difference. Fix the time or time zone on the host (and in Docker, the host the container runs on). If
Gamarr can't reach that server, the check is skipped.

### Proxy failed resolve IP

Message: "Failed to resolve the IP Address for the Configured Proxy Host *host*".

The proxy host name in **Settings > General > Proxy** can't be resolved. Correct the host name or your DNS.

### Proxy failed test

Messages: "Failed to test proxy. Status Code: ..." or "Failed to test proxy: *url*".

Gamarr sent a test request through the proxy to IGDB's API server and it failed. Check the proxy address, port,
credentials and bypass list.

### Package maintainer message

A message from whoever packaged your copy of Gamarr. Follow its instructions.

### Updating will not be possible to prevent deleting AppData on update

Gamarr's data folder is inside (or the same as) its program folder, so an update would delete your settings and
database. Move the data folder elsewhere (start Gamarr with `-data=<folder>`) and copy `config.xml` and `gamarr.db`
there.

### New update is available

Message: "New update is available: *version*".

Gamarr's in-app updater never offers updates, so this message isn't expected. Update Gamarr by pulling a new Docker
image (`ghcr.io/nikorag/gamarr`) or installing a new release package from
<https://github.com/Nikorag/gamarr/releases>.

### Cannot install update because startup folder is not writable by the user

Gamarr is set to update automatically with its built-in mechanism and can't write to its program folder. Gamarr's
in-app updater doesn't offer updates, so turn automatic updating off and update through Docker or your package
instead. The check doesn't run in Docker.

### Cannot install update because UI folder is not writable by the user

As above, for the `UI` folder inside the program folder.

<a id="cannot-install-update-because-startup-folder-is-in-an-app-translocation-folder."></a>

### Cannot install update because startup folder is in an App Translocation folder

On macOS, Gamarr is running from a translocated (quarantined) copy. Move `Gamarr.app` into `/Applications` with
Finder and start it from there. As above, update by installing a new release rather than with the built-in updater.
