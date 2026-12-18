namespace TemperatureAlert.Tests;

public sealed class AlertConfigurationTests
{
    [Fact]
    public void Parse_UsesDocumentedDefaultsWhenVariablesAreAbsent()
    {
        var options = AlertConfiguration.Parse(new Dictionary<string, string?>());

        options.IntervalSeconds.Should().Be(60);
        options.SysfsRoot.Should().Be("/sys");
        options.DatabasePath.Should().Be(Path.GetFullPath("data/temperature-alerts.db"));
    }

    [Fact]
    public void Parse_AppliesValidOverridesWithoutAccessingTheFilesystem()
    {
        var values = new Dictionary<string, string?>
        {
            [AlertConfiguration.IntervalVariable] = "5",
            [AlertConfiguration.SysfsRootVariable] = "/tmp/path-that-need-not-exist",
            [AlertConfiguration.DatabasePathVariable] = "/tmp/another-path/alerts.db"
        };

        var options = AlertConfiguration.Parse(values);

        options.IntervalSeconds.Should().Be(5);
        options.SysfsRoot.Should().Be("/tmp/path-that-need-not-exist");
        options.DatabasePath.Should().Be("/tmp/another-path/alerts.db");
    }

    [Fact]
    public void Parse_ResolvesRelativeDatabasePathsFromTheCurrentDirectory()
    {
        var values = new Dictionary<string, string?>
        {
            [AlertConfiguration.DatabasePathVariable] = "./custom/alerts.db"
        };

        var options = AlertConfiguration.Parse(values);

        options.DatabasePath.Should().Be(Path.GetFullPath("./custom/alerts.db"));
        Path.IsPathFullyQualified(options.DatabasePath).Should().BeTrue();
    }

    [Fact]
    public void Parse_AcceptsTheMaximumSystemTimerInterval()
    {
        var values = new Dictionary<string, string?>
        {
            [AlertConfiguration.IntervalVariable] = AlertConfiguration.MaximumIntervalSeconds.ToString()
        };

        var options = AlertConfiguration.Parse(values);

        options.IntervalSeconds.Should().Be(AlertConfiguration.MaximumIntervalSeconds);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("abc")]
    [InlineData("2147483647")]
    [InlineData("2147483648")]
    public void Parse_RejectsInvalidIntervals(string? value)
    {
        var values = new Dictionary<string, string?>
        {
            [AlertConfiguration.IntervalVariable] = value
        };

        var parse = () => AlertConfiguration.Parse(values);

        parse.Should().Throw<ConfigurationException>()
            .WithMessage($"*{AlertConfiguration.IntervalVariable}*positive integer*");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("sys")]
    [InlineData("./sys")]
    public void Parse_RejectsInvalidSysfsRoots(string? value)
    {
        var values = new Dictionary<string, string?>
        {
            [AlertConfiguration.SysfsRootVariable] = value
        };

        var parse = () => AlertConfiguration.Parse(values);

        parse.Should().Throw<ConfigurationException>()
            .WithMessage($"*{AlertConfiguration.SysfsRootVariable}*absolute*");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("bad\0path")]
    public void Parse_RejectsInvalidDatabasePaths(string? value)
    {
        var values = new Dictionary<string, string?>
        {
            [AlertConfiguration.DatabasePathVariable] = value
        };

        var parse = () => AlertConfiguration.Parse(values);

        parse.Should().Throw<ConfigurationException>()
            .WithMessage($"*{AlertConfiguration.DatabasePathVariable}*filesystem path*");
    }
}
