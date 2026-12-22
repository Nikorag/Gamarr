# Development

This page explains how to build, run and test Gamarr from source, and where to start when adding a metadata
source, an indexer or a library layout. Read [Architecture](architecture.md) first for how the pieces fit together,
and [CONTRIBUTING.md](../CONTRIBUTING.md) before opening a pull request.

## Prerequisites

- **.NET SDK 8.0.405**, pinned in `global.json` at the repository root. Other SDK versions are refused by
  `dotnet` unless you change `global.json`, so install that exact version.
- **Node.js 20 and Yarn 1.** `package.json` pins Node 20.11.1 and Yarn 1.22.19 through Volta (CI uses Volta);
  any Node 20 with Yarn 1 works.
- **Git.**
- An editor with C# support (Visual Studio, Rider or VS Code with the C# extension) and TypeScript support.

Internal project and namespace names are still `Sonarr.*` and `NzbDrone.*`
([ADR 0001](adr/0001-keep-internal-names.md)). Only what users see is called Gamarr.

## Building the backend

The solution is `src/Sonarr.sln`. Choose the solution platform for your operating system:

```bash
# macOS or Linux
dotnet build src/Sonarr.sln -p:Platform=Posix

# Windows
dotnet build src/Sonarr.sln -p:Platform=Windows
```

The `Posix` platform leaves out the Windows-only projects (the tray application). The output goes to
`_output/net8.0`, test assemblies to `_tests/net8.0`, and intermediate files to `_temp`.

To build only the application without the tests, build the console project:

```bash
dotnet build src/NzbDrone.Console/Sonarr.Console.csproj
```

CI builds self-contained releases for every runtime with
`dotnet msbuild -restore src/Sonarr.sln -p:Configuration=Release -p:Platform=<Posix|Windows> -p:RuntimeIdentifiers=<rid> -p:SelfContained=True -t:PublishAllRids`
(see `.github/actions/build/action.yml`).

## Building the frontend

```bash
yarn install
yarn build      # one-off build into _output/UI
yarn start      # webpack in watch mode: rebuilds _output/UI as you edit
```

`yarn build --env production` makes a production build (what CI and the Docker image use). Type checking runs as
part of the webpack build (`fork-ts-checker-webpack-plugin`), so type errors appear in the `yarn build` and
`yarn start` output. There is no separate `tsc` script: running `tsc` directly against `tsconfig.json` reports
errors in `node_modules` type definitions, so rely on the webpack build.

## Running locally

Build the backend and the frontend, then run the `Gamarr` executable from `_output/net8.0`
(`Gamarr.Console.exe` on Windows):

```bash
_output/net8.0/Gamarr -nobrowser -data=/path/to/dev-data
```

- `-data=<folder>` uses a separate data folder, so your development database and `config.xml` stay apart from a
  real install. Without it Gamarr uses its normal app-data folder (for example `~/.config/Gamarr` on Linux).
- `-nobrowser` stops Gamarr opening a browser window on start.
- Open `http://localhost:6464`.

The frontend is served from `_output/UI`, so with `yarn start` running you only need to reload the page to see
frontend changes. Backend changes need a rebuild and restart.

Gamarr never opens a Sonarr database or app-data folder, so it is safe to run next to a Sonarr install
([ADR 0002](adr/0002-database-baseline.md)).

## Tests

Tests use NUnit. Test projects build into `_tests/net8.0`.

| Project                         | What it covers |
|---------------------------------|----------------|
| `NzbDrone.Core.Test`            | Most unit tests: parser, match engine, decision specifications, import, layouts, archives, DATs, metadata sources, RomM. |
| `NzbDrone.Common.Test`, `NzbDrone.Host.Test`, `NzbDrone.Api.Test`, `NzbDrone.Libraries.Test`, `NzbDrone.Mono.Test`, `NzbDrone.Windows.Test`, `NzbDrone.Update.Test` | Infrastructure and platform-specific tests. |
| `NzbDrone.Integration.Test`     | Starts a real Gamarr process and drives it through the API. |
| `NzbDrone.Automation.Test`      | Browser automation tests (category `AutomationTest`), not run in CI. |

Tests are grouped by NUnit category. CI excludes `ManualTest`, and `WINDOWS` or `LINUX` depending on the
operating system. Unit tests exclude `IntegrationTest` and `AutomationTest`:

```bash
dotnet test src/NzbDrone.Core.Test/Sonarr.Core.Test.csproj \
  --filter "TestCategory!=ManualTest&TestCategory!=WINDOWS&TestCategory!=IntegrationTest&TestCategory!=AutomationTest"
```

`scripts/test.sh <Linux|Mac|Windows> <Unit|Integration|Automation> Test` runs the same filters over the built test
assemblies in `_tests`.

### Integration tests

Integration tests (category `IntegrationTest`) start the `Gamarr` executable from `_output/net8.0` (in a Debug
build) on Gamarr's test port range (6465 and up), so build the backend first:

```bash
dotnet build src/Sonarr.sln -p:Platform=Posix
dotnet test src/NzbDrone.Integration.Test/Sonarr.Integration.Test.csproj --filter "TestCategory=IntegrationTest"
```

`ApiTests/GameWorkflowFixture.cs` is the end-to-end test of the game workflow (about 38 seconds). It runs stub
TheGamesDB and Torznab services inside the test process and uses a synthetic Master System ROM and a Torrent
Blackhole download client, so nothing leaves the machine. It configures the metadata source, searches, adds a
game on a platform, monitors it, searches the indexer, grabs, lets the blackhole "finish" the download, imports
it and checks the EmuDeck path and the release status. Run it on its own with:

```bash
dotnet test src/NzbDrone.Integration.Test/Sonarr.Integration.Test.csproj --filter "FullyQualifiedName~GameWorkflowFixture"
```

Test fixtures must never contain real ROM content. Use synthetic files, as the existing tests do.

## Linting

```bash
yarn lint            # ESLint over frontend/
yarn lint-fix        # ESLint with --fix
yarn stylelint       # Stylelint over frontend/**/*.css
```

C# style is enforced at build time by StyleCop analysers (`src/stylecop.json`) and `.editorconfig`; warnings
that are errors fail the build.

## Translations

UI text is looked up by key with `translate('Key')` (`frontend/src/Utilities/String/translate.ts`) on the frontend
and `ILocalizationService` on the backend. Add new keys to
`src/NzbDrone.Core/Localization/Core/en.json`. The other language files are Sonarr's and are not maintained for
Gamarr; missing keys fall back to English.

## Extending Gamarr

### Adding a metadata source

1. Create a folder under `src/NzbDrone.Core/GameMetadata/` (see `Igdb`, `ScreenScraper` and `TheGamesDb`).
2. Add a settings class implementing `IProviderConfig` with its validator; the fields appear in Settings >
   Metadata Sources automatically.
3. Subclass `GameMetadataSourceBase<TSettings>`, which implements `IGameMetadataSource`. Provide `Name`,
   `SourceKey` (a short stable key such as `igdb`), `RateLimit`, `Search`, `GetGame` and the connection test. The
   base class handles rate limiting, timeouts, retries and back-off. Throw `GameMetadataSourceUnavailableException`
   for outages so `GameLookupService` fails over to the next source, and `GameMetadataAuthenticationException` for
   bad credentials.
4. Add the source's platform ids to `providerIds` for each platform in
   `src/NzbDrone.Core/Platforms/platforms.json`, keyed by your `SourceKey`.
5. Add tests in `src/NzbDrone.Core.Test` with synthetic fixtures, and say in the fixture that it is synthetic.

Providers are discovered by the provider framework, so no registration code is needed.

Only add sources whose terms permit automated access, and never a source that hosts or links to ROMs.

### Adding an indexer

Indexers implement `IIndexer` (`src/NzbDrone.Core/Indexers`), usually through `HttpIndexerBase<TSettings>`. An
indexer provides an `IIndexerRequestGenerator`, which builds RSS requests (`GetRecentRequests`) and search
requests from `GameSearchCriteria` (`GetSearchRequests`), and an `IParseIndexerResponse` that turns responses into
releases. `Newznab` and `Torznab` are the examples to follow; search queries come from the user's templates via
`IndexerSearch/SearchQueryBuilder.cs`. The release parser and match engine run after the indexer, so an indexer only
has to return titles, links, sizes and categories.

### Adding a library layout

Layouts are the `LibraryLayout` enum (`src/NzbDrone.Core/Games/Import/LibraryLayout.cs`). The platform folder
for each layout is built in `GamePathBuilder.GetRelativePlatformFolder`
(`src/NzbDrone.Core/Games/Import/GamePathBuilder.cs`). To add one:

1. Add the enum value (append it; the value is stored in the root folder table).
2. Add its case to `GetRelativePlatformFolder`. If it needs a new per-platform folder name, add a field to the
   platform registry (`PlatformDefinition` and `platforms.json`).
3. Add the option to `frontend/src/RootFolder/libraryLayout.ts` and the `LibraryLayout` type in
   `frontend/src/typings/RootFolder.ts`, with its label in `en.json`.
4. Add tests for the paths it produces, and check the folder names against the target project's own source, as
   [ADR 0007](adr/0007-import-and-layouts.md) does for EmuDeck and RomM.

Many needs are met by the Custom layout instead, which takes a template with the tokens `{PlatformId}`,
`{PlatformName}`, `{PlatformShortName}`, `{EmuDeckFolder}`, `{RomMSlug}` and `{Manufacturer}`.

## Continuous integration

Two GitHub Actions workflows run on pushes to `main` and `gamarr/**` and on pull requests to `main`:

- **`.github/workflows/build_v5.yml`** (Build): builds the backend for every runtime (Linux, musl, ARM, macOS,
  Windows, FreeBSD), builds and lints the frontend (`yarn lint`, `yarn stylelint`, `yarn build --env production`),
  and runs unit tests on Linux, macOS and Windows, unit tests against PostgreSQL, and integration tests on all
  three operating systems. Changes only under `docs/` or `deploy/` don't trigger it. The per-runtime builds are
  uploaded as workflow artifacts.
- **`.github/workflows/docker.yml`** (Docker): builds the amd64 image and smoke-tests it (health check, `/ping`, UI
  served, config and database created, clean `docker stop`), then builds amd64 and arm64.

## Releases

`main` is the release branch. Releases are made only from tags on it:

- **Versions**: push a `vX.Y.Z` tag on a commit of `main` (`git tag v1.2.0 && git push origin v1.2.0`). The Release
  workflow checks the tag is on `main`, builds and tests the commit on Linux as version `X.Y.Z.0`, publishes the
  image as `X.Y.Z`, `X.Y`, `X` and `latest`, then creates the GitHub release with notes generated from the merged
  changes and the image's pull command.
- **Nightlies**: the Nightly workflow runs at 05:00 UTC. When `main` has changed since the last nightly it tags it
  `nightly-YYYYMMDD` and runs the same release as a pre-release (version: the latest release's `X.Y.Z` plus the
  run number, `10.0.0.N` before the first release), published as the `nightly` and `nightly-YYYYMMDD` images. The
  newest seven nightlies are kept. Run it by hand from the Actions tab (**Nightly > Run workflow**); a run on a day
  that already has a nightly, once `main` has moved on, is tagged `nightly-YYYYMMDD.2`, `.3` and so on.

Pushes to `main` also publish the `main` image; other branches and pull requests build without publishing. The
Dockerfile and its design are described in [ADR 0009](adr/0009-deployment.md); deployment examples are in `deploy/`.

CI runs on GitHub's Linux runners only: the Build workflow builds `linux-x64` and runs the unit tests (SQLite and
PostgreSQL) and integration tests there. Releases are the Docker image; the Windows, macOS and archive packaging in
`distribution/` and `.github/actions/package` is not run.

Tests marked `[NetworkTest]` call third-party sites (badssl.com, Sonarr's httpbin servers). They run on pushes and
pull requests but are skipped by release and nightly builds, so an outage at one of those sites cannot block a
release.
