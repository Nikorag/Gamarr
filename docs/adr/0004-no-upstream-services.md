# ADR 0004: No calls to Sonarr services

Status: accepted (2026-12-21)

A Gamarr build must not report errors to, fetch updates from, or ping Sonarr's infrastructure.

- Sentry is off unless `GAMARR_SENTRY_DSN` points at the operator's own project.
- The in-app updater reports no updates; Gamarr is updated through its container image or package.
- Server-side notifications are removed. Proxy and clock checks use the IGDB API endpoint
  (`GamarrConnectivity.ReferenceUrl`), which Gamarr must reach anyway.
- The scene-mapping task is unscheduled. SkyHook and other TV-only calls are removed with the TV code.
