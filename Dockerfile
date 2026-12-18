FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY TemperatureAlert/TemperatureAlert.csproj TemperatureAlert/
RUN dotnet restore TemperatureAlert/TemperatureAlert.csproj

COPY TemperatureAlert/ TemperatureAlert/
RUN dotnet publish TemperatureAlert/TemperatureAlert.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish

FROM mcr.microsoft.com/dotnet/runtime:11.0 AS runtime
WORKDIR /app
COPY --from=build --chown=app:app /app/publish ./
RUN mkdir -p /app/data && chown app:app /app/data
VOLUME ["/app/data"]
USER app
ENV TEMPERATURE_ALERT_INTERVAL_SECONDS=60 \
    TEMPERATURE_SYSFS_ROOT=/sys \
    TEMPERATURE_ALERT_DB_PATH=/app/data/temperature-alerts.db
ENTRYPOINT ["dotnet", "TemperatureAlert.dll"]
