---
name: System Temperature Alert - Test Plan
feature: System Temperature Alert
date: 2026-12-18
updated: 2026-12-18
---

# Test Plan: System Temperature Alert

## Stack

- **Unit tests:** xUnit + FluentAssertions.
- **Time control:** `TimeProvider` abstraction; tests use a fake provider (`Microsoft.Extensions.TimeProvider.Testing`, test-only dependency, confirmed 2026-12-18) to advance time deterministically.
- **Target framework:** `net11.0`.
- **Filesystem fixtures:** temp directories laid out like a sysfs tree, cleaned up per test; no dependence on the host's real `/sys`.
- **Process smoke tests:** invoke the published/built binary with a temp sysfs root and a 1-second interval to verify exit codes and stream separation. Docker checks are an explicit manual acceptance checklist.

## Test design seams

The implementation is expected to expose small units that are testable without the host:

- `SysfsTemperatureReader`: scans a configured root, parses millidegrees, returns the maximum reading and its sensor path.
- `TemperatureAlertFormatter`: turns a timestamp and reading into the exact compact JSON line.
- `AlertWriter` (stdout) / diagnostic writer (stderr): line writing and flushing.
- `AlertOptions` + config parser: env/default values and validation.
- `TemperatureAlertWorker` (background loop): startup validation order, scheduling, runtime failures, cancellation.

## Unit test suites

### 1. SysfsTemperatureReader

Cases:

1. Reads a thermal zone `class/thermal/thermal_zone0/temp` value `42500` as reading `42500` millidegrees / `42.5` °C with the full sensor path.
2. Reads hwmon `class/hwmon/hwmon0/temp1_input` similarly.
3. Reads multiple hwmon files (`temp1_input`, `temp2_input`) and thermal zones in the same scan.
4. Selects the maximum across thermal and hwmon sources; reports that source's path.
5. Tie-break: equal max millidegrees returns the lexicographically smaller ordinal path.
6. Ignores non-matching files (`temp1_max`, `temp1_label`, files without `temp`, directories without `temp`).
7. Accepts values with surrounding whitespace/newline (`" 42500\n"`).
8. Accepts negative values (e.g. `-5000` → `-5` °C) and zero.
9. Ignores malformed content: empty, whitespace-only, non-numeric (`abc`), floats (`42.5`), integer overflow.
10. Ignores unreadable/broken files (broken symlink, directory named `temp`) without failing the scan.
11. Ignores individual missing sensor directories and missing `class/thermal` or `class/hwmon` subtrees.
12. Returns "no reading" when root does not exist, contains no sensors, or only invalid sensors.
13. Does not traverse outside the configured root and returns absolute paths rooted under it.
14. Does not throw on unexpected I/O errors during enumeration (returns valid readings or "no reading" depending on what is accessible).

### 2. TemperatureAlertFormatter

Cases:

1. Exact output for fixed timestamp `2026-12-18T13:16:00.000Z`, `52125` millidegrees, path `/sys/class/hwmon/hwmon0/temp1_input` equals the schema line in the spec.
2. Numeric `temperatureC` equals millidegrees / 1000 for integer, fractional, zero, and negative values (assert parsed JSON number value, not trailing zeros).
3. Timestamp is formatted UTC with exactly 3 millisecond digits and `Z`, invariant culture.
4. Output is a single line with no newline characters inside the JSON and no BOM.
5. Culture independence: under a comma-decimal culture (e.g. `pt-BR`, `de-DE`), output still uses `.` and identical field structure.
6. Field names and order match the schema: `timestamp`, `type` (`"temperature_alert"`), `temperatureC`, `sensor`.
7. Sensor path containing characters needing JSON escaping (e.g. quotes/backslashes) produces valid JSON that parses back to the original path.
8. Two formatter invocations produce no shared mutable state.

### 3. AlertWriter

Cases:

1. Writes exactly one compact JSON line terminated by `\n` to the stdout writer.
2. Flushes the stdout writer after each line (verified with a tracking `TextWriter`).
3. Writes nothing to stderr on success.
4. Propagates/reports IO failures (e.g. writer throws) in a way the worker can log to stderr without crashing the loop.

### 4. Configuration parsing

Cases:

1. Defaults: interval `60` seconds and root `/sys`.
2. Valid overrides: `TEMPERATURE_ALERT_INTERVAL_SECONDS=5`, `TEMPERATURE_SYSFS_ROOT=/tmp/sys` are applied.
3. Invalid intervals rejected: empty, whitespace, `0`, `-1`, `1.5`, `abc`, integer overflow, and values above the system timer limit (`4,294,967` seconds).
4. Invalid roots rejected: empty/whitespace, relative path (`sys`, `./sys`), null.
5. Validation returns a clear error message containing the offending setting value/name; no host or file access is required for config validation itself.

### 5. Startup validation

Cases:

1. Valid sensor present → validation succeeds.
2. No readable sensors / missing root → validation fails with an error identifying the configured root.
3. Validation happens before any alert is emitted.

### 6. TemperatureAlertWorker loop (fake time)

Cases:

1. Immediate first alert after start using a valid sensor read; next alert only after advancing time by one interval.
2. Custom interval (e.g. 5s): advancing fake time by 5s triggers one alert per interval.
3. No alert emitted when cancelled before the first tick / before the next interval.
4. Monotonic scheduling: reading/re-emitting does not drift the schedule; ticks wait on timer.
5. Runtime sensor loss: tick logs an error to stderr, emits no stdout alert, does not throw; next tick after sensors return emits normally.
6. Invalid sensor mix at runtime: error only when no valid reading remains.
7. Slow tick (> interval): reads/writes never overlap; missed ticks are coalesced (no catch-up burst).
8. Alert write failure: error logged to stderr, loop continues and next tick still attempts emission.
9. Cancellation during wait: loop exits promptly with no further alerts and no exception escaping.
10. Cancellation observed during tick processing: no alert is started after cancellation.

### 7. Composition / lifecycle tests

Cases:

1. Program startup with valid temp sysfs root and 1s interval emits the schema alert to stdout, writes no errors to stderr, and exits 0 on SIGTERM.
2. Program startup with `TEMPERATURE_SYSFS_ROOT=/nonexistent` exits non-zero, stdout empty, stderr contains a clear error.
3. Program startup with invalid interval exits non-zero with stderr error and empty stdout.
4. Culture environment override (e.g. `LC_ALL=pt_BR.UTF-8` or `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT`) still yields valid period-decimal JSON.

These run as xUnit process-level tests against the built binary, or as the smoke subset of the manual checklist if process tests are too heavy for the default test command.

## Scenario traceability

| Spec scenario | Covered by |
|---|---|
| S1 Initial alert | Worker 1, Composition 1 |
| S2 Interval alerts | Worker 2, Worker 4 |
| S3 Highest sensor wins | Reader 1–4 |
| S4 Invalid sensors ignored | Reader 6–11 |
| S5 Tie-break | Reader 5 |
| S6 No sensors at startup | Startup 2, Composition 2 |
| S7 Invalid config at startup | Config 3–4, Composition 3 |
| S8 Runtime sensor loss | Worker 5–6 |
| S9 Culture independence | Formatter 5, Composition 4 |
| S10 Graceful shutdown | Worker 3, 9, 10, Composition 1 |
| S11 Docker run | Manual checklist D1–D4 |
| S12 Docker fail-fast | Manual checklist D5 |

## Manual Docker acceptance checklist

- **D1 Build:** `docker build` succeeds with the latest stable .NET SDK/runtime images; final image runs as non-root.
- **D2 Run:** with `/sys/class/thermal` and/or `/sys/class/hwmon` mounted read-only, `--read-only`, `--cap-drop=ALL`, `--security-opt=no-new-privileges`, the container logs the initial JSON alert to stdout and then one per minute (use interval override for faster verification).
- **D3 Schema:** `docker logs` lines parse as JSON with the exact spec fields and values that match a direct read of the winning sysfs file.
- **D4 Stop:** `docker stop` exits 0 within a few seconds and emits no alerts after shutdown begins.
- **D5 Fail fast:** running with `TEMPERATURE_SYSFS_ROOT=/nonexistent` exits non-zero with a clear stderr error and empty stdout.
- **D6 Isolation:** no network access is required; container works with `--network none`; no writable volumes are required.

## Definition of done

- All unit suites pass with `dotnet test`; no skipped tests without documented reason.
- Build has no warnings (treat warnings as errors in the project).
- Manual Docker checklist D1–D6 verified on a Linux host with temperature sensors.
- Spec open questions OQ-1..OQ-5 resolved and recorded in the spec (all resolved 2026-12-18).
