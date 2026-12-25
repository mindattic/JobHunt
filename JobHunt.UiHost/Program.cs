using JobHunt.Contract;
using JobHunt.Core.Data;
using JobHunt.Core.Extensions;
using JobHunt.UiHost;
using MindAttic.Components.Electron.Host;
using MindAttic.Vault.Settings.Manifest;

var paths = new JobHuntPaths();

// Install step (headless, before Kestrel): import today's preferences from the database into Vault,
// write the settings manifest, exit.
if (args.Contains(SettingsManifestCommand.Switch, StringComparer.OrdinalIgnoreCase))
{
#pragma warning disable ASP0000 // no web host here: this exits before one is built
    var services = new ServiceCollection().AddLogging().AddJobHuntCore(paths).BuildServiceProvider();
#pragma warning restore ASP0000
    services.MigrateJobHuntDatabase();
    services.GetRequiredService<JobHunt.Core.Settings.SettingsStore>().Load();
    services.GetRequiredService<JobHunt.Core.Llm.ByokKeys>();
    return;
}

var builder = WebApplication.CreateBuilder(args);
builder.AddElectronHost(host =>
{
    host.AppName = "JobHunt";
    host.HostName = "JobHunt.UiHost";
    host.SingleInstance = true;
    host.LogComponent = "UiHost";
    MainMethods.SetTimeouts(host.Main.Timeouts);
});
builder.Services.AddJobHuntCore(paths);
builder.Services.AddSingleton<BoardSessionRecording>();
builder.Services.AddSingleton<ElectronBoardViews>();
builder.Services.AddSingleton<ElectronShellActions>();
builder.Services.AddHostedService<SessionStatePublisher>();
builder.Services.AddHostedService<MainConnection>();
builder.AddContract<IJobHuntMethods, JobHuntMethods>();

var app = builder.Build();
var migration = app.Services.MigrateJobHuntDatabase();
var log = app.Services.GetRequiredService<ILogger<Program>>();
if (migration.SetAsidePath is not null)
    log.LogWarning("The database couldn't be upgraded; a fresh one was started and the old file kept");
log.LogInformation("JobHunt.UiHost {Version} started; data in {DataRoot}", typeof(Program).Assembly.GetName().Version, paths.DataRoot);

app.MapElectronHost();
app.Run();
