# Configuration

Most of Gamarr is configured in the web interface (see [Settings](user-guide/settings.md)). A small set of
start-up settings (port, address, authentication, logging, database) live in `config.xml` in the data folder, and
can also be set with environment variables or, for the data folder itself, on the command line.

- [Data folder](#data-folder)
- [config.xml](#configxml)
- [Environment variables](#environment-variables)
- [Command-line arguments](#command-line-arguments)
- [Ports and addresses](#ports-and-addresses)
- [Authentication](#authentication)
- [API key](#api-key)
- [Logging](#logging)
- [PostgreSQL](#postgresql)
- [Error reporting](#error-reporting)

## Data folder

The data folder holds everything Gamarr writes about itself:

| Item | What it is |
|------|------------|
| `config.xml` | Start-up settings (below) |
| `gamarr.db` | The SQLite database: your library, settings from the web interface, history |
| `logs.db` | The log database shown in **System > Events** |
| `logs/` | Log files `gamarr.txt`, `gamarr.debug.txt`, `gamarr.trace.txt` |
| `Backups/` | Automatic and manual backups (the folder is set in **Settings > General > Backups**) |
| `gamarr.pid` | Process id while Gamarr runs |

Default locations:

| System | Data folder |
|--------|-------------|
| Docker image | `/config` |
| Linux install script | `/var/lib/gamarr` |
| Windows | `C:\ProgramData\Gamarr` |
| Linux and macOS otherwise | `~/.config/Gamarr` |

Use `-data=<path>` to choose another folder. Gamarr never uses Sonarr's data folder or database.

## config.xml

`config.xml` is created on first start. Gamarr writes it when you save **Settings > General**; you can also edit it
while Gamarr is stopped. Settings marked *not written* are only read if you add them yourself.

```xml
<Config>
  <BindAddress>*</BindAddress>
  <Port>6464</Port>
  <SslPort>6465</SslPort>
  <EnableSsl>False</EnableSsl>
  <LaunchBrowser>True</LaunchBrowser>
  <ApiKey>0123456789abcdef0123456789abcdef</ApiKey>
  <AuthenticationMethod>Forms</AuthenticationMethod>
  <AuthenticationRequired>Enabled</AuthenticationRequired>
  <Branch>main</Branch>
  <LogLevel>debug</LogLevel>
  <SslCertPath></SslCertPath>
  <SslCertPassword></SslCertPassword>
  <UrlBase></UrlBase>
  <InstanceName>Gamarr</InstanceName>
</Config>
```

| Key | Default | Meaning |
|-----|---------|---------|
| `BindAddress` | `*` | Address to listen on. `*` is every interface |
| `Port` | `6464` | HTTP port |
| `SslPort` | `6465` | HTTPS port, used when `EnableSsl` is on |
| `EnableSsl` | `False` | Serve HTTPS as well, with the certificate below |
| `SslCertPath` | empty | Path to a `.pfx` certificate |
| `SslCertPassword` | empty | Password of the `.pfx` |
| `UrlBase` | empty | Path prefix for a reverse proxy, for example `/gamarr` |
| `InstanceName` | `Gamarr` | Name in the browser tab and in syslog |
| `LaunchBrowser` | `True` | Open a browser on start (desktop installs) |
| `ApiKey` | generated | See [API key](#api-key) |
| `AuthenticationMethod` | `None` | `None`, `Basic`, `Forms` or `External`. Until it is set, the web interface asks you to choose |
| `AuthenticationRequired` | `Enabled` | `Enabled` or `DisabledForLocalAddresses` |
| `TrustCgnatIpAddresses` | `False` | *Not written.* Treat CGNAT addresses (100.64.0.0/10, used by some VPNs such as Tailscale) as local when authentication is disabled for local addresses |
| `Branch` | `main` | Update branch. Gamarr's updater offers no updates, so this has no effect |
| `UpdateMechanism` | `BuiltIn` | *Not written.* `BuiltIn`, `Script`, `External`, `Apt` or `Docker` |
| `UpdateAutomatically` | `True` on Windows, else `False` | *Not written* |
| `UpdateScriptPath` | empty | *Not written* |
| `LogLevel` | `debug` | `info`, `debug` or `trace` |
| `ConsoleLogLevel` | empty | *Not written.* Console level; empty means `info`, or `LogLevel` if that is less detailed |
| `LogRotate` | `50` | *Not written.* Number of old log files to keep |
| `LogSizeLimit` | `1` | *Not written.* Size of a log file in MB before it rotates, 1 to 10 |
| `LogSql` | `False` | *Not written.* Log every SQL statement (very verbose) |
| `LogDbEnabled` | `True` | *Not written.* Keep the log database behind **System > Events** |
| `SyslogServer`, `SyslogPort`, `SyslogLevel` | empty, `514`, `LogLevel` | *Not written.* Also send logs to a syslog server |
| `AnalyticsEnabled` | `True` | *Not written.* See [Error reporting](#error-reporting) |
| `ConsoleLogFormat` | `Standard` | *Not written.* `Standard` or `Clef`; see [Logging](#logging) |
| `Theme` | `dark` | *Not written.* Default UI theme |
| `PostgresHost` … `PostgresLogDb` | empty | *Not written.* See [PostgreSQL](#postgresql) |

## Environment variables

Every key above can be given as an environment variable named `Gamarr__<Section>__<Name>` (two underscores).
An environment variable wins over `config.xml`, and the value in `config.xml` is left as it is.

| Section | Variables (with the `config.xml` key they replace) |
|---------|-----------------------------------------------------|
| `Server` | `Gamarr__Server__Port` (`Port`), `Gamarr__Server__BindAddress` (`BindAddress`), `Gamarr__Server__UrlBase` (`UrlBase`), `Gamarr__Server__EnableSsl` (`EnableSsl`), `Gamarr__Server__SslPort` (`SslPort`), `Gamarr__Server__SslCertPath` (`SslCertPath`), `Gamarr__Server__SslCertPassword` (`SslCertPassword`) |
| `Auth` | `Gamarr__Auth__ApiKey` (`ApiKey`), `Gamarr__Auth__Method` (`AuthenticationMethod`), `Gamarr__Auth__Required` (`AuthenticationRequired`), `Gamarr__Auth__Enabled` (`true` forces `Forms`), `Gamarr__Auth__TrustCgnatIpAddresses` (`TrustCgnatIpAddresses`) |
| `App` | `Gamarr__App__InstanceName` (`InstanceName`), `Gamarr__App__Theme` (`Theme`), `Gamarr__App__LaunchBrowser` (`LaunchBrowser`) |
| `Log` | `Gamarr__Log__Level` (`LogLevel`), `Gamarr__Log__ConsoleLevel` (`ConsoleLogLevel`), `Gamarr__Log__ConsoleFormat` (`Standard` or `Clef`), `Gamarr__Log__Rotate` (`LogRotate`), `Gamarr__Log__SizeLimit` (`LogSizeLimit`), `Gamarr__Log__Sql` (`LogSql`), `Gamarr__Log__DbEnabled` (`LogDbEnabled`), `Gamarr__Log__SyslogServer`, `Gamarr__Log__SyslogPort`, `Gamarr__Log__SyslogLevel`, `Gamarr__Log__AnalyticsEnabled` (`AnalyticsEnabled`), `Gamarr__Log__FilterSentryEvents` |
| `Update` | `Gamarr__Update__Mechanism` (`UpdateMechanism`), `Gamarr__Update__Automatically` (`UpdateAutomatically`), `Gamarr__Update__ScriptPath` (`UpdateScriptPath`), `Gamarr__Update__Branch` (`Branch`) |
| `Postgres` | `Gamarr__Postgres__Host`, `Gamarr__Postgres__Port`, `Gamarr__Postgres__User`, `Gamarr__Postgres__Password`, `Gamarr__Postgres__MainDb`, `Gamarr__Postgres__LogDb` |

Examples:

```sh
Gamarr__Server__Port=7000
Gamarr__Server__UrlBase=/gamarr
Gamarr__Auth__Method=Forms
Gamarr__Auth__Required=DisabledForLocalAddresses
Gamarr__Log__ConsoleFormat=Clef
```

Settings set by environment variable can still be shown in **Settings > General**, but changing them there has no
effect while the variable is set.

## Command-line arguments

Arguments can start with `-`, `--` or `/`, and are not case-sensitive.

| Argument | Effect |
|----------|--------|
| `-data=<path>` | Use `<path>` as the data folder |
| `-nobrowser` | Don't open a browser on start |
| `-nosingleinstancecheck` | Start even if another Gamarr process is running |
| `-terminateexisting` | Stop another running Gamarr before starting |
| `-?` | Show help and exit |
| `-i`, `-u` | Windows only: install or uninstall the `Gamarr` Windows service |
| `-registerurl` | Windows only: register the URL so other devices can reach Gamarr |

Example:

```sh
./Gamarr -nobrowser -data=/srv/gamarr
```

## Ports and addresses

- HTTP: **6464**. HTTPS (when enabled): **6465**.
- Gamarr listens on every interface (`*`) by default. Set `BindAddress` to `127.0.0.1` to only accept local
  connections, for example behind a reverse proxy on the same machine.
- Behind a reverse proxy under a path, set `UrlBase` (for example `/gamarr`) and proxy that path to Gamarr. A
  request without the prefix is redirected to it.
- `GET /ping` answers without authentication and is meant for health checks.

## Authentication

Gamarr requires authentication. On first start the web interface asks you to choose a method and a username and
password before you can do anything else (see [First run](installation.md#first-run)).

| Method | `AuthenticationMethod` | Notes |
|--------|------------------------|-------|
| Forms (Login Page) | `Forms` | Recommended |
| Basic (Browser Popup) | `Basic` | Kept for compatibility |
| External | `External` | Gamarr does no login itself. Only use this behind a reverse proxy or SSO that does |
| None | `None` | The first-run dialog can't be saved with None, and keeps appearing while the method is None |

**Authentication Required** sets which requests need a login:

- **Enabled** (`Enabled`): every request.
- **Disabled for Local Addresses** (`DisabledForLocalAddresses`): no login from private network addresses.
  `TrustCgnatIpAddresses` extends that to CGNAT addresses.

Change these in **Settings > General > Security**, or set them with `Gamarr__Auth__Method` and
`Gamarr__Auth__Required` (the Docker Compose and Kubernetes examples do).

## API key

Gamarr's API (`/api/v1` for games, releases, queue and history, and `/api/v3` for settings and system endpoints) and
tools that talk to it use an API key. Gamarr generates a random one on first start.

- See or reset it in **Settings > General > Security > API Key**.
- Send it as the `X-Api-Key` header (or the `apikey` query parameter).
- To fix it, set `ApiKey` in `config.xml` or `Gamarr__Auth__ApiKey` (the Kubernetes example reads it from a Secret).

## Logging

- Log files are in `logs/` in the data folder: `gamarr.txt` (info and above), `gamarr.debug.txt` (when
  `LogLevel` is `debug` or `trace`) and `gamarr.trace.txt` (when it is `trace`).
- Set the level in **Settings > General > Logging** or with `LogLevel` / `Gamarr__Log__Level`. Use `trace` only
  while investigating a problem; it is very verbose.
- **System > Log Files** lets you view and download the files.
- The console log uses a plain text format by default. `Gamarr__Log__ConsoleFormat=Clef` writes one JSON object per
  line ([CLEF](https://clef-json.org/)), which log collectors such as Loki, Seq or Elasticsearch can read. The
  `ConsoleLogFormat` key in `config.xml` (not written by default) does the same, but only the environment variable
  applies to the first lines logged at start-up.

Logs and backups can contain your paths, indexer and download client names. API keys and passwords are removed from
log lines, but check a log before sharing it.

## PostgreSQL

Gamarr keeps Sonarr's PostgreSQL support. SQLite (`gamarr.db`) is the default and is what the Docker, Kubernetes and
package setups use. To use PostgreSQL instead, create two empty databases and set, before Gamarr first starts:

| Variable | `config.xml` key | Default |
|----------|------------------|---------|
| `Gamarr__Postgres__Host` | `PostgresHost` | empty (PostgreSQL off) |
| `Gamarr__Postgres__Port` | `PostgresPort` | `5432` |
| `Gamarr__Postgres__User` | `PostgresUser` | empty |
| `Gamarr__Postgres__Password` | `PostgresPassword` | empty |
| `Gamarr__Postgres__MainDb` | `PostgresMainDb` | `gamarr-main` |
| `Gamarr__Postgres__LogDb` | `PostgresLogDb` | `gamarr-log` |

Never point Gamarr at a Sonarr database: if Sonarr shares the PostgreSQL server, keep the default `gamarr-` names or
choose others of your own.

The CI build runs the unit tests against PostgreSQL as well as SQLite. There is no tool to move an existing SQLite
library to PostgreSQL.

## Error reporting

Gamarr sends no telemetry and no error reports to the project or to Sonarr. Errors are only reported when you set
the environment variable `GAMARR_SENTRY_DSN` to the DSN of your own [Sentry](https://sentry.io) project. Server and
browser errors then go to that project while **Send Anonymous Usage Data** (`AnalyticsEnabled`, on by default) is on.
Without the variable, nothing is sent, whatever that setting says.
