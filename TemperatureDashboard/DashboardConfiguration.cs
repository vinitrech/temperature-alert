using System.Globalization;
using TemperatureAlert;

namespace TemperatureDashboard;

public static class DashboardConfiguration
{
    public const string SessionGapVariable = "TEMPERATURE_DASHBOARD_SESSION_GAP_SECONDS";

    public const int DefaultSessionGapSeconds = 300;
    public const int MaximumSessionGapSeconds = 4_294_967;

    public static DashboardOptions FromEnvironment()
    {
        var values = new Dictionary<string, string?>(StringComparer.Ordinal);
        AddIfPresent(values, AlertConfiguration.DatabasePathVariable);
        AddIfPresent(values, SessionGapVariable);

        if (!values.ContainsKey(AlertConfiguration.DatabasePathVariable))
        {
            values[AlertConfiguration.DatabasePathVariable] = ResolveDefaultDatabasePath(Environment.CurrentDirectory);
        }

        return Parse(values);
    }

    public static string ResolveDefaultDatabasePath(string currentDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currentDirectory);

        var candidates = new[]
        {
            Path.Combine(currentDirectory, "data", "temperature-alerts.db"),
            Path.Combine(currentDirectory, "TemperatureAlert", "data", "temperature-alerts.db"),
            Path.Combine(currentDirectory, "..", "TemperatureAlert", "data", "temperature-alerts.db")
        };

        foreach (var candidate in candidates)
        {
            var fullPath = Path.GetFullPath(candidate);
            if (File.Exists(fullPath))
            {
                return fullPath;
            }
        }

        return Path.GetFullPath(candidates[0]);
    }

    public static DashboardOptions Parse(IReadOnlyDictionary<string, string?> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        var databasePath = ParseDatabasePath(values);
        var sessionGapSeconds = ParseSessionGap(values);

        return new DashboardOptions(databasePath, TimeSpan.FromSeconds(sessionGapSeconds));
    }

    private static void AddIfPresent(IDictionary<string, string?> values, string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        if (value is not null)
        {
            values.Add(name, value);
        }
    }

    private static string ParseDatabasePath(IReadOnlyDictionary<string, string?> values)
    {
        var databaseValues = new Dictionary<string, string?>(StringComparer.Ordinal);
        if (values.TryGetValue(AlertConfiguration.DatabasePathVariable, out var value))
        {
            databaseValues.Add(AlertConfiguration.DatabasePathVariable, value);
        }

        return AlertConfiguration.Parse(databaseValues).DatabasePath;
    }

    private static int ParseSessionGap(IReadOnlyDictionary<string, string?> values)
    {
        if (!values.TryGetValue(SessionGapVariable, out var value))
        {
            return DefaultSessionGapSeconds;
        }

        if (int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var gap)
            && gap > 0
            && gap <= MaximumSessionGapSeconds)
        {
            return gap;
        }

        throw new ConfigurationException(
            $"Invalid {SessionGapVariable} value '{Display(value)}': expected a positive integer number of seconds " +
            $"no greater than {MaximumSessionGapSeconds}.");
    }

    private static string Display(string? value) => value ?? "<null>";
}
