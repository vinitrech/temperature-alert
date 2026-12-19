---
name: Temperature Dashboard - Test Plan
feature: Temperature Dashboard
date: 2026-12-19
updated: 2026-12-19
---

# Test Plan: Temperature Dashboard

## Stack

- **Unit tests:** xUnit + FluentAssertions in the existing `TemperatureAlert.Tests` project.
- **Target framework:** `net11.0`.
- **UI:** Blazor Web App with interactive server rendering and local static assets only.
- **Database fixtures:** temporary SQLite databases created with the existing `SqliteAlertStore` or raw SQL, cleaned up per test.

## Test design seams

- `DashboardConfiguration`: parses `TEMPERATURE_ALERT_DB_PATH` and `TEMPERATURE_DASHBOARD_SESSION_GAP_SECONDS`, resolves relative paths, and validates values.
- `TemperatureSessionBuilder`: sorts alerts and groups them into numbered sessions by timestamp gaps.
- `TemperatureSession`: exposes start/end/duration/count/min/max/average and highest alert.
- `TemperatureDashboardStore`: opens SQLite read-only and loads alerts/sessions plus alert details with related readings, returning clear missing-database and load-error results.
- `TimelineGeometry`: computes timeline point positions and axis ranges in a culture-independent way.
- `Dashboard` component / timeline chart: renders sessions, timeline points, and details; verified by unit-adjacent geometry tests and an HTTP smoke check.
- `DashboardChangeMonitor` / `DashboardLiveUpdateService`: fingerprints the SQLite database read-only, raises a change event when the file or alert/reading data changes, and polls on the configured interval.

## Unit test suites

### 1. DashboardConfiguration

Cases:
1. Defaults: database path resolved from `./data/temperature-alerts.db` when no candidate exists, session gap 300 seconds.
2. Default discovery picks the first existing candidate among `./data/temperature-alerts.db`, `./TemperatureAlert/data/temperature-alerts.db`, and `../TemperatureAlert/data/temperature-alerts.db`, falling back to `./data/temperature-alerts.db`.
3. Valid overrides for database path and session gap are applied.
4. Relative database paths resolve to absolute paths.
5. Invalid database paths (empty/whitespace, invalid syntax handled by shared config validation) throw `ConfigurationException` naming `TEMPERATURE_ALERT_DB_PATH`.
6. Invalid session gaps (zero, negative, non-integer, overflow, whitespace/empty) throw `ConfigurationException` naming `TEMPERATURE_DASHBOARD_SESSION_GAP_SECONDS`.

### 2. TemperatureSessionBuilder / TemperatureSession

Cases:
1. Empty input returns no sessions.
2. Out-of-order alerts are sorted by timestamp then id before grouping.
3. Alerts within and exactly at the gap threshold stay in one session; a gap greater than the threshold starts a new session.
4. Multiple sessions are numbered chronologically starting at 1 with correct start/end/count.
5. Session computes minimum, maximum, and average highest temperature.
6. Single-alert session has zero duration and start equals end.
7. Negative gap is rejected.

### 3. TemperatureDashboardStore

Cases:
1. Missing database returns `DatabaseExists = false`, no sessions, and creates no file.
2. Existing database with alert and reading rows returns alerts ordered by timestamp then id and sessions grouped with the configured gap.
3. Missing tables in an existing database return a populated error message instead of throwing.
4. `LoadAlert` returns alert fields and only the related `temperature_readings` rows ordered by sensor path then id.
5. `LoadAlert` for a non-existent id returns null.
6. Loading alerts does not modify database rows or schema.
7. Invalid timestamp rows are ignored.
8. Alert and reading records include stored sensor names, and also load as `null` names from an earlier schema without `sensor_name` columns.
9. DashboardFormat converts timestamps using the supplied browser UTC offset (including negative and half-hour offsets), formats the timezone label, and defaults to UTC.

### 4. TimelineGeometry

Cases:
1. Points are ordered by timestamp with increasing x coordinates within the plot area; y scales inversely with temperature.
2. Single-alert session renders one centered point.
3. Equal temperatures render at the vertical center of the plot area.
4. Y axis range includes padding around min/max.
5. Coordinates are deterministic and bounded for negative and high temperatures.

### 5. Hosting / composition

Cases:
1. Dashboard process starts against a temp SQLite database and serves `/` with HTTP 200 containing the dashboard heading, session summary, timeline markup, and `Live` indicator.
2. Dashboard does not create a missing database on startup or page load.
3. Invalid `TEMPERATURE_DASHBOARD_SESSION_GAP_SECONDS` exits non-zero with stderr error and empty/insignificant stdout.
4. Served page includes the local client script used to read the browser UTC offset (SSR initially renders UTC).

### 6. Live updates

Cases:
1. Baseline check on a missing database raises no change event and creates no files.
2. Writing a new alert raises the change event once, and repeated checks with no changes raise none.
3. Creating a missing database later, deleting it, or changing an existing file with missing tables raises change events for each transition.
4. Adding readings or alerts changes the fingerprint and raises an event.
5. Polling leaves database rows and schema unchanged.
6. `DashboardLiveUpdateService` polls on the configured interval and raises change events for new writes until cancelled.

## Scenario traceability

| Spec scenario | Covered by |
|---|---|
| S1 Missing database | Store 1, Composition 2 |
| S2 Sessions grouped by timestamp gaps | Session 2–4 |
| S3 Session summaries | Session 4–6, Store 2 |
| S4 Timeline | Geometry 1–5, Composition 1 |
| S5 Point details | Store 4–5 |
| S6 Session switch | Component behavior + manual check |
| S7 Refresh | Store 2 + manual check |
| S8 Read-only | Store 1, Store 6 |
| S9 Config validation | Config 4–5, Composition 3 |
| S10 Read failure | Store 3 |
| S11 Browser-local timestamps | Store 9, Composition 4 |
| S12 Sensor names | Store 8 + component rendering |
| S13 Live updates | Live updates 1–6, Composition 1 |
| S14 Selection preserved on live update | Component behavior + manual check |
| S15 Database lifecycle live updates | Live updates 1, 3, 5 |
| S16 Manual refresh still works | Store 2 + manual check |

## Definition of done

- All unit suites pass with `dotnet test`; build has no warnings (warnings as errors).
- Spec open questions OQ-1..OQ-3 resolved and recorded.
- Dashboard manually verified locally against a SQLite database with multiple sessions.
