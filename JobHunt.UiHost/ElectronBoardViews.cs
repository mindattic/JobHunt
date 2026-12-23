using AutoWebNav;
using JobHunt.Contract;
using JobHunt.Core.Boards;
using JobHunt.Core.Session;

namespace JobHunt.UiHost;

/// <summary>
/// The board views as views Electron's main process owns: one per (applicant, board), each on a
/// persistent session partition of its own. Opening returns no automation surface yet — the CDP
/// surface over main's views is JH-T148 — so until then the hunt and auto sign-in wait.
/// </summary>
public sealed class ElectronBoardViews(MainRequests main, MainRequestOptions options) : IBoardViews
{
    private int? viewsUserId;
    private string? viewBoardId;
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
            await main.RequestAsync(JobHuntEventNames.BoardClose, new BoardCloseRequest(), options.BoardTimeout);
            viewsUserId = userId;
        }
        showing = false;
        CurrentUrl = null;
        viewBoardId = board.Id;
        if (userId is not { } id) return null;

        var opened = await main.RequestAsync(JobHuntEventNames.BoardOpen, new BoardOpenRequest(
            id, board.Id, board.HomeUrl, PageDeclutter.Script(board.HiddenClutter)),
            options.BoardTimeout);
        showing = true;
        CurrentUrl = opened?.Url ?? board.HomeUrl;
        return null;
    }

    public bool Navigate(string url)
    {
        if (!showing) return false;
        main.Send(JobHuntEventNames.BoardShow, new BoardShowRequest(url));
        CurrentUrl = url;
        return true;
    }

    /// <summary>Main says a view moved to another page; only the one being shown counts.</summary>
    public void Navigated(int userId, string boardId, string url)
    {
        if (showing && userId == viewsUserId && boardId == viewBoardId) CurrentUrl = url;
    }

    public Task<bool> HasCookieAsync(string url, string name) => Task.FromResult(false);
}
