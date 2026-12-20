using AutoWebNav;
using JobHunt.Core.Boards;
using JobHunt.Core.Data;
using JobHunt.Core.Session;

namespace JobHunt.UiHost;

/// <summary>
/// The board views as views Electron's main process owns: one per (applicant, board), each over that
/// applicant's own browser profile folder. Opening returns no automation surface yet — the CDP
/// surface over main's views is JH-T148 — so until then the hunt and auto sign-in wait.
/// </summary>
public sealed class ElectronBoardViews(MainRequests main, JobHuntPaths paths, MainRequestOptions options) : IBoardViews
{
    private sealed record BoardOpened(string? Url);

    private int? viewsUserId;
    private bool showing;

    public string? CurrentUrl { get; private set; }

#pragma warning disable CS0067 // raised once a surface exists (JH-T148)
    public event Func<IBrowserSurface, Task>? PageLoaded;
#pragma warning restore CS0067

    public async Task<IBrowserSurface?> ShowAsync(int? userId, IJobBoard board)
    {
        if (!main.Ready) return null;
        if (userId != viewsUserId)
        {
            await main.RequestAsync<object>("board.close", new { }, options.BoardTimeout);
            viewsUserId = userId;
        }
        showing = false;
        CurrentUrl = null;
        if (userId is not { } id) return null;

        var opened = await main.RequestAsync<BoardOpened>("board.open", new
        {
            userId = id,
            boardId = board.Id,
            homeUrl = board.HomeUrl,
            profileDirectory = paths.BrowserProfileDirectory(id),
            declutterScript = PageDeclutter.Script(board.HiddenClutter),
        }, options.BoardTimeout);
        showing = true;
        CurrentUrl = opened?.Url ?? board.HomeUrl;
        return null;
    }

    public bool Navigate(string url)
    {
        if (!showing) return false;
        main.Send("board.show", new { url });
        CurrentUrl = url;
        return true;
    }

    public Task<bool> HasCookieAsync(string url, string name) => Task.FromResult(false);
}
