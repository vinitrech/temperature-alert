namespace TemperatureDashboard;

public static class TemperatureSessionBuilder
{
    public static IReadOnlyList<TemperatureSession> Build(
        IEnumerable<AlertRecord> alerts,
        TimeSpan sessionGap)
    {
        ArgumentNullException.ThrowIfNull(alerts);
        if (sessionGap < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(sessionGap), "Session gap cannot be negative.");
        }

        var ordered = alerts
            .OrderBy(alert => alert.Timestamp)
            .ThenBy(alert => alert.Id)
            .ToArray();

        if (ordered.Length == 0)
        {
            return Array.Empty<TemperatureSession>();
        }

        var sessions = new List<TemperatureSession>();
        var current = new List<AlertRecord> { ordered[0] };
        var previousTimestamp = ordered[0].Timestamp;

        for (var index = 1; index < ordered.Length; index++)
        {
            var alert = ordered[index];
            if (alert.Timestamp - previousTimestamp > sessionGap)
            {
                sessions.Add(new TemperatureSession(sessions.Count + 1, current));
                current = [];
            }

            current.Add(alert);
            previousTimestamp = alert.Timestamp;
        }

        sessions.Add(new TemperatureSession(sessions.Count + 1, current));
        return sessions.AsReadOnly();
    }
}
