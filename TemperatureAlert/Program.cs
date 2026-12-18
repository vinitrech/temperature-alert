using System.Runtime.InteropServices;

namespace TemperatureAlert;

public static class Program
{
    public static async Task<int> Main()
    {
        AlertOptions options;
        var diagnostics = new DiagnosticWriter(Console.Error);

        try
        {
            options = AlertConfiguration.FromEnvironment();
        }
        catch (ConfigurationException exception)
        {
            diagnostics.WriteError(exception.Message);
            return 1;
        }

        using var shutdown = new CancellationTokenSource();
        using var sigterm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
        {
            context.Cancel = true;
            shutdown.Cancel();
        });

        ConsoleCancelEventHandler cancelHandler = (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            shutdown.Cancel();
        };
        Console.CancelKeyPress += cancelHandler;

        try
        {
            using var store = new SqliteAlertStore(options.DatabasePath);
            var worker = new TemperatureAlertWorker(
                options,
                new SysfsTemperatureReader(options.SysfsRoot),
                new AlertWriter(Console.Out),
                store,
                diagnostics,
                TimeProvider.System);

            await worker.RunAsync(shutdown.Token).ConfigureAwait(false);
            return 0;
        }
        catch (StartupValidationException exception)
        {
            diagnostics.WriteError(exception.Message);
            return 1;
        }
        catch (AlertStorageException exception)
        {
            diagnostics.WriteError(exception.Message);
            return 1;
        }
        finally
        {
            Console.CancelKeyPress -= cancelHandler;
        }
    }
}
