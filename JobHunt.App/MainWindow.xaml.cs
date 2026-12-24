using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using AutoWebNav.WebView2;
using JobHunt.Core.Boards;
using JobHunt.Core.Data;
using JobHunt.Core.Hunting;
using JobHunt.Core.Profile;
using JobHunt.Core.Session;
using JobHunt.Core.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;
using JobHunt.Core.Diagnostics;

namespace JobHunt.App;

/// <summary>
/// Hosts the panel, the job-board pane and the native command bar — layout and wiring only; what
/// they show and do is <see cref="JobHuntSession"/>'s. The panel talks to this window over WebView2
/// postMessage: it sends <c>{ action, ... }</c>, this sends back <c>{ type, ... }</c>. Everything
/// shown is for the active applicant; switching applicants switches the profile, job requirements,
/// best fits, application log — and the board pane itself, since each applicant has their own
/// browser profile (and so their own LinkedIn session).
/// </summary>
public partial class MainWindow : Window
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    private readonly JobHuntPaths paths = App.Services.GetRequiredService<JobHuntPaths>();
    private readonly JobBoardRegistry boardRegistry = App.Services.GetRequiredService<JobBoardRegistry>();
    private readonly JobHuntSession session = App.Services.GetRequiredService<JobHuntSession>();
    private readonly ILogger<MainWindow> log = App.Services.GetRequiredService<ILogger<MainWindow>>();
    private readonly WpfBoardViews boardViews;

    /// <summary>Live Observation (AutoWebNav): a CDP port per browser process, registered with this
    /// PID in %LocalAppData%\MindAttic\AutoWebNav\instances, so awn-observe can attach to this
    /// running instance. tools/inspect-board.mjs still finds the preferred ports.</summary>
    private readonly LiveObservation observation = new("JobHunt");

    /// <summary>Always-on Spectator Mode (AutoWebNav): every board pane is recorded for the whole
    /// session and saved to Downloads as JobHunt-session-&lt;timestamp&gt;.autowebnav-recording.json.
    /// Replaced the per-board Spectator Mode button.</summary>
    private readonly SessionRecording sessionRecording = new("JobHunt");

    public MainWindow()
    {
        InitializeComponent();
        Title = observation.WindowTitle;
        Closed += (_, _) =>
        {
            sessionRecording.Dispose();   // final write of the session recording to Downloads
            observation.Dispose();        // leave the instance registry
        };
        boardViews = new WpfBoardViews(BoardHost, BoardPlaceholder, BoardAddressBar, paths, observation, sessionRecording, App.Services.GetRequiredService<JobBoardRegistry>(), log);
        session.Attach(boardViews, new WpfShellActions(this));
        session.Changed += OnSessionChangedAsync;
        session.Notice += (text, error) => ToastAsync(text, error);
        ApplyStatus(session.Snapshot.Status with { DryRun = App.Services.GetRequiredService<SettingsStore>().Current.DryRun });
        UpdateBoardTabs();
        _ = InitializePanelAsync();
#if DEBUG
        KeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.F11) Panel.CoreWebView2?.OpenDevToolsWindow();
            if (e.Key == System.Windows.Input.Key.F10) boardViews.Current?.CoreWebView2?.OpenDevToolsWindow();
        };
#endif
    }

    // ── panes ──────────────────────────────────────────────────────────────────────────────────

    /// <summary>Preferred CDP port of the panel's browser process: each profile folder is its own
    /// process and only one process can hold a port (the board's is in <see cref="WpfBoardViews"/>).
    /// LiveObservation falls back to a free port if one is taken (a second applicant's board
    /// process, say) and registers the real one, so awn-observe always finds it;
    /// tools/inspect-board.mjs tries the preferred ones first.</summary>
    private const int PanelDebugPort = 9366;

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
            tab.Click += async (_, _) => await session.ShowBoardAsync(b.Id);
            BoardTabs.Children.Add(tab);
        }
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
                    await session.DeleteUserAsync(msg!["id"]!.GetValue<int>());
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
                    await session.OpenSignInAsync(msg!["boardId"]?.GetValue<string>());
                    break;
                case "signInNow":
                    await session.SignInNowAsync(msg!["boardId"]?.GetValue<string>());
                    break;

                // job requirements
                case "saveAndHunt":
                    await session.SaveAndHuntAsync(SearchFrom(msg!["search"]!));
                    break;
                case "stopHunt":
                    session.StopHunt();
                    break;
                case "saveSearch":
                    await session.SaveSearchAsync(SearchFrom(msg!["search"]!), preview: false);
                    break;
                case "previewSearch":
                    await session.SaveSearchAsync(SearchFrom(msg!["search"]!), preview: true);
                    break;

                // best fits
                case "select":
                    // A selection made while another applicant was showing is not this applicant's.
                    await session.SelectAsync(msg!["userId"]?.GetValue<int>(),
                        msg["jobIds"]!.AsArray().Select(n => n!.GetValue<int>()).ToList());
                    break;
                case "openDocument":
                    await session.OpenDocumentAsync(msg!["path"]!.GetValue<string>());
                    break;
                case "openPosting":
                    await session.OpenPostingAsync(msg!["url"]!.GetValue<string>());
                    break;

                // settings
                case "openVault":
                    await session.OpenVaultAsync();
                    break;
                case "exportProfile":
                    await session.ExportProfileAsync();
                    break;
                case "importProfile":
                    await session.ImportProfileAsync();
                    break;
                case "exportBackup":
                    await session.ExportBackupAsync();
                    break;
                case "importBackup":
                    await session.ImportBackupAsync();
                    break;
            }
        }
        catch (Exception ex)
        {
            log.LogError("Panel action {Action} failed: {Error}", action, LogSafe.Error(ex));
            await ToastAsync($"That didn't work: {ex.Message}", error: true);
        }
    }

    private static SearchProfile SearchFrom(JsonNode node) =>
        WithoutNulls(node).Deserialize<SearchProfile>(Json) ?? throw new InvalidOperationException("The form sent no requirements.");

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

    private Task PostAsync(object message)
    {
        Panel.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(message, Json));
        return Task.CompletedTask;
    }

    private Task ToastAsync(string text, bool error = false) => PostAsync(new { type = "toast", text, error });

    // ── session ────────────────────────────────────────────────────────────────────────────────

    /// <summary>Shows the part of the session that changed: posted to the panel as it expects it,
    /// or applied to the board tabs and the command bar.</summary>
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
                UpdateBoardTabs();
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
            case SessionSlice.Hunt:
                var h = snap.Hunt;
                await PostAsync(new { type = "hunt", running = h.Running, message = h.Message, seen = h.Seen, @new = h.New, recommended = h.Recommended, showBestFits = h.ShowBestFits });
                break;
            case SessionSlice.Status:
                ApplyStatus(snap.Status);
                break;
        }
    }

    // ── command bar ────────────────────────────────────────────────────────────────────────────

    private void ApplyStatus(StatusSnapshot status)
    {
        StatusText.Text = status.Text;
        // "_A" makes Alt+A an access key: Apply is reachable from anywhere without the mouse (2.1.1).
        ApplyButton.Content = $"_Apply ({status.SelectedCount})";
        ApplyButton.IsEnabled = status.SelectedCount > 0;
        DryRunBadge.Visibility = status.DryRun ? Visibility.Visible : Visibility.Collapsed;
        HuntButton.Content = status.Hunting ? "_Stop hunt" : "_Hunt now";
        // Stop is only offered once there is a running hunt to stop (not during its sign-in).
        HuntButton.IsEnabled = status.CanHunt;
    }

    private async void OnHuntClicked(object sender, RoutedEventArgs e) => await session.ToggleHuntAsync();

    private async void OnApplyClicked(object sender, RoutedEventArgs e) => await session.ApplyAsync();

    private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e) => session.StopHunt();
}
