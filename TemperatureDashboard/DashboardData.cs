namespace TemperatureDashboard;

public sealed record DashboardData(
    IReadOnlyList<TemperatureSession> Sessions,
    bool DatabaseExists,
    string? ErrorMessage);
