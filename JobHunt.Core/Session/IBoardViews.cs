using AutoWebNav;
using JobHunt.Core.Boards;

namespace JobHunt.Core.Session;

/// <summary>
/// The job-board views beside the panel: one browser view per (applicant, board), each over that
/// applicant's own browser profile, kept alive while the applicant stays active so switching boards
/// never loses a session. The WPF window implements it over WebView2; the Electron UiHost over
/// requests to Electron's main process.
/// </summary>
public interface IBoardViews
{
    /// <summary>Shows <paramref name="board"/>'s view for <paramref name="userId"/>, creating it and
    /// opening the board's home page the first time, and returns its surface. A different applicant
    /// than last time tears every view down first. A null <paramref name="userId"/> shows none and
    /// returns null. Throws when the view can't start; nothing half-made is kept.</summary>
    Task<IBrowserSurface?> ShowAsync(int? userId, IJobBoard board);

    /// <summary>The address of the view being shown; null when none is.</summary>
    string? CurrentUrl { get; }

    /// <summary>Opens <paramref name="url"/> in the view being shown; false when none is.</summary>
    bool Navigate(string url);

    /// <summary>True when the view being shown holds a live (unexpired) cookie named
    /// <paramref name="name"/> for <paramref name="url"/>.</summary>
    Task<bool> HasCookieAsync(string url, string name);

    /// <summary>A view finished loading a page.</summary>
    event Func<IBrowserSurface, Task>? PageLoaded;
}
