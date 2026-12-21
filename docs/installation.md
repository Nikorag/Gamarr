# Installing Gamarr

Gamarr runs as a single service with a web interface on port **6464**. You can run it in a container (Docker or
Kubernetes) or install it directly on Linux, Windows or macOS.

Gamarr is based on [Sonarr](https://github.com/Sonarr/Sonarr) (GPL-3.0), so if you have installed Sonarr before,
most of this will look familiar. Gamarr uses its own names, folders, service and port throughout, so it can run
next to Sonarr on the same machine without touching Sonarr's files.

Gamarr does not include or link to any games. You choose the indexers it searches, and you are responsible for only
acquiring content you have the right to.

- [Choosing a method](#choosing-a-method)
- [Docker](#docker)
- [Kubernetes](#kubernetes)
- [Linux (tarball and systemd)](#linux-tarball-and-systemd)
- [Windows installer](#windows-installer)
- [macOS app](#macos-app)
- [Running from a release archive](#running-from-a-release-archive)
- [First run](#first-run)
- [Updating](#updating)

## Choosing a method

| Method | Best for | Guide |
|--------|----------|-------|
| Docker / Docker Compose | Most home servers and NAS boxes | [docker.md](docker.md) |
| Kubernetes | Clusters, with ROMs on NFS | [kubernetes.md](kubernetes.md) |
| Linux install script | A Debian or Ubuntu machine without containers (build from source) | [below](#linux-tarball-and-systemd) |
| Windows installer | A Windows PC or server (build from source) | [below](#windows-installer) |
| macOS app | A Mac (build from source) | [below](#macos-app) |

Releases publish the Docker image only, for linux/amd64 and linux/arm64. The
[releases page](https://github.com/Nikorag/gamarr/releases) lists each release with its notes and image tag:
versions, and `nightly-YYYYMMDD` pre-releases built every morning from `main` when it has changed. See
[image tags](docker.md#image-tags). No archives or installers are published at the moment; to run Gamarr outside a
container, build it from source ([Development](development.md)) and use the steps below.

## Docker

```sh
docker run -d --name gamarr \
  -p 6464:6464 \
  -v /path/to/config:/config \
  -v /path/to/roms:/roms \
  -v /path/to/downloads:/downloads \
  ghcr.io/nikorag/gamarr:latest
```

The image runs as UID/GID 1000 and keeps its settings and database in `/config`. A Compose file with an `.env`
template is in [`deploy/compose`](../deploy/compose). See the [Docker guide](docker.md) for volumes, users,
environment variables and download-client path mapping.

## Kubernetes

A kustomization is in [`deploy/kubernetes`](../deploy/kubernetes):

```sh
kubectl apply -k deploy/kubernetes
```

Edit the NFS server and paths in `storage.yaml` first. See the [Kubernetes guide](kubernetes.md).

## Linux (tarball and systemd)

`distribution/debian/install.sh` installs Gamarr from a release archive you have already downloaded and sets it up
as a systemd service. It is written for Debian-based systems (it uses `apt` and `dpkg`).

1. Download the archive for your machine. The script checks the name against your architecture:

   | `dpkg --print-architecture` | Archive to download |
   |-----------------------------|---------------------|
   | `amd64` | `Gamarr.<branch>.<version>.linux-x64.tar.gz` |
   | `arm64` | `Gamarr.<branch>.<version>.linux-arm64.tar.gz` |
   | `armhf` | `Gamarr.<branch>.<version>.linux-arm.tar.gz` |

2. Run the script as root, from any folder except `/opt` or `/opt/Gamarr`:

   ```sh
   sudo bash install.sh /path/to/Gamarr.main.<version>.linux-x64.tar.gz
   ```

3. Answer the two prompts: the user Gamarr runs as (default `gamarr`) and its group (default `media`). The script
   creates them if they don't exist. Choose a user and group that can read and write your ROM library and your
   download client's completed-downloads folder.

The script then:

- installs `curl`, `sqlite3` and `wget` with `apt`;
- stops and disables an existing `gamarr` service, if there is one;
- removes any previous `/opt/Gamarr` and extracts the archive there;
- creates the data folder `/var/lib/gamarr/`;
- writes `/etc/systemd/system/gamarr.service`, which runs
  `/opt/Gamarr/Gamarr -nobrowser -data=/var/lib/gamarr/` as your chosen user and group with umask `0002`;
- enables and starts the service, and prints the address to open (`http://<ip>:6464`).

Your settings and database in `/var/lib/gamarr` are kept when you run the script again with a newer archive, so the
same command is how you upgrade.

Useful commands:

```sh
sudo systemctl status gamarr
sudo systemctl restart gamarr
sudo journalctl -u gamarr -f
```

`distribution/debian/gamarr.service` is a unit file for packagers. It expects the application in `/opt/Gamarr` and
data in `/var/lib/gamarr`, running as user and group `gamarr`.

## Windows installer

The installer is `Gamarr.<branch>.<version>.win-x64-installer.exe` (or `win-x86`), built from
`distribution/windows/setup/gamarr.iss`.

- Gamarr is installed to `C:\ProgramData\Gamarr\bin`. Its data folder is `C:\ProgramData\Gamarr`.
- The installer asks how Gamarr should start:
  - **Install Windows Service**: starts with the computer as the LocalService user. That user can't reach
    network shares, so change the service's log-on user if your library or downloads are on a NAS.
  - **Create shortcut in Startup folder** (the default): starts when you log in to Windows.
  - **Do not start automatically**.
- For the startup-shortcut and no-autostart choices, the installer can register the URL so other devices on your
  network can reach Gamarr ("Enable Access from Other Devices").
- A desktop icon is optional.

The installer has its own application id, so Windows never treats Gamarr as an upgrade of Sonarr, and it only stops
or removes the `Gamarr` service, never Sonarr's.

To upgrade, run the installer for the new version. It replaces the program folder and keeps your data.

## macOS app

The macOS build is a zipped app bundle, `Gamarr.<branch>.<version>.osx-arm64-app.zip` (Apple silicon) or
`osx-x64-app.zip` (Intel). Unzip it and move `Gamarr.app` to Applications.

The app has no Dock icon; it opens the web interface in your browser when it starts. Its data folder is
`~/.config/Gamarr`.

The bundle is not signed or notarised by the project, so macOS may refuse to open it the first time. If it does,
Control-click the app, choose **Open**, and confirm.

## Running from a release archive

Every platform also has a plain archive containing a `Gamarr` folder:

- Linux, macOS, FreeBSD: `Gamarr.<branch>.<version>.<runtime>.tar.gz`
- Windows: `Gamarr.<branch>.<version>.<runtime>.zip`

Runtimes built by CI: `linux-x64`, `linux-arm64`, `linux-arm`, `linux-musl-x64`, `linux-musl-arm64`, `osx-x64`,
`osx-arm64`, `win-x64`, `win-x86` and `freebsd-x64`. The builds are self-contained, so you don't need to install
.NET.

```sh
tar -xzf Gamarr.main.<version>.linux-x64.tar.gz
./Gamarr/Gamarr -nobrowser -data=/path/to/gamarr-data
```

On Windows, run `Gamarr.exe` (it shows a tray icon) or `Gamarr.Console.exe` (it runs in a console window).

On Linux, Gamarr needs the SQLite library (`libsqlite3`) installed on the system.

Without `-data`, Gamarr keeps its data in `~/.config/Gamarr` on Linux and macOS, and `C:\ProgramData\Gamarr` on
Windows. See [Configuration](configuration.md#command-line-arguments) for all arguments.

## First run

1. Open `http://<host>:6464` in a browser (for example `http://localhost:6464`).
2. Gamarr asks you to set up authentication before you can use it. In the **Authentication Required** dialog choose:
   - **Authentication Method**: **Forms (Login Page)** is recommended. **Basic (Browser Popup)** also works.
     **External** is for when a reverse proxy does the login for you.
   - **Authentication Required**: **Enabled** (always ask) or **Disabled for Local Addresses** (no login from your
     own network).
   - A username and password.
3. Save. You are taken to the login page if you chose Forms.

You can change these later in **Settings > General > Security**. They can also be set before the first start with
the environment variables `Gamarr__Auth__Method` and `Gamarr__Auth__Required` (the Compose and Kubernetes examples
do this); see [Configuration](configuration.md#authentication).

Next, follow [Getting started](user-guide/getting-started.md) to add a root folder, a metadata source and your first
game.

## Updating

Gamarr's in-app updater never offers updates: **System > Updates** always shows none. Update Gamarr the way you
installed it:

- Docker: pull the new image and recreate the container ([Docker guide](docker.md#upgrading)).
- Kubernetes: change the image tag and apply ([Kubernetes guide](kubernetes.md#upgrading)).
- Linux script: run `install.sh` again with the new archive.
- Windows: run the new installer.
- macOS: replace `Gamarr.app` with the new one.
- Release archive: stop Gamarr, replace the `Gamarr` folder, start it again.

Your data folder (settings, database, logs and backups) is separate from the program files, so replacing the program
keeps your library. Gamarr makes automatic backups (**System > Backup**); take a manual one before upgrading if you
want to be able to go back.
