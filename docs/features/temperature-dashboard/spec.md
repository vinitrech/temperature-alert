---
name: Temperature Dashboard
status: Done
projects: [TemperatureDashboard]
date: 2026-12-19
updated: 2026-12-19
---

# Temperature Dashboard

## Problem / goal

Provide a simple local Blazor dashboard to browse the temperature alerts already persisted in the SQLite database by `TemperatureAlert`. The dashboard groups consecutive alerts into sessions based on their timestamps so sessions can be compared, shows the temperature timeline for a selected session, and lets the user click a timeline point to inspect the alert and its related sensor readings. The dashboard is read-only and never modifies the database.

## Client rules

1. **Delivery (confirmed 2026-12-19).** Add a separate Blazor Web App project, `TemperatureDashboard`, to the solution using interactive server rendering. It runs locally, serves all CSS/JavaScript from the app (no CDN or external network assets), and does not change the background service.
2. **Database access (updated 2026-12-19).** Read the SQLite database configured by `TEMPERATURE_ALERT_DB_PATH`. When that variable is unset, resolve the default relative to the current working directory to the first existing file among `./data/temperature-alerts.db`, `./TemperatureAlert/data/temperature-alerts.db`, and `../TemperatureAlert/data/temperature-alerts.db`; if none exists, use `./data/temperature-alerts.db`. This matches both repo-root runs and `dotnet run --project`, which places the alert service's relative default under its project directory. Path validation matches `TemperatureAlert`. The dashboard opens SQLite read-only, never creates parent directories, schema, or the database file. An invalid configured path fails fast at startup with a clear stderr error and non-zero exit code.
3. **Missing or unreadable database.** If the database file does not exist, the page renders the message `Database not found at '<path>'. Start TemperatureAlert or set TEMPERATURE_ALERT_DB_PATH.` and does not create the file. If the database cannot be read or queried (missing tables, locked/corrupt database), the page renders `Failed to load dashboard data: <reason>` without crashing the app.
4. **Session grouping (confirmed 2026-12-19).** Alerts are ordered chronologically by parsed timestamp, then by id, and grouped into sessions: a new session starts whenever the gap between consecutive alerts is strictly greater than the session gap threshold. The threshold is configured by `TEMPERATURE_DASHBOARD_SESSION_GAP_SECONDS`, a positive integer with default `300` (5 minutes). Invalid values fail fast at startup with a clear stderr error and non-zero exit code. Sessions are numbered chronologically starting at `1`.
5. **Timestamps (updated 2026-12-19).** Alerts are stored as UTC ISO-8601 and parsed culture-independently. The dashboard displays timestamps in the browser client machine's local time, using the client's current UTC offset obtained from the browser (for example `UTC-03:00`) with the offset shown next to timestamps and column headers. Before the interactive client supplies its offset (for example during prerendering), UTC is used; once interactive, the page re-renders with the browser offset. Rows with unparseable timestamps are ignored.
6. **Alert and reading data (updated 2026-12-19).** Alerts expose id, timestamp, type, highest temperature, winning sensor path, and optional sensor name from `temperature_alerts`. Related items are the rows in `temperature_readings` for that alert, ordered by sensor path then id, exposing sensor path, optional sensor name, and temperature. Databases created before `sensor_name` existed remain readable with `NULL` names.
7. **Sessions overview.** The page shows sessions newest first with number, start, end, duration, alert count, minimum, maximum, and average highest temperature. The latest session is selected by default. Selecting a session shows its timeline.
8. **Timeline (confirmed 2026-12-19).** The selected session's timeline plots each alert by timestamp (x-axis) and temperature in °C (y-axis) as a connected line with clickable points, plus readable axis labels. A single-alert session renders one centered point.
9. **Point details (updated 2026-12-19).** Clicking a timeline point highlights it and shows the alert id, timestamp, type, highest temperature, winning sensor name and path, and all related `temperature_readings` rows with their names, paths, and temperatures. Clicking another point replaces the details; selecting another session clears the previous point selection.
10. **Refresh (updated 2026-12-19).** A `Refresh` button reloads sessions and selected alert details from SQLite on demand. The dashboard also refreshes automatically through live updates as described in rule 12.
11. **Hosting.** The app listens on `http://127.0.0.1:5080` by default; standard ASP.NET Core configuration (for example `ASPNETCORE_URLS`) can override it. There is no authentication because it is a local personal tool.
12. **Live updates (confirmed 2026-12-19).** A background poller checks the SQLite database every 1 second using read-only access, detecting file existence changes and new or changed alert/reading rows. When the data changes, the dashboard pushes the updated sessions and selected alert details to the connected browser through the existing Blazor Server interactive circuit. The selected session and selected timeline point are preserved when they still exist; new sessions appear in the sessions table without changing the current selection. While automatic updates are active, the header shows a `Live` indicator. Polling never creates, locks for writing, or modifies the database, and a missing or unreadable database that appears, disappears, or becomes readable updates the displayed state without crashing the app or stopping polling.

## Behavior / acceptance scenarios

- **S1 Missing database.** Given a database path that does not exist, when the dashboard is opened, then it shows the database-not-found message naming the path and creates no files.
- **S2 Sessions grouped by timestamp gaps.** Given alerts separated by gaps of 5 minutes or less and a gap greater than 5 minutes, when the dashboard loads, then alerts with gaps `<= 300s` share a session and a gap `> 300s` starts a new chronologically numbered session.
- **S3 Session summaries.** Given multiple sessions, when the page loads, then sessions appear newest first with start/end/duration/count/min/max/average, and the latest session is selected.
- **S4 Timeline.** Given a selected session, when it renders, then each alert appears as a point with chronological x positioning, temperature-scaled y positioning, and connected line; a one-alert session shows one centered point.
- **S5 Point details.** Given the user clicks a timeline point, when details load, then the alert fields and every related sensor reading for that alert are shown and the point is highlighted.
- **S6 Session switch.** Given a previously selected point, when another session is selected, then the timeline switches and previous point details are cleared.
- **S7 Refresh.** Given new alerts were written to SQLite after page load, when `Refresh` is clicked, then new alerts and sessions appear.
- **S8 Read-only.** Given the dashboard runs with a valid database, when sessions and details are loaded, then the database file contents are unchanged and no tables or parent directories are created.
- **S9 Config validation.** Given an invalid session gap or invalid database path, when the dashboard starts, then it writes a clear stderr error and exits non-zero.
- **S10 Read failure.** Given an existing SQLite file without the expected tables, when the dashboard loads, then it shows a clear load error and stays running.
- **S11 Browser-local timestamps.** Given a browser reporting UTC-03:00, when the interactive page renders, then session starts/ends, timeline labels, details, and the timezone label display local `UTC-03:00` times; without a client offset the page falls back to UTC.
- **S12 Sensor names.** Given readings with stored sensor names, when point details are shown, then the winning sensor and readings table display the names alongside paths; older rows without names display a placeholder.
- **S13 Live updates.** Given an open dashboard on a valid database, when a new alert is written to SQLite, then within the polling interval the sessions table and timeline update without a manual refresh and the header shows the `Live` indicator.
- **S14 Selection preserved on live update.** Given a selected session and timeline point, when new alerts are written, then the selection and details stay active while updated data is shown; a newly created session appears in the sessions table without replacing the selection.
- **S15 Database lifecycle live updates.** Given the database is missing, unreadable, or later created, when its state changes on disk, then polling detects the transition, the page updates to the new state (missing message, load error, or sessions), and no files are created by the dashboard.
- **S16 Manual refresh still works.** Given live updates are active, when `Refresh` is clicked, then sessions and selected details are reloaded immediately.

## Out of scope

- Editing, deleting, or exporting alerts.
- Side-by-side session overlay/comparison beyond the timestamp-based session grouping and summary.
- Authentication, remote/multi-user hosting, or exposure beyond localhost by default.
- Watch notifications pushed from `TemperatureAlert` (change detection relies on read-only SQLite polling instead of changing the background service).
- Configurable live-update interval or external event/API clients.
- Database migrations, retention, aggregation tables, or modifying `TemperatureAlert` output/schema.
- Third-party charting libraries, CDN assets, or external network access.

## Open questions

- **OQ-1 (Resolved 2026-12-19).** Deliver as a separate Blazor Web App project using interactive server rendering.
- **OQ-2 (Resolved 2026-12-19).** Group consecutive alerts into sessions using a default 5-minute timestamp gap threshold; show the grouped timeline with session summaries.
- **OQ-3 (Resolved 2026-12-19).** Clicking a timeline point shows the alert details and all related sensor readings.
- **OQ-4 (Resolved 2026-12-19).** Push updates through the existing Blazor Server interactive circuit using a background read-only SQLite poller; do not add an HTTP streaming endpoint or change `TemperatureAlert`.
- **OQ-5 (Resolved 2026-12-19).** Poll SQLite every 1 second and preserve the selected session and point when live updates arrive; keep the latest session selected only on initial load.

## Delivery notes

- Added `TemperatureDashboard` to `TemperatureAlert.sln` as a Blazor Web App with interactive server rendering and local static assets. `TemperatureAlert` is unchanged.
- Run locally:
  ```sh
  TEMPERATURE_ALERT_DB_PATH=./data/temperature-alerts.db \
  dotnet run --project TemperatureDashboard/TemperatureDashboard.csproj
  ```
  The app listens on `http://127.0.0.1:5080` by default; set `ASPNETCORE_URLS` to override. Optional session grouping override: `TEMPERATURE_DASHBOARD_SESSION_GAP_SECONDS` (default `300`).
- Dashboard data access uses read-only SQLite connections opened per query; it never creates the database, directories, or schema.
- Live updates (2026-12-19): added `DashboardChangeMonitor` (read-only SQLite fingerprint checks) and `DashboardLiveUpdateService` (1-second background polling) pushing reloads through the existing Blazor Server interactive circuit; the dashboard preserves session/point selection and shows a `Live` indicator. The `Refresh` button remains available.
- Verification (2026-12-19, live updates): Release build succeeded with warnings treated as errors; 132 tests passed with no skips. New tests cover missing-database baseline without file creation, alert/reading writes raising change events once, database creation/deletion/table-recovery transitions, read-only polling leaving files unchanged, and background service polling to a change event.
- Verification (2026-12-19, sensor names + browser-local time update): Release build succeeded with warnings treated as errors; 124 tests passed with no skips. Tests cover session grouping and summaries, read-only SQLite queries including earlier schemas without sensor names, timeline geometry, browser UTC-offset timestamp formatting, client offset script hosting, and process-level hosting (HTTP 200 page/CSS/script, missing database leaves no files, invalid session gap exits non-zero with stderr error).
- Verification (2026-12-19): Release build succeeded with warnings treated as errors; 112 tests passed with no skips. New tests cover dashboard configuration, session grouping and summaries, read-only SQLite queries and error handling, timeline geometry, and process-level hosting (HTTP 200 page/CSS, missing database leaves no files, invalid session gap exits non-zero with stderr error). Default localhost:5080 startup was also smoke-tested manually.

## Links

- [Test plan](test-plan.md)
- Feature index: [docs/FEATURES.md](../../FEATURES.md)
- Decisions / lessons: [docs/LESSONS.md](../../LESSONS.md)
