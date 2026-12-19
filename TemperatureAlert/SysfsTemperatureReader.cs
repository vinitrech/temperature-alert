using System.Globalization;

namespace TemperatureAlert;

public sealed class SysfsTemperatureReader : ITemperatureReader
{
    private readonly string _sysfsRoot;

    public SysfsTemperatureReader(string sysfsRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sysfsRoot);
        _sysfsRoot = Path.GetFullPath(sysfsRoot);
    }

    public TemperatureSnapshot? Read()
    {
        var readings = new List<TemperatureReading>();

        ScanThermalSensors(readings);
        ScanHwmonSensors(readings);

        return readings.Count == 0 ? null : new TemperatureSnapshot(readings);
    }

    private void ScanThermalSensors(List<TemperatureReading> readings)
    {
        var thermalPath = Path.Combine(_sysfsRoot, "class", "thermal");
        if (!TryResolveWithinRoot(thermalPath, out _))
        {
            return;
        }

        try
        {
            foreach (var zonePath in Directory.EnumerateDirectories(
                         thermalPath, "thermal_zone*", SearchOption.TopDirectoryOnly))
            {
                if (TryResolveWithinRoot(zonePath, out _))
                {
                    var sensorName = ReadSensorName(Path.Combine(zonePath, "type"));
                    ConsiderSensor(Path.Combine(zonePath, "temp"), sensorName, readings);
                }
            }
        }
        catch (Exception exception) when (IsFileSystemError(exception))
        {
            // A missing or inaccessible source must not hide readable sensors from the other source.
        }
    }

    private void ScanHwmonSensors(List<TemperatureReading> readings)
    {
        var hwmonPath = Path.Combine(_sysfsRoot, "class", "hwmon");
        if (!TryResolveWithinRoot(hwmonPath, out _))
        {
            return;
        }

        try
        {
            foreach (var devicePath in Directory.EnumerateDirectories(
                         hwmonPath, "hwmon*", SearchOption.TopDirectoryOnly))
            {
                if (!TryResolveWithinRoot(devicePath, out _))
                {
                    continue;
                }

                try
                {
                    var deviceName = ReadSensorName(Path.Combine(devicePath, "name"));
                    foreach (var sensorPath in Directory.EnumerateFiles(
                                 devicePath, "temp*_input", SearchOption.TopDirectoryOnly))
                    {
                        var labelPath = BuildLabelPath(devicePath, sensorPath);
                        var sensorName = ComposeSensorName(deviceName, ReadSensorName(labelPath));
                        ConsiderSensor(sensorPath, sensorName, readings);
                    }
                }
                catch (Exception exception) when (IsFileSystemError(exception))
                {
                    // Continue with other hwmon devices.
                }
            }
        }
        catch (Exception exception) when (IsFileSystemError(exception))
        {
            // Continue with any reading already found.
        }
    }

    private void ConsiderSensor(string sensorPath, string? sensorName, List<TemperatureReading> readings)
    {
        if (!TryResolveWithinRoot(sensorPath, out _))
        {
            return;
        }

        string content;
        try
        {
            content = File.ReadAllText(sensorPath);
        }
        catch (Exception exception) when (IsFileSystemError(exception))
        {
            return;
        }

        if (!int.TryParse(content.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var millidegrees))
        {
            return;
        }

        readings.Add(new TemperatureReading(millidegrees, Path.GetFullPath(sensorPath), sensorName));
    }

    private string? ReadSensorName(string path)
    {
        if (!TryResolveWithinRoot(path, out var resolvedPath))
        {
            return null;
        }

        try
        {
            var content = File.ReadAllText(resolvedPath).Trim();
            return content.Length == 0 ? null : content;
        }
        catch (Exception exception) when (IsFileSystemError(exception))
        {
            return null;
        }
    }

    private static string BuildLabelPath(string devicePath, string sensorPath)
    {
        const string inputSuffix = "_input";
        const string labelSuffix = "_label";
        var fileName = Path.GetFileName(sensorPath);
        var labelFileName = fileName.EndsWith(inputSuffix, StringComparison.Ordinal)
            ? fileName[..^inputSuffix.Length] + labelSuffix
            : $"{fileName}{labelSuffix}";

        return Path.Combine(devicePath, labelFileName);
    }

    private static string? ComposeSensorName(string? deviceName, string? label)
    {
        if (string.IsNullOrEmpty(deviceName))
        {
            return label;
        }

        if (string.IsNullOrEmpty(label))
        {
            return deviceName;
        }

        return $"{deviceName}: {label}";
    }

    private bool TryResolveWithinRoot(string path, out string resolvedPath)
    {
        resolvedPath = path;

        try
        {
            if (!IsWithinRoot(_sysfsRoot, path))
            {
                return false;
            }

            var resolvedRoot = new DirectoryInfo(_sysfsRoot).ResolveLinkTarget(returnFinalTarget: true)?.FullName
                ?? _sysfsRoot;
            var currentPath = resolvedRoot;
            var relativePath = Path.GetRelativePath(_sysfsRoot, path);

            if (relativePath == ".")
            {
                resolvedPath = currentPath;
                return true;
            }

            foreach (var component in relativePath.Split(
                         Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
            {
                currentPath = Path.Combine(currentPath, component);
                FileSystemInfo item = Directory.Exists(currentPath)
                    ? new DirectoryInfo(currentPath)
                    : new FileInfo(currentPath);

                if (item.LinkTarget is null)
                {
                    continue;
                }

                var linkTarget = item.ResolveLinkTarget(returnFinalTarget: true);
                if (linkTarget is null)
                {
                    return false;
                }

                currentPath = linkTarget.FullName;
                if (!IsWithinRoot(resolvedRoot, currentPath))
                {
                    return false;
                }
            }

            resolvedPath = currentPath;
            return IsWithinRoot(resolvedRoot, currentPath);
        }
        catch (Exception exception) when (IsFileSystemError(exception))
        {
            return false;
        }
    }

    private static bool IsWithinRoot(string root, string path)
    {
        var relativePath = Path.GetRelativePath(root, path);
        if (relativePath == ".")
        {
            return true;
        }

        return !Path.IsPathRooted(relativePath)
            && relativePath != ".."
            && !relativePath.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            && !relativePath.StartsWith($"..{Path.AltDirectorySeparatorChar}", StringComparison.Ordinal);
    }

    private static bool IsFileSystemError(Exception exception) =>
        exception is IOException
            or UnauthorizedAccessException
            or System.Security.SecurityException
            or ArgumentException
            or NotSupportedException;
}
