namespace TemperatureDashboard;

public sealed class TemperatureSession
{
    public TemperatureSession(int number, IEnumerable<AlertRecord> alerts)
    {
        ArgumentNullException.ThrowIfNull(alerts);

        var ordered = alerts.ToArray();
        if (ordered.Length == 0)
        {
            throw new ArgumentException("At least one alert is required.", nameof(alerts));
        }

        Number = number;
        Alerts = Array.AsReadOnly(ordered);
        Start = ordered[0].Timestamp;
        End = ordered[^1].Timestamp;
        MinimumTemperatureC = ordered.Min(alert => alert.TemperatureC);
        MaximumTemperatureC = ordered.Max(alert => alert.TemperatureC);
        AverageTemperatureC = ordered.Average(alert => alert.TemperatureC);
        HighestAlert = FindHighest(ordered);
    }

    public int Number { get; }

    public DateTimeOffset Start { get; }

    public DateTimeOffset End { get; }

    public TimeSpan Duration => End - Start;

    public int AlertCount => Alerts.Count;

    public IReadOnlyList<AlertRecord> Alerts { get; }

    public AlertRecord HighestAlert { get; }

    public double MinimumTemperatureC { get; }

    public double MaximumTemperatureC { get; }

    public double AverageTemperatureC { get; }

    private static AlertRecord FindHighest(IReadOnlyList<AlertRecord> alerts)
    {
        var highest = alerts[0];
        for (var index = 1; index < alerts.Count; index++)
        {
            var candidate = alerts[index];
            if (candidate.TemperatureC > highest.TemperatureC
                || (candidate.TemperatureC == highest.TemperatureC && candidate.Id < highest.Id))
            {
                highest = candidate;
            }
        }

        return highest;
    }
}
