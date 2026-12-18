namespace TemperatureAlert;

public sealed class TemperatureSnapshot
{
    public TemperatureSnapshot(IEnumerable<TemperatureReading> readings)
    {
        ArgumentNullException.ThrowIfNull(readings);

        var ordered = readings
            .OrderBy(reading => reading.SensorPath, StringComparer.Ordinal)
            .ToArray();

        if (ordered.Length == 0)
        {
            throw new ArgumentException("At least one temperature reading is required.", nameof(readings));
        }

        Readings = Array.AsReadOnly(ordered);
        Highest = FindHighest(ordered);
    }

    public IReadOnlyList<TemperatureReading> Readings { get; }

    public TemperatureReading Highest { get; }

    private static TemperatureReading FindHighest(IReadOnlyList<TemperatureReading> readings)
    {
        var highest = readings[0];
        for (var index = 1; index < readings.Count; index++)
        {
            var candidate = readings[index];
            if (candidate.MillidegreesCelsius > highest.MillidegreesCelsius
                || (candidate.MillidegreesCelsius == highest.MillidegreesCelsius
                    && string.CompareOrdinal(candidate.SensorPath, highest.SensorPath) < 0))
            {
                highest = candidate;
            }
        }

        return highest;
    }
}
