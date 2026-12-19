namespace TemperatureDashboard;

public sealed record TimelinePoint(AlertRecord Alert, double X, double Y);

public sealed record TimelineLayout(
    double MinimumScaleTemperatureC,
    double MaximumScaleTemperatureC,
    IReadOnlyList<TimelinePoint> Points);

public static class TimelineGeometry
{
    public const double Width = 900;
    public const double Height = 340;
    public const double MarginLeft = 64;
    public const double MarginRight = 24;
    public const double MarginTop = 20;
    public const double MarginBottom = 48;
    public const double PlotLeft = MarginLeft;
    public const double PlotTop = MarginTop;
    public const double PlotWidth = Width - MarginLeft - MarginRight;
    public const double PlotHeight = Height - MarginTop - MarginBottom;

    public static TimelineLayout Create(TemperatureSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        var minimum = session.MinimumTemperatureC;
        var maximum = session.MaximumTemperatureC;
        var scaleMinimum = minimum;
        var scaleMaximum = maximum;

        if (Math.Abs(maximum - minimum) < 0.000001)
        {
            scaleMinimum = minimum - 1;
            scaleMaximum = maximum + 1;
        }
        else
        {
            var padding = (maximum - minimum) * 0.1;
            scaleMinimum = minimum - padding;
            scaleMaximum = maximum + padding;
        }

        var duration = session.End - session.Start;
        var points = new List<TimelinePoint>(session.Alerts.Count);

        foreach (var alert in session.Alerts)
        {
            var x = PlotLeft + PlotWidth / 2;
            if (duration > TimeSpan.Zero && session.Alerts.Count > 1)
            {
                var progress = (alert.Timestamp - session.Start).TotalMilliseconds / duration.TotalMilliseconds;
                x = PlotLeft + progress * PlotWidth;
            }

            var y = PlotTop
                + (scaleMaximum - alert.TemperatureC) / (scaleMaximum - scaleMinimum) * PlotHeight;
            points.Add(new TimelinePoint(alert, x, y));
        }

        return new TimelineLayout(scaleMinimum, scaleMaximum, points.AsReadOnly());
    }
}
