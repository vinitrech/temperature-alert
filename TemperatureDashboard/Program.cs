using TemperatureAlert;
using TemperatureDashboard;
using TemperatureDashboard.Components;

DashboardOptions options;
try
{
    options = DashboardConfiguration.FromEnvironment();
}
catch (ConfigurationException exception)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}

var builder = WebApplication.CreateBuilder(args);
if (string.IsNullOrWhiteSpace(builder.Configuration["urls"])
    && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
    builder.WebHost.UseUrls("http://127.0.0.1:5080");
}

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddSingleton(options);
builder.Services.AddSingleton(new TemperatureDashboardStore(options.DatabasePath));
builder.Services.AddSingleton(new DashboardChangeMonitor(options.DatabasePath));
builder.Services.AddHostedService<DashboardLiveUpdateService>();

var app = builder.Build();

app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
return 0;
