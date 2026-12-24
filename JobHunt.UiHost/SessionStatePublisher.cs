using JobHunt.Contract;
using JobHunt.Core.Session;
using MindAttic.Components.Electron.Host;
using JobHunt.Core.Diagnostics;

namespace JobHunt.UiHost;

/// <summary>
/// Starts <see cref="JobHuntSession"/> with the Electron board views and shell, and publishes each part
/// of its snapshot as a state path (<c>jobhunt.users</c>, <c>jobhunt.profile</c>, ...) whenever it
/// changes; the session's notices become the event <c>jobhunt.toast</c>.
/// </summary>
public sealed class SessionStatePublisher(
    JobHuntSession session, ElectronBoardViews views, ElectronShellActions shell,
    IElectronState state, IElectronEvents events, ILogger<SessionStatePublisher> log) : IHostedService
{
    public const string Toast = JobHuntEventNames.Toast;

    public static string PathOf(SessionSlice slice) => slice switch
    {
        SessionSlice.Users => JobHuntStatePaths.Users,
        SessionSlice.Profile => JobHuntStatePaths.Profile,
        SessionSlice.Boards => JobHuntStatePaths.Boards,
        SessionSlice.Search => JobHuntStatePaths.Search,
        SessionSlice.Jobs => JobHuntStatePaths.Jobs,
        SessionSlice.Applications => JobHuntStatePaths.Applications,
        SessionSlice.Settings => JobHuntStatePaths.Settings,
        SessionSlice.Hunt => JobHuntStatePaths.Hunt,
        SessionSlice.Status => JobHuntStatePaths.Status,
        _ => throw new ArgumentOutOfRangeException(nameof(slice), slice, null),
    };

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        session.Attach(views, shell);
        session.Changed += slice =>
        {
            Publish(slice);
            return Task.CompletedTask;
        };
        session.Notice += (text, error) =>
        {
            events.Publish(Toast, new JobhuntToastEvent(text, error));
            return Task.CompletedTask;
        };
        foreach (var slice in Enum.GetValues<SessionSlice>()) Publish(slice);
        try { await session.StartAsync(); }
        catch (Exception ex) { log.LogError("The JobHunt session didn't start: {Error}", LogSafe.Error(ex)); }
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        session.StopHunt();
        return Task.CompletedTask;
    }

    private void Publish(SessionSlice slice)
    {
        var snap = session.Snapshot;
        var path = PathOf(slice);
        switch (slice)
        {
            case SessionSlice.Users: state.Set(path, snap.Users); break;
            case SessionSlice.Profile: state.Set(path, snap.Profile); break;
            case SessionSlice.Boards: state.Set(path, snap.Board); break;
            case SessionSlice.Search: state.Set(path, snap.Search); break;
            case SessionSlice.Jobs: state.Set(path, snap.Jobs); break;
            case SessionSlice.Applications: state.Set(path, snap.Applications); break;
            case SessionSlice.Settings: state.Set(path, snap.Settings); break;
            case SessionSlice.Hunt: state.Set(path, snap.Hunt); break;
            case SessionSlice.Status: state.Set(path, snap.Status); break;
        }
    }
}
