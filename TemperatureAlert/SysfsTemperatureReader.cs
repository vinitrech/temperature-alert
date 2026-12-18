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

    public TemperatureReading? Read()
    {
        TemperatureReading? highestReading = null;

        ScanThermalSensors(ref highestReading);
        ScanHwmonSensors(ref highestReading);

        return highestReading;
    }

    private void ScanThermalSensors(ref TemperatureReading? highestReading)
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
                    ConsiderSensor(Path.Combine(zonePath, "temp"), ref highestReading);
                }
            }
        }
        catch (Exception exception) when (IsFileSystemError(exception))
        {
            // A missing or inaccessible source must not hide readable sensors from the other source.
        }
    }

    private void ScanHwmonSensors(ref TemperatureReading? highestReading)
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
                    foreach (var sensorPath in Directory.EnumerateFiles(
                                 devicePath, "temp*_input", SearchOption.TopDirectoryOnly))
                    {
                        ConsiderSensor(sensorPath, ref highestReading);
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

    private void ConsiderSensor(string sensorPath, ref TemperatureReading? highestReading)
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

        var reading = new TemperatureReading(millidegrees, Path.GetFullPath(sensorPath));
        if (highestReading is null
            || reading.MillidegreesCelsius > highestReading.MillidegreesCelsius
            || (reading.MillidegreesCelsius == highestReading.MillidegreesCelsius
                && string.CompareOrdinal(reading.SensorPath, highestReading.SensorPath) < 0))
        {
            highestReading = reading;
        }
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
