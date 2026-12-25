using System.Collections.Concurrent;
using AutoWebNav;
using JobHunt.Core.Boards;
using JobHunt.Core.Session;
using JobHunt.Core.Diagnostics;
using MindAttic.Components.Electron.Host;

namespace JobHunt.UiHost;

/// <summary>
/// The board views as views Electron's main process owns: one per (applicant, board), each on a
/// persistent session partition of its own. Main opens, moves and closes them; the pages are driven
/// over its DevTools port on 127.0.0.1.
/// <para>
/// Only the target id <c>board.open</c> answered with is ever attached to. Two applicants can have the same
/// board open, so looking a page up by its address, or settling for another one, could act in the
/// wrong person's account.
/// </para>
/// <para>
/// Every view is recorded for the session (<see cref="BoardSessionRecording"/>), and the app is listed for Live
/// Observation (<c>awn-observe status jobhunt</c>).
/// </para>
/// </summary>
public sealed class ElectronBoardViews(
    IElectronMain main, BoardSessionRecording recording, ILogger<ElectronBoardViews> log)
    : IBoardViews, IDisposable
{
    private static readonly TimeSpan AttachTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The current applicant's surfaces, by board id.</summary>
    private readonly ConcurrentDictionary<string, BoardSurface> surfaces = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim gate = new(1, 1);
    private int? viewsUserId;
    private IJobBoard? viewBoard;
    private volatile bool showing;
    private InstanceRegistry? registry;

    public string? CurrentUrl { get; private set; }

    public event Func<IBrowserSurface, Task>? PageLoaded;

    /// <summary>Lists the app for Live Observation once main has connected and said which DevTools port it has. Its window and the
    /// boards are pages on that one port: awn-observe takes the app's own as <c>panel</c>, a web page as <c>board</c>.</summary>
    public void Observe(int port)
    {
        try
        {
            registry ??= new InstanceRegistry("JobHunt");
            registry.Register("panel", port);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.LogWarning("JobHunt isn't listed for Live Observation: {Error}", LogSafe.Error(ex));
        }
    }

    public async Task<IBrowserSurface?> ShowAsync(int? userId, IJobBoard board)
    {
        if (!main.IsConnected) return null;
        await gate.WaitAsync();
        try
        {
            showing = false;
            CurrentUrl = null;
            if (userId != viewsUserId)
            {
                DetachAll();
                await main.AskAsync(MainMethods.BoardClose);
                viewsUserId = userId;
            }
            viewBoard = board;
            return userId is { } id ? await OpenAsync(id, board) : null;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Opens the view being shown again when its page has gone (it closed itself, or Electron
    /// restarted), so the surface the session already holds drives the new one.</summary>
    public async Task ReattachAsync()
    {
        await gate.WaitAsync();
        try
        {
            if (!showing || viewsUserId is not { } id || viewBoard is not { } board) return;
            if (!surfaces.TryGetValue(board.Id, out var surface) || surface.IsAttached) return;
            await OpenAsync(id, board);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Shows the view and returns its surface, attached; null in a tour, which has no DevTools port.</summary>
    private async Task<IBrowserSurface?> OpenAsync(int userId, IJobBoard board)
    {
        var opened = await main.AskAsync(MainMethods.BoardOpen, new BoardOpenRequest(
            userId, board.Id, board.HomeUrl, PageDeclutter.Script(board.HiddenClutter)));
        if (opened?.DebugPort is not { } port)
        {
            log.LogInformation("Electron opened no DevTools port, so {Board} is shown but not driven", board.DisplayName);
        }
        else
        {
            if (string.IsNullOrEmpty(opened.TargetId))
                throw new InvalidOperationException($"Electron didn't say which page is the {board.DisplayName} view.");
            if (!surfaces.TryGetValue(board.Id, out var surface)) surfaces[board.Id] = surface = new BoardSurface(board.DisplayName);
            await AttachAsync(surface, port, opened.TargetId, board);
        }
        CurrentUrl = opened?.Url ?? board.HomeUrl;
        showing = true;
        return surfaces.GetValueOrDefault(board.Id);
    }

    private async Task AttachAsync(BoardSurface surface, int port, string targetId, IJobBoard board)
    {
        if (surface.IsAttached && surface.TargetId == targetId) return;
        using var deadline = new CancellationTokenSource(AttachTimeout);
        CdpConnection? recorder = null;
        try
        {
            recorder = await recording.AttachAsync(port, targetId, board, deadline.Token);
            surface.Attach(targetId, await CdpBrowserSurface.ConnectAsync(port, targetId, installToolkit: false, ct: deadline.Token), recorder);
        }
        catch (Exception ex)
        {
            recorder?.Dispose();
            throw new InvalidOperationException(
                $"its view can't be driven over DevTools port 127.0.0.1:{port} ({ex.Message})", ex);
        }
        registry?.Register("board", port);
        log.LogInformation("Attached to the {Board} view", board.DisplayName);
    }

    public bool Navigate(string url)
    {
        if (!showing) return false;
        _ = SendShowAsync(url);
        CurrentUrl = url;
        return true;
    }

    /// <summary>Sends <c>board.show</c>; the caller doesn't wait for main's answer.</summary>
    private async Task SendShowAsync(string url)
    {
        try
        {
            await main.AskAsync(MainMethods.BoardShow, new BoardShowRequest(url));
        }
        catch (Exception ex)
        {
            log.LogWarning("The board view didn't move: {Error}", LogSafe.Error(ex));
        }
    }

    /// <summary>Main says a view moved to another page, or finished loading one; only the one being shown counts.</summary>
    public void Navigated(int userId, string boardId, string url, bool loaded)
    {
        if (!showing || userId != viewsUserId || boardId != viewBoard?.Id) return;
        CurrentUrl = url;
        if (loaded && surfaces.GetValueOrDefault(boardId) is { IsAttached: true } surface) _ = RaisePageLoadedAsync(surface);
    }

    private async Task RaisePageLoadedAsync(BoardSurface surface)
    {
        try
        {
            if (PageLoaded is { } handler) await handler(surface);
        }
        catch (Exception ex)
        {
            log.LogWarning("A {Board} page's load wasn't handled: {Error}", viewBoard?.DisplayName, LogSafe.Error(ex));
        }
    }

    public async Task<bool> HasCookieAsync(string url, string name)
    {
        if (!showing) return false;
        var reply = await main.AskAsync(MainMethods.BoardHasCookie, new BoardHasCookieRequest(url, name));
        return reply?.Ok == true;
    }

    private void DetachAll()
    {
        foreach (var surface in surfaces.Values) surface.Dispose();
        surfaces.Clear();
        registry?.Unregister("board");
    }

    /// <summary>Disconnects from the views, which are main's to close, and leaves the registry. The recording writes its
    /// last steps when the host disposes it, after this.</summary>
    public void Dispose()
    {
        DetachAll();
        registry?.Dispose();
    }

    /// <summary>
    /// One board view as the session holds it. The session keeps a surface for as long as the board is
    /// shown, while the page behind it can be replaced; only <see cref="Attach"/> changes which one it drives,
    /// and until then every call fails.
    /// </summary>
    private sealed class BoardSurface(string boardName) : IBrowserSurface, IDisposable
    {
        private volatile CdpBrowserSurface? page;
        private CdpConnection? recorder;

        public string? TargetId { get; private set; }

        public bool IsAttached => page is { Completion.IsCompleted: false };

        public void Attach(string targetId, CdpBrowserSurface attached, CdpConnection recording)
        {
            var (old, oldRecorder) = (page, recorder);
            TargetId = targetId;
            page = attached;
            recorder = recording;
            old?.Dispose();
            oldRecorder?.Dispose();
        }

        private CdpBrowserSurface Page => page ?? throw new InvalidOperationException($"The {boardName} view has closed.");

        public string CurrentUrl => Page.CurrentUrl;
        public Task NavigateAsync(string url, CancellationToken ct) => Page.NavigateAsync(url, ct);
        public Task<string> EvalAsync(string script, CancellationToken ct) => Page.EvalAsync(script, ct);
        public Task InjectFileAsync(string filePath, string elementJs, CancellationToken ct) => Page.InjectFileAsync(filePath, elementJs, ct);
        public Task ClickAtPointAsync(double x, double y, CancellationToken ct) => Page.ClickAtPointAsync(x, y, ct);
        public Task TypeTextAsync(string text, CancellationToken ct) => Page.TypeTextAsync(text, ct);
        public Task PressEnterAsync(CancellationToken ct) => Page.PressEnterAsync(ct);
        public Task<double> SetZoomAsync(double factor, CancellationToken ct) => Page.SetZoomAsync(factor, ct);

        public void Dispose()
        {
            page?.Dispose();
            page = null;
            recorder?.Dispose();
            recorder = null;
        }
    }
}
