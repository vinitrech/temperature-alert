using TemperatureAlert;
using TemperatureDashboard;

namespace TemperatureAlert.Tests;

public sealed class DashboardConfigurationTests
{
    [Fact]
    public void Parse_UsesDefaultDatabasePathAndSessionGap()
    {
        var options = DashboardConfiguration.Parse(new Dictionary<string, string?>());

        options.DatabasePath.Should().Be(Path.GetFullPath("./data/temperature-alerts.db"));
        options.SessionGap.Should().Be(TimeSpan.FromSeconds(300));
    }

    [Fact]
    public void ResolveDefaultDatabasePath_PrefersExistingCandidatesInOrder()
    {
        using var fixture = new TemporaryDirectory();
        var projectDirectory = fixture.CreateDirectory("repo/TemperatureDashboard");
        var alertServiceDatabase = fixture.CreateFile(
            "repo/TemperatureAlert/data/temperature-alerts.db",
            "fixture");

        var resolved = DashboardConfiguration.ResolveDefaultDatabasePath(projectDirectory);

        resolved.Should().Be(alertServiceDatabase);
    }

    [Fact]
    public void ResolveDefaultDatabasePath_PrefersCurrentProjectDataWhenPresent()
    {
        using var fixture = new TemporaryDirectory();
        var currentDirectory = fixture.CreateDirectory("repo/TemperatureDashboard");
        var localDatabase = fixture.CreateFile(
            "repo/TemperatureDashboard/data/temperature-alerts.db",
            "fixture");
        fixture.CreateFile("repo/TemperatureAlert/data/temperature-alerts.db", "fixture");

        var resolved = DashboardConfiguration.ResolveDefaultDatabasePath(currentDirectory);

        resolved.Should().Be(localDatabase);
    }

    [Fact]
    public void ResolveDefaultDatabasePath_FallsBackToLocalDataPathWhenNoneExist()
    {
        using var fixture = new TemporaryDirectory();
        var currentDirectory = fixture.CreateDirectory("repo/TemperatureDashboard");

        var resolved = DashboardConfiguration.ResolveDefaultDatabasePath(currentDirectory);

        resolved.Should().Be(Path.Combine(currentDirectory, "data", "temperature-alerts.db"));
    }

    [Fact]
    public void Parse_AppliesDatabasePathAndSessionGapOverrides()
    {
        var options = DashboardConfiguration.Parse(new Dictionary<string, string?>
        {
            [AlertConfiguration.DatabasePathVariable] = "/tmp/custom-alerts.db",
            [DashboardConfiguration.SessionGapVariable] = "45"
        });

        options.DatabasePath.Should().Be("/tmp/custom-alerts.db");
        options.SessionGap.Should().Be(TimeSpan.FromSeconds(45));
    }

    [Fact]
    public void Parse_ResolvesRelativeDatabasePathToAbsolutePath()
    {
        var options = DashboardConfiguration.Parse(new Dictionary<string, string?>
        {
            [AlertConfiguration.DatabasePathVariable] = "relative/data.db"
        });

        options.DatabasePath.Should().Be(Path.GetFullPath("relative/data.db"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Parse_RejectsInvalidDatabasePaths(string? value)
    {
        var parse = () => DashboardConfiguration.Parse(new Dictionary<string, string?>
        {
            [AlertConfiguration.DatabasePathVariable] = value
        });

        parse.Should().Throw<ConfigurationException>()
            .WithMessage($"Invalid {AlertConfiguration.DatabasePathVariable}*");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("abc")]
    [InlineData("4294968")]
    [InlineData("2147483648")]
    [InlineData(null)]
    public void Parse_RejectsInvalidSessionGaps(string? value)
    {
        var parse = () => DashboardConfiguration.Parse(new Dictionary<string, string?>
        {
            [DashboardConfiguration.SessionGapVariable] = value
        });

        parse.Should().Throw<ConfigurationException>()
            .WithMessage($"Invalid {DashboardConfiguration.SessionGapVariable}*");
    }
}
