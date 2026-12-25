using System.Text.Json.Serialization;
using MindAttic.Components.Electron.Host;

namespace JobHunt.UiHost;

/// <summary>
/// What the UiHost asks Electron's main process for, through <see cref="IElectronMain"/>. Main answers each
/// method in <c>createApp({ mainRequests })</c>; <c>src/JobHunt.Electron/src/main/requests.ts</c> has the
/// same shapes.
/// </summary>
public static class MainMethods
{
    public const string BoardOpen = "board.open";
    public const string BoardClose = "board.close";
    public const string BoardShow = "board.show";
    public const string BoardUrl = "board.url";
    public const string BoardHasCookie = "board.hasCookie";
    public const string ShellPickFile = "shell.pickFile";
    public const string ShellOpenExternal = "shell.openExternal";
    public const string ShellOpenPath = "shell.openPath";
    public const string ShellConfirm = "shell.confirm";
    public const string ShellInform = "shell.inform";

    /// <summary>A person may take as long as they like; a request to Main has to have a limit.</summary>
    private static readonly TimeSpan PersonTimeout = TimeSpan.FromDays(7);

    /// <summary>The methods that need longer than Main's usual 30 seconds.</summary>
    public static void SetTimeouts(IDictionary<string, TimeSpan> timeouts)
    {
        // board.open waits for the window to load and place the view: slow on a busy PC. Longer than main's own
        // limit (PLACE_TIMEOUT_MS in boards.ts), so main's reason is the one reported.
        timeouts[BoardOpen] = TimeSpan.FromMinutes(3);
        // Starting Word on a busy PC can take a while.
        timeouts[ShellOpenExternal] = TimeSpan.FromMinutes(2);
        timeouts[ShellOpenPath] = TimeSpan.FromMinutes(2);
        timeouts[ShellPickFile] = PersonTimeout;
        timeouts[ShellConfirm] = PersonTimeout;
        timeouts[ShellInform] = PersonTimeout;
    }

    /// <summary>
    /// Asks main and returns its answer, or null when it answered nothing. A failure is thrown as the
    /// <see cref="TimeoutException"/> or <see cref="InvalidOperationException"/> the session's actions report.
    /// </summary>
    public static async Task<MainAnswer?> AskAsync(
        this IElectronMain main, string method, object? parameters = null, CancellationToken cancellationToken = default)
    {
        try
        {
            return await main.RequestAsync<MainAnswer>(method, parameters, cancellationToken: cancellationToken);
        }
        catch (ElectronMainException ex) when (ex.Failure == ElectronMainFailure.Timeout)
        {
            throw new TimeoutException(ex.Message, ex);
        }
        catch (ElectronMainException ex)
        {
            throw new InvalidOperationException(ex.Message, ex);
        }
    }
}

public sealed record BoardOpenRequest(int UserId, string BoardId, string HomeUrl, string DeclutterScript);

public sealed record BoardShowRequest(string Url);

public sealed record BoardHasCookieRequest(string Url, string Name);

/// <param name="Mode"><c>open</c> or <c>save</c>.</param>
/// <param name="FileName">Save only: the name offered.</param>
public sealed record PickFileRequest(
    string Mode, string Title, FileFilter[] Filters,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? FileName = null);

public sealed record FileFilter(string Name, IReadOnlyList<string> Extensions);

public sealed record OpenExternalRequest(string Url);

public sealed record OpenPathRequest(string Path);

public sealed record ConfirmRequest(string Title, string Message);

public sealed record InformRequest(string Title, string Message);

/// <summary>Main's answer; each method fills its own fields and leaves the rest out.</summary>
/// <param name="Url">board.open and board.url: the page the view is on.</param>
/// <param name="Path">shell.pickFile: the file picked; left out when cancelled.</param>
/// <param name="Ok">shell.confirm: whether the person agreed. board.hasCookie: whether the view holds the cookie.</param>
/// <param name="TargetId">board.open: the view's DevTools target id, the only one to attach to.</param>
/// <param name="DebugPort">board.open and board.url: the DevTools port on 127.0.0.1; left out in a tour, which opens none.</param>
public sealed record MainAnswer(
    string? Url = null, string? Path = null, bool? Ok = null, string? TargetId = null, int? DebugPort = null);
