namespace TemperatureDashboard;

public sealed record DashboardOptions(string DatabasePath, TimeSpan SessionGap);
