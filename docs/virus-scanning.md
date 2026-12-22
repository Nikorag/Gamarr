# Virus scanning

Gamarr can ask a ClamAV daemon (clamd) to scan every file before it is imported. Gamarr doesn't include ClamAV: clamd
runs separately, for example as the official `clamav/clamav` container, and freshclam (which comes with it) keeps its
virus definitions up to date. Gamarr connects to clamd over TCP.

## What is scanned

Every file about to be imported is scanned, for automatic imports from download clients and for manual imports. That
includes files extracted from an archive (scanned in the staging folder before they are moved into the library) and
archives kept as they are (clamd looks inside them). Files already in your library are not scanned.

| Result | What happens |
|--------|--------------|
| Every file clean | The import goes ahead |
| A file is infected | Nothing from the download is imported. A download Gamarr grabbed is marked as failed with the virus name and file in History, so the release is blocklisted and, with **Redownload Failed** on, another is searched for. The files stay in the download folder; remove the download from the queue with "Remove from download client" to delete them |
| A file couldn't be scanned | Depends on **When a Scan Can't Finish**: **Hold the import** (default) leaves it in the queue with a warning and tries again at the next queue check; **Import anyway** imports and logs a warning |

A scan can't finish when clamd can't be reached, when it reports an error, or when a file is larger than clamd will
accept as a stream.

## Settings

In **Settings > Media Management > Virus Scanning**:

| Setting | Default | What it does |
|---------|---------|--------------|
| **Scan Imports** | off | Turns scanning on |
| **Host** | | Host name or address of clamd |
| **Port** | 3310 | clamd's `TCPSocket` port |
| **Scan Method** | Send files to clamd | **Send files to clamd**: each file is sent over the connection (clamd's `INSTREAM`), so clamd needs no access to your files. **clamd reads the files**: clamd opens each file itself (`SCAN`), which avoids sending large games over the network; clamd must see Gamarr's download folders and root folders at the same paths |
| **When a Scan Can't Finish** | Hold the import | See above |

**Test** checks the values in the form (saved or not): that clamd answers and has virus definitions loaded, and shows
their version and date.

## clamd's size limits

clamd has its own limits, set in `clamd.conf`, and their defaults are far smaller than many games:

- `StreamMaxLength`: the largest file it accepts from **Send files to clamd**. A larger file can't be scanned, which
  holds the import (or imports it anyway, if set). Raise it above your largest game, or use **clamd reads the files**.
- `MaxFileSize` and `MaxScanSize`: how much of a file clamd actually scans. Beyond them clamd stops and reports the
  file as clean. Raise them if you want large disc images scanned in full; scanning a 50 GB image takes a while.
- Leave `AlertExceedsMax` off. With it on, every file over those limits is reported as infected
  (`Heuristics.Limits.Exceeded...`) and its download would be failed.

## Running clamd

With Docker Compose, next to Gamarr:

```yaml
services:
  clamav:
    image: clamav/clamav:stable
    restart: unless-stopped
    volumes:
      - clamav-db:/var/lib/clamav
      # Optional: your own clamd.conf with larger limits.
      # - ./clamd.conf:/etc/clamav/clamd.conf:ro
      # For "clamd reads the files", mount the same paths Gamarr uses:
      # - /data:/data:ro

volumes:
  clamav-db:
```

Then set **Host** to `clamav` and **Port** to `3310`. clamd takes a minute or two to load its definitions after it
starts; until then **Test** fails. The image runs freshclam itself.

In Kubernetes, run the same image as its own Deployment with a Service on port 3310, and give it enough memory: clamd
holds its definitions in memory (about 1 GB, more while reloading after an update).

## Health checks

With scanning on, **System > Status** shows:

- an error when clamd can't be used (see [Health checks](health-checks.md#virus-scanning));
- a warning when its definitions are more than 3 days old, which usually means freshclam isn't running.
