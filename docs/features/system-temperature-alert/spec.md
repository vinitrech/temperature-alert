---
name: System Temperature Alert
status: Done
projects: [TemperatureAlert]
date: 2026-12-18
updated: 2026-12-19
---

# System Temperature Alert

## Problem / goal

Provide a small .NET background service for personal use that runs directly via CLI on a Linux host and emits a structured alert every minute containing the current system temperature. Each alert reports the highest temperature plus the temperatures of all readable sensors, and is also persisted to a local SQLite database. Temperature data comes exclusively from local Linux sysfs system APIs. There is no network access, external service, shell command execution, or third-party monitoring integration.

## Client rules

1. **Alert cadence (confirmed 2026-12-18).** Emit one temperature alert every minute (default 60 seconds) regardless of the temperature value. There is no threshold logic.
2. **Temperature selection (updated 2026-12-18).** Read every available thermal and hwmon sensor. Report the highest temperature in the existing `temperatureC`/`sensor` fields and include every readable sensor in the `sensors` list, sorted by `sensor` path using ordinal comparison.
3. **Missing sensors at startup (confirmed 2026-12-18).** If no readable, valid temperature sensor is found at startup, exit non-zero with a clear error on stderr before emitting any alert.
4. **Alert output (confirmed 2026-12-18).** Alerts are emitted as one compact structured JSON object per line to stdout.
5. **Sensor sources.** Linux sysfs only, under a configurable sysfs root (default `/sys`):
   - `<root>/class/thermal/thermal_zone*/temp`
   - `<root>/class/hwmon/hwmon*/temp*_input`
6. **Value parsing.** Sensor files contain a signed integer in millidegrees Celsius. Parse with invariant culture after trimming whitespace. The emitted value in degrees Celsius equals `millidegrees / 1000`.
7. **Invalid sensors.** Unreadable files, broken symlinks, non-integer or blank content, and integer overflow are ignored. They do not prevent other valid sensors from being used.
8. **Tie-breaking.** When multiple sensors report the same highest temperature, report the sensor with the lexicographically smallest absolute path using ordinal comparison.
9. **Alert JSON schema (updated 2026-12-19).** Compact single line, no embedded newlines, fields in this order:

   ```json
   {"timestamp":"2026-12-18T13:16:00.000Z","type":"temperature_alert","temperatureC":52.125,"sensor":"/sys/class/hwmon/hwmon0/temp1_input","name":"coretemp: Package id 0","sensors":[{"sensor":"/sys/class/hwmon/hwmon0/temp1_input","name":"coretemp: Package id 0","temperatureC":52.125},{"sensor":"/sys/class/hwmon/hwmon0/temp2_input","name":"coretemp: Core 0","temperatureC":48},{"sensor":"/sys/class/thermal/thermal_zone0/temp","name":"x86_pkg_temp","temperatureC":42.5}]}
   ```

   - `timestamp`: UTC ISO-8601 with exactly millisecond precision, `yyyy-MM-dd'T'HH:mm:ss.fff'Z'`, invariant culture.
   - `type`: always `"temperature_alert"`.
   - `temperatureC`: JSON number equal to the winning sensor's millidegrees divided by 1000; representation must not depend on host culture.
   - `sensor`: absolute path of the winning sensor file.
   - `name`: human-readable device/sensor name of the winning sensor resolved per rule 18, or JSON `null` when it cannot be determined.
   - `sensors`: array of every readable, valid sensor, sorted by `sensor` path using ordinal comparison. Each entry has `sensor` (absolute path), `name` (device/sensor name or `null`), followed by `temperatureC` (millidegrees divided by 1000). The winning entry is also present in this list.
10. **Stream usage.** Alert JSON goes to stdout and is flushed immediately after each line. Diagnostic and error messages go to stderr. Alerts are never duplicated in diagnostics. If writing an alert fails, log an error to stderr and continue to the next interval.
11. **Startup timing (confirmed 2026-12-18).** The first alert is emitted immediately after successful startup validation; subsequent alerts follow the configured interval. Intervals are measured with a monotonic timer.
12. **No overlap / no bursts.** Temperature reads and alert writes are sequential. If work takes longer than an interval, ticks never run concurrently and missed ticks are coalesced rather than emitted as a catch-up burst.
13. **Shutdown.** SIGTERM and Ctrl+C stop the service promptly and exit with code 0. No alert is started after cancellation is requested.
14. **Configuration (updated 2026-12-18).**
    - `TEMPERATURE_ALERT_INTERVAL_SECONDS`: integer number of seconds from `1` through `4,294,967` (the system timer limit), default `60`.
    - `TEMPERATURE_SYSFS_ROOT`: absolute filesystem directory, default `/sys`.
    - `TEMPERATURE_ALERT_DB_PATH`: filesystem path for the SQLite database, default `./data/temperature-alerts.db` resolved to an absolute path from the current working directory. Relative paths are allowed. Missing parent directories are created at startup.
    Invalid configuration fails fast at startup with a clear stderr error and non-zero exit code before any alert.
15. **Runtime isolation (updated 2026-12-18).** The service runs directly on the host as the invoking user, reads sensor files only under the configured sysfs root, and writes alerts only to stdout and the configured SQLite database. No network calls, telemetry, shells, or external tools.
16. **Runtime sensor loss (confirmed 2026-12-18).** If all sensors become unreadable after a successful startup, log an error to stderr, emit no alert for that tick, and keep retrying on each subsequent interval; resume alerts when a valid sensor returns.
17. **SQLite persistence (confirmed 2026-12-18).** Every emitted alert is also stored in the configured SQLite database in the same tick, using the same timestamp as the JSON alert. The schema is created automatically at startup if absent:
    - `temperature_alerts`: `id` (integer primary key autoincrement), `timestamp` (text, UTC ISO-8601 with millisecond precision), `type` (text, `temperature_alert`), `temperature_c` (real, winning sensor temperature), `sensor` (text, winning sensor path), `sensor_name` (text, nullable winning sensor name).
    - `temperature_readings`: `id` (integer primary key autoincrement), `alert_id` (integer foreign key to `temperature_alerts.id`), `sensor` (text), `sensor_name` (text, nullable), `temperature_c` (real).
    The alert row and its sensor rows are written in one transaction. Existing databases created before `sensor_name` existed are upgraded in place at startup by adding the missing nullable columns; existing rows keep `NULL` names. If the database cannot be created, opened, or initialized at startup, exit non-zero with a clear error on stderr before emitting any alert. If a runtime database write fails, log an error to stderr and continue; stdout emission is independent and still attempted.
18. **Sensor identification (confirmed 2026-12-19).** Resolve a human-readable name for each valid sensor when possible, using only files under the configured sysfs root and the same root-confinement rules as sensor readings. Trim whitespace and treat blank or unreadable metadata as absent:
    - For hwmon `tempN_input`: read the device `name` file from the containing `hwmon*` directory and the optional matching `tempN_label` file in the same directory. Combine them as `"<device name>: <label>"` when both exist, otherwise use the device name alone or the label alone, or `null` when neither exists.
    - For thermal zones `thermal_zone*/temp`: use the trimmed contents of the `type` file in the same zone directory, or `null` when absent or unreadable.
    Sensor names never affect sensor ordering, tie-breaking, or highest-sensor selection.

## Behavior / acceptance scenarios

- **S1 Initial alert.** Given at least one valid sensor and valid config, when the service starts, then it emits one valid alert JSON line immediately and exits with code 0 only when stopped.
- **S2 Interval alerts.** Given interval 5 seconds and a valid sensor, when the service runs for 16 seconds, then alerts are emitted at startup and after each subsequent interval without overlapping reads.
- **S3 Highest sensor wins.** Given thermal zone readings and hwmon readings with different values, when a tick occurs, then the alert reports the maximum across both sources and the path of that sensor.
- **S4 Invalid sensors ignored.** Given one malformed/unreadable sensor and one valid sensor, when a tick occurs, then the alert reports the valid sensor's temperature.
- **S5 Tie-break.** Given two sensors with equal maximum millidegrees, when a tick occurs, then the alert reports the lexicographically smaller ordinal path.
- **S6 No sensors at startup.** Given a sysfs root with no valid sensors (or a missing root), when the service starts, then nothing is written to stdout, a clear error is written to stderr, and the exit code is non-zero.
- **S7 Invalid config at startup.** Given a non-integer, zero, or negative interval, or a relative/empty sysfs root, when the service starts, then nothing is written to stdout, a clear error is written to stderr, and the exit code is non-zero.
- **S8 Runtime sensor loss.** Given the service started successfully and all sensors later become unreadable, when a tick occurs, then no alert is emitted for that tick, an error is logged to stderr, and the service retries on the next tick and resumes alerts if sensors return.
- **S9 Culture independence.** Given a host culture using a comma decimal separator, when an alert is emitted, then the JSON still uses a period decimal separator and valid ISO-8601 UTC timestamp.
- **S10 Graceful shutdown.** Given the service is waiting for the next tick, when SIGTERM/Ctrl+C is received, then it exits promptly with code 0 and emits no further alerts.
- **S11 Direct CLI run.** Given a Linux host with `/sys/class/thermal` and/or `/sys/class/hwmon` and valid config, when the service runs directly via CLI, then it emits the initial alert and one per interval, and stops cleanly on SIGTERM/Ctrl+C with exit code 0.
- **S12 CLI fail-fast.** Given `TEMPERATURE_SYSFS_ROOT=/nonexistent`, when the service runs directly via CLI, then it exits non-zero with a clear stderr error and empty stdout.
- **S13 Per-sensor list.** Given multiple valid thermal and hwmon sensors, when an alert is emitted, then `sensors` lists every readable sensor sorted ordinally by path with Celsius values and resolved names, while `temperatureC`/`sensor`/`name` still report the highest sensor.
- **S14 Database persistence.** Given a valid config and sensors, when an alert is emitted, then one `temperature_alerts` row and one `temperature_readings` row per readable sensor exist in the SQLite database with the same timestamp, values, and names as the JSON line.
- **S15 Database startup failure.** Given a database path that cannot be created or opened (for example a path whose parent is an existing file), when the service starts, then nothing is written to stdout, a clear error is written to stderr, and the exit code is non-zero.
- **S16 Sensor names.** Given hwmon sensors with `name` and per-input `*_label` files and a thermal zone with a `type` file, when an alert is emitted, then each sensor reports its combined device/label name (or `null` when absent), falling back safely for unreadable/outside-root metadata.
- **S17 Database migration.** Given an existing database with the earlier alert/reading schema lacking `sensor_name`, when the service starts and emits an alert, then the missing columns are added and new rows store the resolved names while old rows remain readable with `NULL` names.

## Out of scope

- Threshold-based alerts, severity levels, or alert suppression.
- Windows/macOS hosts (no Linux sysfs temperature sensors) or remote sensors.
- GPU/NVMe-specific vendor APIs; only generic sysfs thermal/hwmon files.
- Notification transports, webhooks, HTTP endpoints, metrics, log shipping, database migrations/retention tooling, or remote databases.
- Shelling out to tools such as `sensors` or reading `/proc` alternatives.
- Multi-service orchestration, Kubernetes manifests, or CI pipelines.

## Open questions

- **OQ-1 (Resolved 2026-12-18).** Emit the first alert immediately at startup, then one per interval.
- **OQ-2 (Resolved 2026-12-18).** If sensors become unreadable after startup, log an error and keep retrying each interval.
- **OQ-3 (Resolved 2026-12-18).** Add `TEMPERATURE_ALERT_INTERVAL_SECONDS` (default 60) and `TEMPERATURE_SYSFS_ROOT` (default `/sys`).
- **OQ-4 (Resolved 2026-12-18).** Target framework is `net11.0`.
- **OQ-5 (Resolved 2026-12-18).** Use `Microsoft.Extensions.TimeProvider.Testing` as a test-only dependency for deterministic time in worker tests.
- **OQ-6 (Resolved 2026-12-18).** Keep the JSON-line stdout output and also save each alert to SQLite.
- **OQ-7 (Resolved 2026-12-18).** Configure the database path with `TEMPERATURE_ALERT_DB_PATH`, defaulting to `./data/temperature-alerts.db` resolved from the current working directory.
- **OQ-8 (Resolved 2026-12-18).** Store structured alert rows in `temperature_alerts` plus one row per sensor in `temperature_readings`.
- **OQ-9 (Resolved 2026-12-18).** Keep the existing highest `temperatureC`/`sensor` fields and add a sorted `sensors` array of `{sensor, temperatureC}` objects.

## Delivery notes

- Target framework: `net11.0`; implemented and verified with the .NET 11.0.100 SDK.
- Console service with a `PeriodicTimer` / `TimeProvider` loop. Alerts are written to stdout and persisted with `Microsoft.Data.Sqlite`.
- Run directly on the host (for example with `dotnet run --project TemperatureAlert/TemperatureAlert.csproj`) or from the published binary. Configure the interval, sysfs root, and database path with environment variables:

  ```sh
  TEMPERATURE_ALERT_INTERVAL_SECONDS=60 \
  TEMPERATURE_SYSFS_ROOT=/sys \
  TEMPERATURE_ALERT_DB_PATH=./data/temperature-alerts.db \
  dotnet run --project TemperatureAlert/TemperatureAlert.csproj
  ```

- Verification (2026-12-19, sensor names update): release build succeeded with warnings treated as errors; 124 tests passed with no skips; tests cover hwmon `name`/`tempN_label` and thermal `type` resolution, safe metadata fallbacks/root confinement, JSON `name` fields, SQLite name persistence plus earlier-schema migration, and process-level name persistence.
- Verification (2026-12-18, CLI-only update): release build succeeded with warnings treated as errors; 77 tests passed with no skips; process tests verified direct CLI execution, stream separation, SIGTERM/SIGINT shutdown, culture-independent JSON, startup failures, and SQLite persistence of alert and sensor rows.

## Links

- [Test plan](test-plan.md)
- Feature index: [docs/FEATURES.md](../../FEATURES.md)
- Decisions / lessons: none recorded yet.
