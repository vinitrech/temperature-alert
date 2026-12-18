namespace TemperatureAlert.Tests;

public sealed class SysfsTemperatureReaderTests
{
    [Fact]
    public void Read_SelectsHighestReadingAcrossThermalAndHwmonSources()
    {
        using var fixture = new TemporaryDirectory();
        fixture.CreateFile("sys/class/thermal/thermal_zone0/temp", "42500");
        fixture.CreateFile("sys/class/thermal/thermal_zone1/temp", "51000");
        var expectedSensor = fixture.CreateFile("sys/class/hwmon/hwmon0/temp1_input", "52125");
        fixture.CreateFile("sys/class/hwmon/hwmon0/temp2_input", "48000");

        var reading = CreateReader(fixture, "sys").Read();

        reading.Should().NotBeNull();
        reading.MillidegreesCelsius.Should().Be(52125);
        reading.SensorPath.Should().Be(expectedSensor);
    }

    [Fact]
    public void Read_UsesOrdinalPathToBreakHighestTemperatureTies()
    {
        using var fixture = new TemporaryDirectory();
        fixture.CreateFile("sys/class/hwmon/hwmon0/temp2_input", "50000");
        var expectedSensor = fixture.CreateFile("sys/class/hwmon/hwmon0/temp10_input", "50000");
        fixture.CreateFile("sys/class/thermal/thermal_zone0/temp", "50000");

        var reading = CreateReader(fixture, "sys").Read();

        reading.Should().NotBeNull();
        reading.SensorPath.Should().Be(expectedSensor);
    }

    [Fact]
    public void Read_IgnoresNonMatchingFilesAndDirectories()
    {
        using var fixture = new TemporaryDirectory();
        var expectedSensor = fixture.CreateFile("sys/class/hwmon/hwmon0/temp1_input", "41000");
        fixture.CreateFile("sys/class/hwmon/hwmon0/temp2_max", "99000");
        fixture.CreateFile("sys/class/hwmon/hwmon0/temp3_label", "99000");
        fixture.CreateFile("sys/class/hwmon/hwmon0/other", "99000");
        fixture.CreateDirectory("sys/class/hwmon/hwmon0/temp4_input");
        fixture.CreateDirectory("sys/class/thermal/not_a_zone");
        fixture.CreateFile("sys/class/thermal/not_a_zone/temp", "99000");

        var reading = CreateReader(fixture, "sys").Read();

        reading.Should().NotBeNull();
        reading.SensorPath.Should().Be(expectedSensor);
    }

    [Theory]
    [InlineData(" 42500\n", 42500)]
    [InlineData("-5000", -5000)]
    [InlineData("0", 0)]
    public void Read_ParsesTrimmedSignedIntegerValues(string contents, int expected)
    {
        using var fixture = new TemporaryDirectory();
        var sensor = fixture.CreateFile("sys/class/thermal/thermal_zone0/temp", contents);

        var reading = CreateReader(fixture, "sys").Read();

        reading.Should().NotBeNull();
        reading.MillidegreesCelsius.Should().Be(expected);
        reading.SensorPath.Should().Be(sensor);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \n")]
    [InlineData("abc")]
    [InlineData("42.5")]
    [InlineData("2147483648")]
    [InlineData("-2147483649")]
    public void Read_IgnoresMalformedValues(string contents)
    {
        using var fixture = new TemporaryDirectory();
        fixture.CreateFile("sys/class/thermal/thermal_zone0/temp", contents);

        var reading = CreateReader(fixture, "sys").Read();

        reading.Should().BeNull();
    }

    [Fact]
    public void Read_IgnoresBrokenLinksAndDirectoriesNamedAsSensorFiles()
    {
        using var fixture = new TemporaryDirectory();
        fixture.CreateDirectory("sys/class/thermal/thermal_zone0/temp");
        fixture.CreateDirectory("sys/class/hwmon/hwmon0");
        var brokenLink = Path.Combine(fixture.DirectoryPath, "sys/class/hwmon/hwmon0/temp1_input");
        File.CreateSymbolicLink(brokenLink, Path.Combine(fixture.DirectoryPath, "missing"));
        var expectedSensor = fixture.CreateFile("sys/class/hwmon/hwmon1/temp1_input", "37000");

        var reading = CreateReader(fixture, "sys").Read();

        reading.Should().NotBeNull();
        reading.SensorPath.Should().Be(expectedSensor);
    }

    [Fact]
    public void Read_ReturnsNoReadingForMissingOrEmptyRoot()
    {
        using var fixture = new TemporaryDirectory();
        fixture.CreateDirectory("empty");
        var missingReader = CreateReader(fixture, "missing");
        var emptyReader = CreateReader(fixture, "empty");

        missingReader.Read().Should().BeNull();
        emptyReader.Read().Should().BeNull();
    }

    [Fact]
    public void Read_DoesNotFollowDirectoryLinksOutsideTheConfiguredRoot()
    {
        using var fixture = new TemporaryDirectory();
        var outsideDevice = fixture.CreateDirectory("outside/hwmon0");
        File.WriteAllText(Path.Combine(outsideDevice, "temp1_input"), "99000");
        var hwmonClass = fixture.CreateDirectory("sys/class/hwmon");
        Directory.CreateSymbolicLink(Path.Combine(hwmonClass, "hwmon0"), outsideDevice);

        var reading = CreateReader(fixture, "sys").Read();

        reading.Should().BeNull();
    }

    [Fact]
    public void Read_DoesNotFollowSensorFileLinksOutsideTheConfiguredRoot()
    {
        using var fixture = new TemporaryDirectory();
        var outsideSensor = fixture.CreateFile("outside/temp1_input", "99000");
        var device = fixture.CreateDirectory("sys/class/hwmon/hwmon0");
        File.CreateSymbolicLink(Path.Combine(device, "temp1_input"), outsideSensor);

        var reading = CreateReader(fixture, "sys").Read();

        reading.Should().BeNull();
    }

    [Fact]
    public void Read_AllowsLinksWhoseTargetsRemainInsideTheConfiguredRoot()
    {
        using var fixture = new TemporaryDirectory();
        var targetFile = fixture.CreateFile("sys/devices/virtual/thermal/thermal_zone0/temp", "47000");
        var thermalClass = fixture.CreateDirectory("sys/class/thermal");
        var sensorLink = Path.Combine(thermalClass, "thermal_zone0");
        Directory.CreateSymbolicLink(sensorLink, Path.GetDirectoryName(targetFile)!);

        var reading = CreateReader(fixture, "sys").Read();

        reading.Should().NotBeNull();
        reading.MillidegreesCelsius.Should().Be(47000);
        reading.SensorPath.Should().Be(Path.Combine(sensorLink, "temp"));
    }

    private static SysfsTemperatureReader CreateReader(TemporaryDirectory fixture, string relativeRoot) =>
        new(Path.Combine(fixture.DirectoryPath, relativeRoot));
}
