# ADR 0001: Keep internal project and namespace names

Status: accepted (2026-12-21)

Gamarr keeps the `NzbDrone.*` namespaces and `Sonarr.*` project/assembly names internally and rebrands only
what users and operators see: executables (`Gamarr`, `Gamarr.Console`), product name, service and process
names, app-data folder, database and pid file names, environment variable prefix (`Gamarr__`), UI and logs.

Renaming ~10k files would bury functional changes in noise and make upstream fixes impossible to merge.
Radarr and Lidarr took the same approach. The updater assembly (`Sonarr.Update`) is internal and unchanged.
