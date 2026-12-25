using JobHunt.Core.Diagnostics;
using JobHunt.Core.Session;
using MindAttic.Components.Electron.Host;

namespace JobHunt.UiHost;

/// <summary>
/// Each time Electron's main process connects, a restarted app's included: lists the app for Live Observation
/// and shows the active applicant's board, which main can host from then on.
/// </summary>
public sealed class MainConnection(
    IElectronMain main, ElectronBoardViews views, JobHuntSession session, ILogger<MainConnection> log) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        main.Connected += OnConnected;
        // Main can have connected before this service started.
        if (main.IsConnected) _ = ShowAsync();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        main.Connected -= OnConnected;
        return Task.CompletedTask;
    }

    private void OnConnected(object? sender, EventArgs e) => _ = ShowAsync();

    private async Task ShowAsync()
    {
        try
        {
            var answer = await main.AskAsync(MainMethods.BoardUrl);
            if (answer?.DebugPort is { } port) views.Observe(port);
        }
        catch (Exception ex)
        {
            log.LogWarning("Electron didn't say which DevTools port it has: {Error}", LogSafe.Error(ex));
        }
        try
        {
            await views.ReattachAsync();
            await session.ShowBoardsAsync();
        }
        catch (Exception ex)
        {
            log.LogWarning("The boards couldn't be shown: {Error}", LogSafe.Error(ex));
        }
    }
}
