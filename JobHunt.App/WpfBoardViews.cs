using System.IO;
using System.Windows;
using System.Windows.Controls;
using AutoWebNav;
using AutoWebNav.WebView2;
using JobHunt.Core.Boards;
using JobHunt.Core.Data;
using JobHunt.Core.Session;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using MindAttic.Components.Wpf.Controls;
using JobHunt.Core.Diagnostics;

namespace JobHunt.App;

/// <summary>
/// The board views as WebView2 panes in <paramref name="host"/>: one per (applicant, board), each over
/// that applicant's own browser profile folder, recorded for the session and visible to Live
/// Observation. The address bar follows the pane being shown.
/// </summary>
internal sealed class WpfBoardViews(
    Grid host, UIElement placeholder, AddressBar addressBar, JobHuntPaths paths,
    LiveObservation observation, SessionRecording recording, JobBoardRegistry boards, ILogger log) : IBoardViews
{
    /// <summary>Preferred CDP port of the board browser process; see MainWindow.PanelDebugPort.</summary>
    private const int BoardDebugPort = 9367;

    private sealed class BoardPane
    {
        public required WebView2 View { get; init; }
        public required WebView2BrowserSurface Surface { get; init; }
    }

    /// <summary>Every pane created for the current applicant, keyed by board id.</summary>
    private readonly Dictionary<string, BoardPane> panes = new(StringComparer.OrdinalIgnoreCase);
    private int? paneUserId;

    /// <summary>The pane being shown, for the DevTools key.</summary>
    public WebView2? Current { get; private set; }

    public event Func<IBrowserSurface, Task>? PageLoaded;

    public string? CurrentUrl => Current?.CoreWebView2?.Source;

    public bool Navigate(string url)
    {
        if (Current?.CoreWebView2 is not { } core) return false;
        core.Navigate(url);
        return true;
    }

    public async Task<bool> HasCookieAsync(string url, string name)
    {
        if (Current?.CoreWebView2 is not { } core) return false;
        var cookies = await core.CookieManager.GetCookiesAsync(url);
        return cookies.Any(c => c.Name == name && c.Value.Length > 0 && (c.IsSession || c.Expires > DateTime.Now));
    }

    public async Task<IBrowserSurface?> ShowAsync(int? userId, IJobBoard board)
    {
        if (userId != paneUserId)
        {
            foreach (var old in panes.Values)
            {
                host.Children.Remove(old.View);
                old.View.Dispose();
            }
            panes.Clear();
            paneUserId = userId;
        }
        Current = null;
        addressBar.Attach(null);
        placeholder.Visibility = userId is null ? Visibility.Visible : Visibility.Collapsed;
        if (userId is not { } id) return null;

        foreach (var other in panes.Values) other.View.Visibility = Visibility.Collapsed;

        if (panes.TryGetValue(board.Id, out var existing))
        {
            existing.View.Visibility = Visibility.Visible;
            Current = existing.View;
            addressBar.Attach(Current.CoreWebView2);
            return existing.Surface;
        }

        var view = new WebView2();
        host.Children.Add(view);
        Current = view;

        var folder = paths.BrowserProfileDirectory(id);
        Directory.CreateDirectory(folder);
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(userDataFolder: folder, options: observation.OptionsFor("board", BoardDebugPort));
            await view.EnsureCoreWebView2Async(env);
        }
        catch
        {
            // Leave nothing half-made: the next switch to this board tries again from scratch.
            host.Children.Remove(view);
            view.Dispose();
            Current = null;
            throw;
        }

        // In a test run no real board site is opened, by a link or a redirect either.
        view.CoreWebView2.NavigationStarting += (_, args) => args.Cancel |= boards.Refusal(args.Uri) is not null;
        view.CoreWebView2.FrameNavigationStarting += (_, args) => args.Cancel |= boards.Refusal(args.Uri) is not null;
        // Popups would escape automation; keep every navigation in this pane.
        view.CoreWebView2.NewWindowRequested += (_, args) =>
        {
            args.Handled = true;
            view.CoreWebView2.Navigate(args.Uri);
        };
        // A native dialog would block the renderer and hang every script call behind it.
        view.CoreWebView2.ScriptDialogOpening += (_, args) =>
        {
            // The dialog's text is the page's, and may name the applicant.
            log.LogWarning("{Board} page raised a {Kind} dialog — auto-accepting", board.DisplayName, args.Kind);
            args.Accept();
        };

        var surface = new WebView2BrowserSurface(view.CoreWebView2,
            factor => view.Dispatcher.Invoke(() => view.ZoomFactor = factor));
        await surface.EnsureInstalledAsync();

        // Hides the board's chat overlays and prompts on every page it loads.
        if (PageDeclutter.Script(board.HiddenClutter) is { Length: > 0 } declutter)
            await view.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(declutter);

        // Always-on session recording of this pane (the surface above already installed the
        // toolkit the recorder needs).
        await recording.AttachAsync(board.Id, view.CoreWebView2, installToolkit: false);
        panes[board.Id] = new BoardPane { View = view, Surface = surface };

        // Every page the pane lands on: the session rechecks sign-in, and the address bar stays honest.
        view.CoreWebView2.NavigationCompleted += async (_, _) =>
        {
            if (ReferenceEquals(Current, view)) addressBar.Attach(view.CoreWebView2);
            if (PageLoaded is { } loaded) await loaded(surface);
        };
        if (ReferenceEquals(Current, view)) addressBar.Attach(view.CoreWebView2);

        await surface.NavigateAsync(board.HomeUrl, CancellationToken.None);
        log.LogInformation("{Board} pane ready for user {User}", board.DisplayName, id);
        return surface;
    }
}
