using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using AutoWebNav;
using AutoWebNav.WebView2;
using JobHunt.Core.Boards;
using JobHunt.Core.Boards.LinkedIn;
using JobHunt.Core.Data;
using JobHunt.Core.Hunting;
using JobHunt.Core.Profile;
using JobHunt.Core.Session;
using JobHunt.Core.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;

namespace JobHunt.App;

/// <summary>
/// Hosts the panel, the job-board pane and the native command bar. The panel talks to this window
/// over WebView2 postMessage: it sends <c>{ action, ... }</c>, this sends back <c>{ type, ... }</c>.
/// Everything shown is for the active applicant; switching applicants switches the profile, job
/// requirements, best fits, application log — and the board pane itself, since each applicant
/// has their own browser profile (and so their own LinkedIn session).
/// </summary>
public partial class MainWindow : Window
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    private readonly JobHuntPaths paths = App.Services.GetRequiredService<JobHuntPaths>();
    private readonly ProfileStore profiles = App.Services.GetRequiredService<ProfileStore>();
    private readonly SearchStore searches = App.Services.GetRequiredService<SearchStore>();
    private readonly SettingsStore settings = App.Services.GetRequiredService<SettingsStore>();
    private readonly BoardPasswords passwords = App.Services.GetRequiredService<BoardPasswords>();
    private readonly HuntRunner hunter = App.Services.GetRequiredService<HuntRunner>();
    private readonly JobBoardRegistry boardRegistry = App.Services.GetRequiredService<JobBoardRegistry>();
    private readonly JobHuntSession session = App.Services.GetRequiredService<JobHuntSession>();
    private readonly ILogger<MainWindow> log = App.Services.GetRequiredService<ILogger<MainWindow>>();

    /// <summary>Whichever board the pane on the right is currently showing for the active
    /// applicant. Switched by <see cref="ShowBoardForAsync"/>/<see cref="SwapBoardAsync"/> — never
    /// assigned directly elsewhere, so it always agrees with <see cref="boardSignIn"/>.</summary>
    private IJobBoard board = App.Services.GetRequiredService<JobBoardRegistry>().Get(LinkedInJobBoard.BoardId);
    private IBoardSignIn boardSignIn = App.Services.GetRequiredKeyedService<IBoardSignIn>(LinkedInJobBoard.BoardId);

    /// <summary>One board's WebView2 and its <see cref="IBrowserSurface"/> — created once per
    /// (applicant, board) and kept alive for as long as that applicant is active, so switching board
    /// tabs never loses a session. Only an applicant switch tears these down (a different person's
    /// browser profile entirely).</summary>
    private sealed class BoardPane
    {
        public required WebView2 View { get; init; }
        public required WebView2BrowserSurface Surface { get; init; }
    }

    /// <summary>Live Observation (AutoWebNav): a CDP port per browser process, registered with this
    /// PID in %LocalAppData%\MindAttic\AutoWebNav\instances, so awn-observe can attach to this
    /// running instance. tools/inspect-board.mjs still finds the preferred ports below.</summary>
    private readonly LiveObservation observation = new("JobHunt");

    /// <summary>Always-on Spectator Mode (AutoWebNav): every board pane is recorded for the whole
    /// session and saved to Downloads as JobHunt-session-&lt;timestamp&gt;.autowebnav-recording.json.
    /// Replaced the per-board Spectator Mode button.</summary>
    private readonly SessionRecording sessionRecording = new("JobHunt");

    /// <summary>Every board pane created for the CURRENT applicant, keyed by board id. Cleared and
    /// disposed whenever the applicant changes.</summary>
    private readonly Dictionary<string, BoardPane> panes = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The live job-board page for the active applicant, for the search and apply engines.
    /// Always <see cref="panes"/>[<see cref="JobHuntSession.ActiveBoardId"/>]'s own — never assigned except by
    /// <see cref="SwapBoardAsync"/>, so every other method can keep reading it as a plain field.</summary>
    private IBrowserSurface? boardSurface;
    private WebView2? boardView;
    private int? boardUserId;
    private int selectedCount;
    private CancellationTokenSource? huntCts;
    /// <summary>True from the moment a hunt is asked for (sign-in included) until it has fully ended —
    /// the lock that keeps a second hunt, an applicant switch, or an import from pulling the page
    /// out from under it.</summary>
    private bool Hunting => session.Hunting;

    private int? ActiveUserId => session.ActiveUserId;

    public MainWindow()
    {
        InitializeComponent();
        Title = observation.WindowTitle;
        Closed += (_, _) =>
        {
            sessionRecording.Dispose();   // final write of the session recording to Downloads
            observation.Dispose();        // leave the instance registry
        };
        session.Changed += OnSessionChangedAsync;
        session.Notice += (text, error) => ToastAsync(text, error);
        session.ApplicantShown += () => ShowBoardForAsync(ActiveUserId);
        ApplyDryRunBadge();
        UpdateBoardTabs();
        _ = InitializePanelAsync();
#if DEBUG
        KeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.F11) Panel.CoreWebView2?.OpenDevToolsWindow();
            if (e.Key == System.Windows.Input.Key.F10) boardView?.CoreWebView2?.OpenDevToolsWindow();
        };
#endif
    }

    // ── panes ──────────────────────────────────────────────────────────────────────────────────

    /// <summary>Preferred CDP ports, one per WebView2 browser process: each profile folder is its
    /// own process and only one process can hold a port. LiveObservation falls back to a free port
    /// if one is taken (a second applicant's board process, say) and registers the real one, so
    /// awn-observe always finds it; tools/inspect-board.mjs tries these first.</summary>
    private const int PanelDebugPort = 9366;
    private const int BoardDebugPort = 9367;

    private async Task InitializePanelAsync()
    {
        var env = await CoreWebView2Environment.CreateAsync(
            userDataFolder: paths.PanelProfileDirectory, options: observation.OptionsFor("panel", PanelDebugPort));
        await Panel.EnsureCoreWebView2Async(env);
        Panel.CoreWebView2.SetVirtualHostNameToFolderMapping(
            "jobhunt.local", Path.Combine(AppContext.BaseDirectory, "wwwroot"), CoreWebView2HostResourceAccessKind.Allow);
        Panel.CoreWebView2.WebMessageReceived += OnPanelMessage;
        Panel.CoreWebView2.Navigate("https://jobhunt.local/panel.html");
    }

    /// <summary>
    /// Shows the board pane for <paramref name="userId"/>. A WebView2's browser profile is fixed when
    /// it is created, so a different applicant means a new WebView2 over that applicant's own
    /// profile folder — never someone else's LinkedIn session.
    /// </summary>
    private async Task ShowBoardForAsync(int? userId, string? requestedBoardId = null)
    {
        // One switch at a time: tearing a WebView2 down while it is still initializing aborts it.
        await boardGate.WaitAsync();
        try
        {
            if (!await SwapBoardAsync(userId, requestedBoardId)) return;
        }
        finally
        {
            boardGate.Release();
        }
        // Outside the gate: a sign-in can take many seconds and must not hold up switching again.
        if (userId is { } signedInFor) await AutoSignInAsync(signedInFor);
    }

    private readonly SemaphoreSlim boardGate = new(1, 1);

    /// <summary>Shows the board pane; false when it was already showing that applicant and board.
    /// A null <paramref name="requestedBoardId"/> keeps whichever board is already active (used on
    /// an applicant switch, which doesn't change the board). A board already open for this
    /// applicant is just shown again — never recreated, so its sign-in session survives switching
    /// tabs. Only an applicant switch tears every pane
    /// down, since each one belongs to that applicant's own browser profile.</summary>
    private async Task<bool> SwapBoardAsync(int? userId, string? requestedBoardId = null)
    {
        var targetBoardId = requestedBoardId ?? session.ActiveBoardId;
        if (userId == boardUserId && targetBoardId == session.ActiveBoardId && (boardView != null || userId is null)) return false;

        if (userId != boardUserId)
        {
            foreach (var old in panes.Values)
            {
                BoardHost.Children.Remove(old.View);
                old.View.Dispose();
            }
            panes.Clear();
        }
        boardUserId = userId;
        session.SelectBoard(targetBoardId);
        board = boardRegistry.Get(session.ActiveBoardId);
        boardSignIn = App.Services.GetRequiredKeyedService<IBoardSignIn>(session.ActiveBoardId);
        boardView = null;
        boardSurface = null;
        UpdateBoardTabs();
        UpdateHuntButton();
        BoardPlaceholder.Visibility = userId is null ? Visibility.Visible : Visibility.Collapsed;
        if (userId is not { } id) return false;

        foreach (var other in panes.Values) other.View.Visibility = Visibility.Collapsed;

        if (panes.TryGetValue(session.ActiveBoardId, out var existing))
        {
            existing.View.Visibility = Visibility.Visible;
            boardView = existing.View;
            boardSurface = existing.Surface;
            UpdateUrlBar();
            UpdateHuntButton();
            return true;
        }

        var view = new WebView2();
        BoardHost.Children.Add(view);
        boardView = view;

        var folder = paths.BrowserProfileDirectory(id);
        Directory.CreateDirectory(folder);
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(userDataFolder: folder, options: observation.OptionsFor("board", BoardDebugPort));
            await view.EnsureCoreWebView2Async(env);
        }
        catch (Exception ex)
        {
            // Leave nothing half-made: the next switch to this board tries again from scratch.
            log.LogError(ex, "The {Board} pane failed to start for user {User}", board.DisplayName, id);
            BoardHost.Children.Remove(view);
            view.Dispose();
            boardView = null;
            UpdateHuntButton();
            await ToastAsync($"{board.DisplayName} couldn't start: {ex.Message}", error: true);
            return false;
        }

        // Popups would escape automation; keep every navigation in this pane.
        view.CoreWebView2.NewWindowRequested += (_, args) =>
        {
            args.Handled = true;
            view.CoreWebView2.Navigate(args.Uri);
        };
        // A native dialog would block the renderer and hang every script call behind it.
        view.CoreWebView2.ScriptDialogOpening += (_, args) =>
        {
            log.LogWarning("Board page raised a {Kind} dialog: {Message} — auto-accepting", args.Kind, args.Message);
            args.Accept();
        };

        var surface = new WebView2BrowserSurface(view.CoreWebView2,
            factor => Dispatcher.Invoke(() => view.ZoomFactor = factor));
        await surface.EnsureInstalledAsync();
        boardSurface = surface;

        // Hides the board's chat overlays and prompts on every page it loads.
        if (PageDeclutter.Script(board.HiddenClutter) is { Length: > 0 } declutter)
            await view.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(declutter);

        // Always-on session recording of this board pane (the surface above already installed the
        // toolkit the recorder needs).
        await sessionRecording.AttachAsync(session.ActiveBoardId, view.CoreWebView2, installToolkit: false);
        panes[session.ActiveBoardId] = new BoardPane { View = view, Surface = surface };

        // Tell the Applicant tab whether this pane is signed in, every time it lands on a page —
        // that's how a Google/Apple sign-in done by hand shows up as "Signed in". Also keeps the
        // address bar honest.
        view.CoreWebView2.NavigationCompleted += async (_, _) =>
        {
            if (ReferenceEquals(boardView, view)) UpdateUrlBar();
            await PushBoardStatusAsync(surface);
        };

        await surface.NavigateAsync(board.HomeUrl, CancellationToken.None);
        log.LogInformation("{Board} pane ready for user {User}", board.DisplayName, id);
        UpdateHuntButton();
        return true;
    }

    /// <summary>(Re)builds the tab strip from every registered board, highlighting the active one.
    /// Cheap to call on every switch — <see cref="JobBoardRegistry"/> is small and fixed.</summary>
    private void UpdateBoardTabs()
    {
        BoardTabs.Children.Clear();
        foreach (var b in boardRegistry.All)
        {
            var isActive = b.Id == session.ActiveBoardId;
            var tab = new System.Windows.Controls.Button
            {
                Content = b.DisplayName,
                Style = (Style)FindResource("MaButton"),
                Tag = b.Id,
                Margin = new Thickness(6, 6, 0, 6),
                FontWeight = isActive ? FontWeights.Bold : FontWeights.Normal,
            };
            if (isActive) tab.Background = (System.Windows.Media.Brush)FindResource("JobHuntBrand");
            tab.Click += async (_, _) =>
            {
                // Switching hides (collapses) the pane the hunt is driving and re-points board/boardSignIn.
                if (Hunting) { await ToastAsync($"The hunt is using the {board.DisplayName} pane. Stop it first.", error: true); return; }
                if (ActiveUserId is { } id) await ShowBoardForAsync(id, b.Id);
            };
            BoardTabs.Children.Add(tab);
        }
    }

    /// <summary>Rebinds the address bar to the active pane's <see cref="CoreWebView2"/> — a no-op
    /// (blank, disabled) while no board pane is showing. <see cref="AddressBar.Attach"/> is cheap to
    /// call repeatedly, so this stays the same two call sites the old plain-TextBox version used.</summary>
    private void UpdateUrlBar() => BoardAddressBar.Attach(boardView?.CoreWebView2);

    /// <summary>Signs the applicant in with their saved account when the pane is signed out and
    /// auto sign-in is on. Challenges (codes, CAPTCHAs) are always left to the person.</summary>
    private async Task AutoSignInAsync(int userId, bool force = false)
    {
        if (boardSurface is null || boardUserId != userId)
        {
            if (force) await ToastAsync($"{board.DisplayName} is still loading. Try again in a moment.", error: true);
            return;
        }
        var user = await profiles.LoadAsync(userId);
        var account = user?.BoardAccounts.FirstOrDefault(a => a.BoardId == board.Id);
        if (account is null || (!account.AutoSignIn && !force)) return;

        if (Hunting && !force) return;
        var surface = boardSurface;
        try { if (!force && await IsBoardSignedInAsync(surface)) return; }
        catch (Exception ex) when (!ReferenceEquals(surface, boardSurface)) { log.LogDebug(ex, "Pane replaced while checking sign-in"); return; }
        SignInResult result;
        try
        {
            result = await boardSignIn.EnsureSignedInAsync(
                surface, board.SignInUrl, account.SignInEmail, passwords.Get(userId, board.Id), CancellationToken.None);
        }
        catch (Exception ex) when (!ReferenceEquals(surface, boardSurface))
        {
            // The applicant was switched mid-sign-in and this pane is gone — nothing to report.
            log.LogDebug(ex, "Sign-in abandoned: the board pane was replaced");
            return;
        }
        if (result.Status != SignInStatus.AlreadySignedIn || force)
            await ToastAsync(result.Message, error: result.Status is SignInStatus.Failed or SignInStatus.NeedsYou);
    }

    // ── panel bridge ───────────────────────────────────────────────────────────────────────────

    private async void OnPanelMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        JsonNode? msg;
        try { msg = JsonNode.Parse(args.WebMessageAsJson); }
        catch (JsonException) { return; }
        var action = msg?["action"]?.GetValue<string>();

        try
        {
            switch (action)
            {
                case "ready":
                    // Also watches the settings: saves in MindAttic.Vault.Desktop reach the panel and the dry-run badge right away.
                    await session.StartAsync();
                    break;

                // applicants
                case "switchUser":
                    await session.SwitchUserAsync(msg!["id"]!.GetValue<int>());
                    break;
                case "saveProfile":
                    await session.SaveProfileAsync(WithoutNulls(msg!["profile"]!).Deserialize<UserProfile>(Json)
                        ?? throw new InvalidOperationException("The form sent no profile."));
                    break;
                case "deleteUser":
                    await DeleteUserAsync(msg!["id"]!.GetValue<int>());
                    break;
                case "restoreUser":
                    await session.RestoreUserAsync(msg!["id"]!.GetValue<int>());
                    break;
                case "saveBoardPassword":
                    await session.SaveBoardPasswordAsync(msg!["boardId"]!.GetValue<string>(), msg["password"]!.GetValue<string>());
                    break;
                case "forgetBoardPassword":
                    await session.ForgetBoardPasswordAsync(msg!["boardId"]!.GetValue<string>());
                    break;
                case "openSignIn":
                    if (Hunting) { await ToastAsync($"The hunt is using the {board.DisplayName} pane. Stop it first.", error: true); break; }
                    var openBoardId = msg!["boardId"]?.GetValue<string>() ?? board.Id;
                    if (ActiveUserId is { } openFor)
                    {
                        if (openBoardId != board.Id || boardView is null) await ShowBoardForAsync(openFor, openBoardId);
                        if (boardView?.CoreWebView2 is { } pane) pane.Navigate(board.SignInUrl);
                        else await ToastAsync($"{board.DisplayName} is still loading. Try again in a moment.", error: true);
                    }
                    break;
                case "signInNow":
                    if (Hunting) { await ToastAsync($"The hunt is using the {board.DisplayName} pane. Stop it first.", error: true); break; }
                    var signInBoardId = msg!["boardId"]?.GetValue<string>() ?? board.Id;
                    if (ActiveUserId is { } signInFor)
                    {
                        if (signInBoardId != board.Id || boardView is null) await ShowBoardForAsync(signInFor, signInBoardId);
                        await AutoSignInAsync(signInFor, force: true);
                    }
                    break;

                // job requirements
                case "saveAndHunt":
                    // One message, in order: the hunt must see the requirements just saved.
                    if (Hunting) break;
                    await SaveSearchAsync(msg!["search"]!, preview: false, quiet: true);
                    await StartHuntAsync();
                    break;
                case "stopHunt":
                    huntCts?.Cancel();
                    break;
                case "saveSearch":
                    await SaveSearchAsync(msg!["search"]!, preview: false);
                    break;
                case "previewSearch":
                    await SaveSearchAsync(msg!["search"]!, preview: true);
                    break;

                // best fits
                case "select":
                    // A selection made while another applicant was showing is not this applicant's.
                    await session.SelectAsync(msg!["userId"]?.GetValue<int>(),
                        msg["jobIds"]!.AsArray().Select(n => n!.GetValue<int>()).ToList());
                    break;
                case "openDocument":
                    OpenDocument(msg!["path"]!.GetValue<string>());
                    break;
                case "openPosting":
                    var url = msg!["url"]!.GetValue<string>();
                    // Only the board's own site opens in the (signed-in) board pane. Compare the
                    // parsed host: a prefix check would let "linkedin.com.evil.example" through.
                    if (!IsBoardUrl(url)) break;
                    if (Hunting) { await ToastAsync($"The hunt is using the {board.DisplayName} pane. Stop it first.", error: true); break; }
                    boardView?.CoreWebView2?.Navigate(url);
                    break;

                // settings
                case "openVault":
                    if (!MindAttic.Vault.Launch.VaultSettings.Open(JobHuntSettings.AppId))
                        await ToastAsync($"MindAttic Vault isn't installed; edit {settings.VaultFilePath} instead.", error: true);
                    break;
                case "exportProfile":
                    await ExportProfileAsync();
                    break;
                case "importProfile":
                    if (await session.BlockedByHuntAsync("Stop the hunt before importing.")) break;
                    await ImportProfileAsync();
                    break;
                case "exportBackup":
                    await ExportBackupAsync();
                    break;
                case "importBackup":
                    if (await session.BlockedByHuntAsync("Stop the hunt before importing a backup.")) break;
                    await ImportBackupAsync();
                    break;
            }
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Panel action {Action} failed", action);
            await ToastAsync($"That didn't work: {ex.Message}", error: true);
        }
    }

    /// <summary>
    /// Drops null-valued properties from a form's JSON. A cleared number box sends null, and a
    /// non-nullable property (a count, a weight) can't hold one — without it, the model's default
    /// applies instead of the save failing.
    /// </summary>
    private static JsonNode WithoutNulls(JsonNode node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Where(p => p.Value is null).Select(p => p.Key).ToList()) obj.Remove(key);
                foreach (var (_, value) in obj) WithoutNulls(value!);
                break;
            case JsonArray arr:
                foreach (var item in arr) if (item != null) WithoutNulls(item);
                break;
        }
        return node;
    }

    private bool IsBoardUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var target) && Uri.TryCreate(board.HomeUrl, UriKind.Absolute, out var home)
        && target.Scheme == home.Scheme && string.Equals(target.Host, home.Host, StringComparison.OrdinalIgnoreCase)
        && target.Port == home.Port;

    private Task PostAsync(object message)
    {
        Panel.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(message, Json));
        return Task.CompletedTask;
    }

    private Task ToastAsync(string text, bool error = false) => PostAsync(new { type = "toast", text, error });

    // ── session ────────────────────────────────────────────────────────────────────────────────

    /// <summary>Posts the part of the session that changed, as the panel expects it.</summary>
    private async Task OnSessionChangedAsync(SessionSlice slice)
    {
        if (!Dispatcher.CheckAccess())
        {
            await Dispatcher.InvokeAsync(() => OnSessionChangedAsync(slice)).Task.Unwrap();
            return;
        }
        var snap = session.Snapshot;
        switch (slice)
        {
            case SessionSlice.Users:
                await PostAsync(new { type = "users", activeId = snap.Users.ActiveId, users = snap.Users.Users, deleted = snap.Users.Deleted });
                break;
            case SessionSlice.Profile:
                await PostAsync(new { type = "profile", profile = snap.Profile.Profile, passwordSaved = snap.Profile.PasswordSaved, boards = snap.Profile.Boards });
                break;
            case SessionSlice.Boards:
                await PostAsync(new { type = "boardStatus", boardId = snap.Board.BoardId, signedIn = snap.Board.SignedIn });
                break;
            case SessionSlice.Search:
                await PostAsync(new { type = "search", search = snap.Search.Search, preview = snap.Search.Preview });
                break;
            case SessionSlice.Jobs:
                await PostAsync(new { type = "jobs", jobs = snap.Jobs.Jobs });
                break;
            case SessionSlice.Applications:
                await PostAsync(new { type = "applications", applications = snap.Applications.Applications });
                break;
            case SessionSlice.Settings:
                await PostAsync(new { type = "settings", settings = snap.Settings.Settings, providers = snap.Settings.Providers });
                break;
            case SessionSlice.Status:
                StatusText.Text = snap.Status.Text;
                SetSelectedCount(snap.Status.SelectedCount);
                ApplyDryRunBadge();
                break;
        }
    }

    private async Task PushBoardStatusAsync(IBrowserSurface surface)
    {
        if (!ReferenceEquals(surface, boardSurface) || Hunting) return;   // a replaced pane, or the hunt owns it
        bool signedIn;
        try { signedIn = await IsBoardSignedInAsync(surface); }
        catch (Exception ex) { log.LogDebug(ex, "Couldn't read the pane's sign-in state"); return; }
        await session.SetBoardSignedInAsync(signedIn);
    }

    /// <summary>
    /// Is the active pane signed in? First the site's own session cookie (true however the user
    /// signed in — Google, Apple, email), then the page itself. A cookie the site has since
    /// rejected is caught later anyway: the results page shows the sign-in wall and the hunt stops.
    /// </summary>
    private async Task<bool> IsBoardSignedInAsync(IBrowserSurface surface)
    {
        if (board.SessionCookieName is { } name && boardView?.CoreWebView2 is { } core)
        {
            var cookies = await core.CookieManager.GetCookiesAsync(board.HomeUrl);
            if (cookies.Any(c => c.Name == name && c.Value.Length > 0 && (c.IsSession || c.Expires > DateTime.Now)))
                return true;
        }
        return await boardSignIn.IsSignedInAsync(surface, CancellationToken.None);
    }

    private async Task DeleteUserAsync(int id)
    {
        if (await session.BlockedByHuntAsync("Stop the hunt before deleting an applicant.")) return;
        var user = await session.LoadUserAsync(id);
        if (user is null) return;
        var confirm = MessageBox.Show(this,
            $"Delete {user.DisplayName}?\n\nTheir profile, job requirements, jobs and application history are kept, hidden, and can be restored from Settings.",
            "Delete applicant", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);
        if (confirm != MessageBoxResult.OK) return;
        await session.DeleteUserAsync(id);
    }

    // ── job requirements ───────────────────────────────────────────────────────────────────────

    private Task SaveSearchAsync(JsonNode node, bool preview, bool quiet = false) =>
        session.SaveSearchAsync(
            WithoutNulls(node).Deserialize<SearchProfile>(Json) ?? throw new InvalidOperationException("The form sent no requirements."),
            preview, quiet,
            boardView?.CoreWebView2 is { } pane ? pane.Navigate : null);

    // ── import / export ────────────────────────────────────────────────────────────────────────

    private async Task ExportProfileAsync()
    {
        if (await session.ProfileFileNameAsync() is not { } fileName) return;
        var dialog = new SaveFileDialog
        {
            Title = "Export this applicant",
            FileName = fileName,
            Filter = $"JobHunt profile (*{ProfileTransfer.FileExtension})|*{ProfileTransfer.FileExtension}|JSON (*.json)|*.json",
        };
        if (dialog.ShowDialog(this) != true) return;
        await session.ExportProfileAsync(dialog.FileName);
    }

    private async Task ImportProfileAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import an applicant",
            Filter = $"JobHunt profile (*{ProfileTransfer.FileExtension};*.json)|*{ProfileTransfer.FileExtension};*.json",
        };
        if (dialog.ShowDialog(this) != true) return;
        await session.ImportProfileAsync(dialog.FileName);
    }

    private async Task ExportBackupAsync()
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export everything JobHunt holds",
            FileName = JobHuntSession.BackupFileName(DateTime.Now),
            Filter = $"JobHunt backup (*{DatabaseTransfer.FileExtension})|*{DatabaseTransfer.FileExtension}",
        };
        if (dialog.ShowDialog(this) != true) return;
        await session.ExportBackupAsync(dialog.FileName);
    }

    private async Task ImportBackupAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import a JobHunt backup",
            Filter = $"JobHunt backup (*{DatabaseTransfer.FileExtension};*.json)|*{DatabaseTransfer.FileExtension};*.json",
        };
        if (dialog.ShowDialog(this) != true) return;
        var json = await JobHuntSession.ReadBackupAsync(dialog.FileName);   // rejects a wrong file before asking anything
        var confirm = MessageBox.Show(this,
            "Importing replaces EVERYTHING in JobHunt (every applicant, their requirements, jobs and application history) with the contents of this backup.\n\n" +
            "Export a backup of what's here first if you might want it back.\n\nReplace everything?",
            "Import backup", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);
        if (confirm != MessageBoxResult.OK) return;
        await session.ImportBackupAsync(json, dialog.FileName);
    }

    // ── hunting ────────────────────────────────────────────────────────────────────────────────

    private void UpdateHuntButton()
    {
        HuntButton.Content = Hunting ? "_Stop hunt" : "_Hunt now";
        // Stop is only offered once there is a running hunt to stop (not during its sign-in).
        HuntButton.IsEnabled = Hunting ? huntCts != null : ActiveUserId != null && boardSurface != null;
    }

    private async void OnHuntClicked(object sender, RoutedEventArgs e)
    {
        if (huntCts is { } running) { running.Cancel(); HuntButton.IsEnabled = false; return; }
        await StartHuntAsync();
    }

    private async Task StartHuntAsync()
    {
        if (Hunting) return;
        if (ActiveUserId is not { } userId) { await ToastAsync("Add an applicant first.", error: true); return; }
        if (boardSurface is null) { await ToastAsync($"{board.DisplayName} is still loading. Try again in a moment.", error: true); return; }
        session.Hunting = true;   // taken before sign-in: that can take seconds, and nothing may start meanwhile
        UpdateHuntButton();
        try { await HuntAsync(userId, boardSurface); }
        catch (Exception ex)
        {
            log.LogError(ex, "Hunt failed");
            await ToastAsync($"The hunt stopped: {ex.Message}", error: true);
        }
        finally
        {
            session.Hunting = false;
            UpdateHuntButton();
            await PostAsync(new { type = "hunt", running = false });   // the panel can never be left locked
        }
    }

    private async Task HuntAsync(int userId, IBrowserSurface surface)
    {
        var user = await profiles.LoadAsync(userId) ?? throw new InvalidOperationException("That applicant no longer exists.");
        var search = await searches.GetOrCreatePrimaryAsync(user);
        if (search.SearchTerms.Count == 0)
        {
            await ToastAsync("Add at least one search keyword on the Job Requirements tab first.", error: true);
            return;
        }
        if (board is not ISearchableBoard searchable) return;

        // Signed in first: signed-out search results hide Easy Apply and ignore half the filters.
        // A session already in the pane (however it was made) is all that's needed; only without
        // one does JobHunt try the optional saved password.
        var signIn = new SignInResult(SignInStatus.AlreadySignedIn, "");
        if (!await IsBoardSignedInAsync(surface))
        {
            var account = user.BoardAccounts.FirstOrDefault(a => a.BoardId == board.Id);
            signIn = await boardSignIn.EnsureSignedInAsync(surface, board.SignInUrl, account?.SignInEmail, passwords.Get(userId, board.Id), CancellationToken.None);
        }
        if (signIn.Status is not (SignInStatus.AlreadySignedIn or SignInStatus.SignedIn))
        {
            log.LogWarning("Hunt for user {User} not started: {Board} sign-in {Status} ({Message})", userId, board.DisplayName, signIn.Status, signIn.Message);
            await ToastAsync(signIn.Status == SignInStatus.NoCredentials
                ? $"Sign in to {board.DisplayName} in the pane on the right (Google, Apple or email all work), then hunt again."
                : signIn.Message, error: true);
            return;
        }

        using var cts = new CancellationTokenSource();
        huntCts = cts;
        UpdateHuntButton();
        await PostAsync(new { type = "hunt", running = true, message = "Hunting…" });
        var lastPushedSeen = 0;
        var progress = new Progress<HuntProgress>(async p =>
        {
            await session.SetStatusAsync(p.Message);
            await PostAsync(new { type = "hunt", running = true, message = p.Message, p.Seen, p.New, p.Recommended });
            if (p.Seen - lastPushedSeen >= 5) { lastPushedSeen = p.Seen; await session.RefreshJobsAsync(); }
        });

        try
        {
            var pacer = new RandomPacer(() => (settings.Current.MinActionDelayMs, settings.Current.MaxActionDelayMs));
            var summary = await hunter.RunAsync(user, search, searchable, surface, pacer, progress, cts.Token);
            await session.RefreshJobsAsync();
            await session.RefreshSearchAsync();
            await session.SetStatusAsync(summary.Message);
            await PostAsync(new { type = "hunt", running = false, message = summary.Message, summary.Seen, summary.New, summary.Recommended,
                                  showBestFits = summary.Recommended > 0 });
            await ToastAsync(summary.Message, error: summary.Stop is HuntStop.Challenge or HuntStop.SignedOut or HuntStop.Unrecognized or HuntStop.Failed);
        }
        finally
        {
            if (ReferenceEquals(huntCts, cts)) huntCts = null;
            UpdateHuntButton();
        }
    }

    private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e) => huntCts?.Cancel();

    // ── command bar ────────────────────────────────────────────────────────────────────────────

    private void SetSelectedCount(int count)
    {
        selectedCount = count;
        // "_A" makes Alt+A an access key: Apply is reachable from anywhere without the mouse (2.1.1).
        ApplyButton.Content = $"_Apply ({count})";
        ApplyButton.IsEnabled = count > 0;
    }

    private void ApplyDryRunBadge() =>
        DryRunBadge.Visibility = settings.Current.DryRun ? Visibility.Visible : Visibility.Collapsed;

    private void OnApplyClicked(object sender, RoutedEventArgs e)
    {
        log.LogInformation("Apply clicked with {Count} selected (dry run {DryRun})", selectedCount, settings.Current.DryRun);
        MessageBox.Show(this,
            $"{selectedCount} job(s) are selected.\n\nThe Easy Apply engine is milestone 6 in docs/PLAN.md and isn't built yet — nothing was opened or sent.",
            "Apply", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    /// <summary>Opens a tailored document in Word (or whatever handles .docx) — only files inside
    /// JobHunt's own documents folder.</summary>
    private void OpenDocument(string path)
    {
        var full = Path.GetFullPath(path);
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(paths.DocumentsRoot)) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
            return;
        Process.Start(new ProcessStartInfo(full) { UseShellExecute = true });
    }
}
