# Contributing to Gamarr

Thank you for helping with Gamarr. Bug reports, documentation fixes and code are all welcome.

Gamarr is a fork of [Sonarr](https://github.com/Sonarr/Sonarr). Please don't take Gamarr questions or bugs to
Sonarr's issue tracker, forums or Discord: Sonarr's team does not support Gamarr.

## Reporting bugs and requesting features

Use [GitHub issues](https://github.com/Nikorag/gamarr/issues). For a bug, include:

- the Gamarr version (System > Status) and how you run it (Docker image tag, package, from source);
- what you did, what you expected and what happened;
- the relevant part of the log (System > Logs). Remove API keys, tokens, passwords and private URLs first.

Check the [troubleshooting guide](docs/troubleshooting.md) and the [roadmap](docs/roadmap.md) first: known gaps
are listed there.

## Ground rules

- **No ROMs, BIOS files or DAT files** in the repository, in issues or in pull requests, including test
  fixtures. Tests use synthetic files.
- **No integrations with ROM sites**, and no integration with any source whose terms forbid automated access.
  Gamarr talks only to services the user configures (indexers, download clients, RomM) and to metadata sources
  whose terms allow it.
- **Keep upstream attribution.** Don't remove or alter Sonarr's copyright notices (`COPYRIGHT.md`,
  `LICENSE.md`, file headers) or the credit to Sonarr in the README and the app.
- **No calls to Sonarr's services** ([ADR 0004](docs/adr/0004-no-upstream-services.md)).
- Contributions are licensed under the GNU General Public License v3.0, the licence of the project.

## Pull requests

1. Fork the repository and create a branch from `main` with a name that says what it does
   (`fix-archive-extraction`, `add-layout-batocera`).
2. Make the change. Keep each pull request to one fix or feature.
3. Add or update tests. Bug fixes need a test that fails without the fix; features need unit tests, and changes to
   the download-to-import workflow should keep `GameWorkflowFixture` passing.
4. Run the checks (see [Development](docs/development.md)):
   - `dotnet build src/Sonarr.sln -p:Platform=Posix` (or `Windows`) with no warnings;
   - the unit tests for the projects you touched;
   - `yarn lint`, `yarn stylelint` and `yarn build`.
5. Update the documentation in `docs/` if behaviour or settings change, and add UI text to
   `src/NzbDrone.Core/Localization/Core/en.json`.
6. Open the pull request against `main` and describe what changed and how you tested it. Draft pull requests are
   fine if you want early feedback.

Rebase on `main` rather than merging `main` into your branch.

## Code style

- C#: follow the existing code. StyleCop analysers and `.editorconfig` are enforced at build time and warnings
  are errors. Four spaces, no tabs.
- TypeScript and CSS: ESLint and Stylelint (`yarn lint`, `yarn stylelint`). New frontend code is TypeScript.
- Commit with Unix (LF) line endings.
- Keep the internal `Sonarr.*` and `NzbDrone.*` project and namespace names
  ([ADR 0001](docs/adr/0001-keep-internal-names.md)). Only rename what users see.
- The UI keeps Sonarr's layout with the Gamarr logo and purple accents. Reuse Sonarr's existing components
  rather than introducing new visual styles.
- Write UI text and documentation in plain British English.

## Design changes

For a significant change (a new provider type, a database change, a new integration), open an issue first. Larger
decisions are recorded as ADRs in [docs/adr](docs/adr/); add one if your change makes a decision that others will
need to know about.
