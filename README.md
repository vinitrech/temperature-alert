# Temperature Alert

A small personal .NET project for monitoring Linux system temperatures. It consists of:

- **TemperatureAlert** — a background CLI service that reads local Linux `sysfs` thermal/hwmon sensors, emits a JSON alert every minute to stdout, and persists alerts to SQLite.
- **TemperatureDashboard** — a read-only local Blazor Web App that groups persisted alerts into sessions and displays a live-updating timeline.
- **TemperatureAlert.Tests** — xUnit/FluentAssertions tests covering both projects.

> Personal pet project. Provided as-is, with no support, contribution process, or maintenance guarantees.

## Requirements

- Linux (temperature readings come from `/sys/class/thermal` and `/sys/class/hwmon`)
- .NET 11 SDK (target framework `net11.0`)

## Getting started

Build and run tests from the repository root:

```sh
dotnet build
dotnet test
```

### Run the alert service

```sh
dotnet run --project TemperatureAlert/TemperatureAlert.csproj
```

The first alert is emitted immediately, then one per configured interval. Alerts are written as one compact JSON object per line and stored in SQLite.

### Run the dashboard

Start the alert service first so the database exists, then:

```sh
dotnet run --project TemperatureDashboard/TemperatureDashboard.csproj
```

Open <http://127.0.0.1:5080>. The dashboard reads the SQLite database in read-only mode and refreshes automatically as new alerts arrive.

## Configuration

### TemperatureAlert

| Variable | Default | Description |
| --- | --- | --- |
| `TEMPERATURE_ALERT_INTERVAL_SECONDS` | `60` | Alert interval in seconds (`1`–`4,294,967`). |
| `TEMPERATURE_SYSFS_ROOT` | `/sys` | Absolute path to the sysfs root. |
| `TEMPERATURE_ALERT_DB_PATH` | `./data/temperature-alerts.db` | SQLite database path, resolved to an absolute path from the working directory. Parent directories are created at startup. |

### TemperatureDashboard

| Variable | Default | Description |
| --- | --- | --- |
| `TEMPERATURE_ALERT_DB_PATH` | Auto-detected | SQLite database path. When unset, checks `./data/temperature-alerts.db`, `./TemperatureAlert/data/temperature-alerts.db`, then `../TemperatureAlert/data/temperature-alerts.db`. |
| `TEMPERATURE_DASHBOARD_SESSION_GAP_SECONDS` | `300` | Gap threshold for grouping alerts into sessions. |
| `ASPNETCORE_URLS` | `http://127.0.0.1:5080` | Dashboard listen URL. |

Example alert:

```json
{"timestamp":"2026-12-18T13:16:00.000Z","type":"temperature_alert","temperatureC":52.125,"sensor":"/sys/class/hwmon/hwmon0/temp1_input","name":"coretemp: Package id 0","sensors":[{"sensor":"/sys/class/hwmon/hwmon0/temp1_input","name":"coretemp: Package id 0","temperatureC":52.125},{"sensor":"/sys/class/thermal/thermal_zone0/temp","name":"x86_pkg_temp","temperatureC":42.5}]}
```

## Project layout

```
TemperatureAlert/        Background service, sysfs reader, SQLite store
TemperatureDashboard/    Blazor Web App, session builder, timeline chart, live updates
TemperatureAlert.Tests/  Unit and process-level tests
docs/                    Feature specs and test plans
```

## Documentation

- [Feature index](docs/FEATURES.md)
- [System Temperature Alert spec](docs/features/system-temperature-alert/spec.md)
- [Temperature Dashboard spec](docs/features/temperature-dashboard/spec.md)
- [Lessons](docs/LESSONS.md)
