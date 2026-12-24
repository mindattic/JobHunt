using AutoWebNav;
using JobHunt.Core.Boards;
using JobHunt.Core.Boards.LinkedIn;
using JobHunt.Core.Data;
using JobHunt.Core.Hunting;
using JobHunt.Core.Jobs;
using JobHunt.Core.Llm;
using JobHunt.Core.Profile;
using JobHunt.Core.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MindAttic.Export.Artifacts;
using JobHunt.Core.Diagnostics;

namespace JobHunt.Core.Session;

/// <summary>
/// What a JobHunt window shows and does, without the window: applicants, the active applicant's
/// profile, job requirements, best fits and application log, and the settings. Every change
/// replaces a part of <see cref="Snapshot"/> and raises <see cref="Changed"/> naming it; a front
/// door (the WPF window, the Electron UiHost) renders the part. Everything is for the active
/// applicant.
/// </summary>
public sealed class JobHuntSession(
    ProfileStore profiles,
    SearchStore searches,
    JobStore jobs,
    SettingsStore settings,
    ByokKeys keys,
    BoardPasswords passwords,
    DatabaseTransfer transfer,
    JobBoardRegistry boards,
    HuntRunner hunter,
    JobHuntPaths paths,
    IServiceProvider services,
    ILogger<JobHuntSession> log)
{
    private bool watchingSettings;
    private IBoardViews views = null!;
    private IShellActions shell = null!;

    /// <summary>The surface of the board view being shown for the active applicant; null while
    /// it is starting or none is shown. Only <see cref="SwapBoardAsync"/> assigns it.</summary>
    private IBrowserSurface? boardSurface;
    private int? boardUserId;
    private readonly SemaphoreSlim boardGate = new(1, 1);

    /// <summary>Held from reading or writing the stored selection until the snapshot shows it, so a
    /// refresh that read the old ticks never replaces newer ones.</summary>
    private readonly SemaphoreSlim jobsGate = new(1, 1);
    private CancellationTokenSource? huntCts;

    public JobHuntSnapshot Snapshot { get; private set; } = JobHuntSnapshot.Empty with { Board = new BoardStatusSnapshot(LinkedInJobBoard.BoardId, null) };

    /// <summary>A part of <see cref="Snapshot"/> was replaced. Handlers run in turn and are awaited,
    /// so a front door sees the parts in the order they changed. Raised off the caller's thread
    /// when the settings file changes outside JobHunt.</summary>
    public event Func<SessionSlice, Task>? Changed;

    /// <summary>A short message for the person (a toast); true when it reports a failure.</summary>
    public event Func<string, bool, Task>? Notice;

    public int? ActiveUserId => settings.Current.ActiveProfileId;

    /// <summary>True from the moment a hunt is asked for (sign-in included) until it has fully ended —
    /// the lock that keeps a second hunt, an applicant switch, or an import from pulling the page
    /// out from under it.</summary>
    public bool Hunting { get; private set; }

    public string ActiveBoardId { get; private set; } = LinkedInJobBoard.BoardId;

    public IJobBoard Board => boards.Get(ActiveBoardId);

    private IBoardSignIn BoardSignIn => services.GetRequiredKeyedService<IBoardSignIn>(ActiveBoardId);

    /// <summary>Connects the front door's board views and desktop actions. Call once, before <see cref="StartAsync"/>.</summary>
    public void Attach(IBoardViews boardViews, IShellActions shellActions)
    {
        views = boardViews;
        shell = shellActions;
        views.PageLoaded += PushBoardStatusAsync;
    }

    /// <summary>Loads the settings, makes sure the active applicant still exists, watches the
    /// settings for saves made in MindAttic Vault, and publishes everything.</summary>
    public async Task StartAsync()
    {
        await EnsureActiveUserIsValidAsync();
        if (!watchingSettings)
        {
            watchingSettings = true;
            settings.Changed += changed => { _ = RefreshSettingsAsync(); };
            settings.Watch();
        }
        await RefreshSettingsAsync();
        await RefreshAllAsync();
    }

    public Task NotifyAsync(string text, bool error = false) => Notice?.Invoke(text, error) ?? Task.CompletedTask;

    /// <summary>True, after telling the person <paramref name="message"/>, while a hunt is running.</summary>
    public async Task<bool> BlockedByHuntAsync(string message)
    {
        if (!Hunting) return false;
        await NotifyAsync(message, error: true);
        return true;
    }

    private async Task RaiseAsync(SessionSlice slice)
    {
        if (Changed is not { } handlers) return;
        foreach (var handler in handlers.GetInvocationList().Cast<Func<SessionSlice, Task>>())
            await handler(slice);
    }

    // ── board shown ─────────────────────────────────────────────────────────────────────────────

    private void SelectBoard(string boardId)
    {
        ActiveBoardId = boardId;
        Snapshot = Snapshot with { Board = new BoardStatusSnapshot(boardId, null) };
    }

    /// <summary>The command bar's state: the hunt button follows the hunt and the board view.</summary>
    private StatusSnapshot StatusWith(StatusSnapshot status) => status with
    {
        Hunting = Hunting,
        CanHunt = Hunting ? huntCts is { IsCancellationRequested: false } : ActiveUserId != null && boardSurface != null,
    };

    private Task RaiseStatusAsync()
    {
        Snapshot = Snapshot with { Status = StatusWith(Snapshot.Status) };
        return RaiseAsync(SessionSlice.Status);
    }

    private Task SetStatusAsync(string text)
    {
        Snapshot = Snapshot with { Status = StatusWith(Snapshot.Status with { Text = text }) };
        return RaiseAsync(SessionSlice.Status);
    }

    private Task SetHuntAsync(HuntSnapshot hunt)
    {
        Snapshot = Snapshot with { Hunt = hunt };
        return RaiseAsync(SessionSlice.Hunt);
    }

    // ── board views ─────────────────────────────────────────────────────────────────────────────

    private string HuntHoldsBoard => $"The hunt is using the {Board.DisplayName} pane. Stop it first.";

    /// <summary>Shows the active applicant's board view again — once the front door can host
    /// views (an Electron window that connected after the session started).</summary>
    public Task ShowBoardsAsync() => ShowBoardForAsync(ActiveUserId);

    /// <summary>Switches the board view to <paramref name="boardId"/> for the active applicant (a board tab).</summary>
    public async Task ShowBoardAsync(string boardId)
    {
        // Switching hides the view the hunt is driving.
        if (await BlockedByHuntAsync(HuntHoldsBoard)) return;
        if (ActiveUserId is { } id) await ShowBoardForAsync(id, boardId);
    }

    /// <summary>
    /// Shows the board view for <paramref name="userId"/>. A browser profile is fixed when its view
    /// is created, so a different applicant means new views over that applicant's own profile
    /// folder — never someone else's LinkedIn session.
    /// </summary>
    private async Task ShowBoardForAsync(int? userId, string? requestedBoardId = null)
    {
        // One switch at a time: tearing a view down while it is still starting aborts it.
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
        // The view's first page loaded before the session held its surface, and a view opened earlier
        // loads nothing now, so neither has reported the sign-in unless a page has loaded since.
        if (Snapshot.Board.SignedIn is null && boardSurface is { } shown) await PushBoardStatusAsync(shown);
    }

    /// <summary>Shows the board view; false when it was already showing that applicant and board,
    /// or none is shown. A null <paramref name="requestedBoardId"/> keeps the active board (an
    /// applicant switch doesn't change the board).</summary>
    private async Task<bool> SwapBoardAsync(int? userId, string? requestedBoardId = null)
    {
        var targetBoardId = requestedBoardId ?? ActiveBoardId;
        if (userId == boardUserId && targetBoardId == ActiveBoardId && (boardSurface != null || userId is null)) return false;

        boardUserId = userId;
        SelectBoard(targetBoardId);
        boardSurface = null;
        await RaiseAsync(SessionSlice.Boards);
        await RaiseStatusAsync();

        IBrowserSurface? surface;
        var refusal = userId is null ? null : boards.Refusal(Board.HomeUrl);
        try
        {
            // Refused: asking for no applicant's view ends the ones open, without opening any page.
            surface = await views.ShowAsync(refusal is null ? userId : null, Board);
        }
        catch (Exception ex)
        {
            log.LogError("The {Board} pane failed to start for user {User}: {Error}", Board.DisplayName, userId, LogSafe.Error(ex));
            await RaiseStatusAsync();
            await NotifyAsync($"{Board.DisplayName} couldn't start: {ex.Message}", error: true);
            return false;
        }
        boardSurface = surface;
        await RaiseStatusAsync();
        if (refusal is not null) await NotifyAsync(refusal, error: true);
        return surface is not null;
    }

    /// <summary>Signs the applicant in with their saved account when the view is signed out and
    /// auto sign-in is on. Challenges (codes, CAPTCHAs) are always left to the person.</summary>
    private async Task AutoSignInAsync(int userId, bool force = false)
    {
        if (boardSurface is null || boardUserId != userId)
        {
            if (force) await NotifyAsync($"{Board.DisplayName} is still loading. Try again in a moment.", error: true);
            return;
        }
        var user = await profiles.LoadAsync(userId);
        var account = user?.BoardAccounts.FirstOrDefault(a => a.BoardId == Board.Id);
        if (account is null || (!account.AutoSignIn && !force)) return;

        if (Hunting && !force) return;
        var surface = boardSurface;
        try { if (!force && await IsBoardSignedInAsync(surface)) return; }
        catch (Exception ex) when (!ReferenceEquals(surface, boardSurface)) { log.LogDebug("Pane replaced while checking sign-in: {Error}", LogSafe.Error(ex)); return; }
        SignInResult result;
        try
        {
            result = await BoardSignIn.EnsureSignedInAsync(
                surface, Board.SignInUrl, account.SignInEmail, passwords.Get(userId, Board.Id), CancellationToken.None);
        }
        catch (Exception ex) when (!ReferenceEquals(surface, boardSurface))
        {
            // The applicant was switched mid-sign-in and this view is gone — nothing to report.
            log.LogDebug("Sign-in abandoned: the board pane was replaced: {Error}", LogSafe.Error(ex));
            return;
        }
        if (result.Status is not (SignInStatus.AlreadySignedIn or SignInStatus.SignedIn))
            log.LogWarning("{Board} sign-in for user {User}: {Status}", Board.DisplayName, userId, result.Status);
        if (result.Status != SignInStatus.AlreadySignedIn || force)
            await NotifyAsync(result.Message, error: result.Status is SignInStatus.Failed or SignInStatus.NeedsYou);
    }

    /// <summary>
    /// Is the board view signed in? First the site's own session cookie (true however the user
    /// signed in — Google, Apple, email), then the page itself. A cookie the site has since
    /// rejected is caught later anyway: the results page shows the sign-in wall and the hunt stops.
    /// </summary>
    private async Task<bool> IsBoardSignedInAsync(IBrowserSurface surface)
    {
        if (Board.SessionCookieName is { } name && await views.HasCookieAsync(Board.HomeUrl, name)) return true;
        return await BoardSignIn.IsSignedInAsync(surface, CancellationToken.None);
    }

    /// <summary>Tells the Applicant tab whether the view is signed in, when it is shown and every time it
    /// lands on a page — that's how a Google/Apple sign-in done by hand shows up as "Signed in".</summary>
    private async Task PushBoardStatusAsync(IBrowserSurface surface)
    {
        if (!ReferenceEquals(surface, boardSurface) || Hunting) return;   // a replaced view, or the hunt owns it
        bool signedIn;
        try { signedIn = await IsBoardSignedInAsync(surface); }
        catch (Exception ex) { log.LogDebug("Couldn't read the pane's sign-in state: {Error}", LogSafe.Error(ex)); return; }
        if (!ReferenceEquals(surface, boardSurface)) return;   // replaced while it was being read
        Snapshot = Snapshot with { Board = new BoardStatusSnapshot(ActiveBoardId, signedIn) };
        await RaiseAsync(SessionSlice.Boards);
    }

    /// <summary>Opens <paramref name="boardId"/>'s sign-in page in its view, for the person to sign in by hand.</summary>
    public async Task OpenSignInAsync(string? boardId)
    {
        if (await BlockedByHuntAsync(HuntHoldsBoard)) return;
        boardId ??= Board.Id;
        if (ActiveUserId is not { } userId) return;
        if (boardId != Board.Id || boardSurface is null) await ShowBoardForAsync(userId, boardId);
        if (boards.Refusal(Board.SignInUrl) is { } refusal) { await NotifyAsync(refusal, error: true); return; }
        if (boardSurface is null || !views.Navigate(Board.SignInUrl))
            await NotifyAsync($"{Board.DisplayName} is still loading. Try again in a moment.", error: true);
    }

    /// <summary>Signs in to <paramref name="boardId"/> now with the saved account, auto sign-in or not.</summary>
    public async Task SignInNowAsync(string? boardId)
    {
        if (await BlockedByHuntAsync(HuntHoldsBoard)) return;
        boardId ??= Board.Id;
        if (ActiveUserId is not { } userId) return;
        if (boardId != Board.Id || boardSurface is null) await ShowBoardForAsync(userId, boardId);
        if (boards.Refusal(Board.SignInUrl) is { } refusal) { await NotifyAsync(refusal, error: true); return; }
        await AutoSignInAsync(userId, force: true);
    }

    /// <summary>Opens a posting in the (signed-in) board view — only the board's own site.</summary>
    public async Task OpenPostingAsync(string url)
    {
        if (!IsBoardUrl(url)) return;
        if (await BlockedByHuntAsync(HuntHoldsBoard)) return;
        if (boards.Refusal(url) is { } refusal) { await NotifyAsync(refusal, error: true); return; }
        views.Navigate(url);
    }

    // Compare the parsed host: a prefix check would let "linkedin.com.evil.example" through.
    private bool IsBoardUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var target) && Uri.TryCreate(Board.HomeUrl, UriKind.Absolute, out var home)
        && target.Scheme == home.Scheme && string.Equals(target.Host, home.Host, StringComparison.OrdinalIgnoreCase)
        && target.Port == home.Port;

    // ── hunting ─────────────────────────────────────────────────────────────────────────────────

    /// <summary>Saves the requirements, then hunts with them — in that order, so the hunt sees them.</summary>
    public async Task SaveAndHuntAsync(SearchProfile search)
    {
        if (Hunting) return;
        await SaveSearchAsync(search, preview: false, quiet: true);
        await StartHuntAsync();
    }

    /// <summary>Stops a running hunt; a hunt still signing in can't be stopped yet.</summary>
    public void StopHunt() => huntCts?.Cancel();

    /// <summary>The hunt button: stops a running hunt, otherwise starts one.</summary>
    public async Task ToggleHuntAsync()
    {
        if (huntCts is { } running)
        {
            running.Cancel();
            await RaiseStatusAsync();
            return;
        }
        await StartHuntAsync();
    }

    public async Task StartHuntAsync()
    {
        if (Hunting) return;
        if (ActiveUserId is not { } userId) { await NotifyAsync("Add an applicant first.", error: true); return; }
        if (boards.Refusal(Board.HomeUrl) is { } refusal) { await NotifyAsync(refusal, error: true); return; }
        if (boardSurface is null) { await NotifyAsync($"{Board.DisplayName} is still loading. Try again in a moment.", error: true); return; }
        Hunting = true;           // taken before sign-in: that can take seconds, and nothing may start meanwhile
        await RaiseStatusAsync();
        try { await HuntAsync(userId, boardSurface); }
        catch (Exception ex)
        {
            log.LogError("Hunt on {Board} failed for user {User}: {Error}", Board.DisplayName, userId, LogSafe.Error(ex));
            await NotifyAsync($"The hunt stopped: {ex.Message}", error: true);
        }
        finally
        {
            Hunting = false;
            await RaiseStatusAsync();
            await SetHuntAsync(new HuntSnapshot(false, null, null, null, null, false));   // the panel can never be left locked
        }
    }

    private async Task HuntAsync(int userId, IBrowserSurface surface)
    {
        var user = await profiles.LoadAsync(userId) ?? throw new InvalidOperationException("That applicant no longer exists.");
        var search = await searches.GetOrCreatePrimaryAsync(user);
        if (search.SearchTerms.Count == 0)
        {
            await NotifyAsync("Add at least one search keyword on the Job Requirements tab first.", error: true);
            return;
        }
        var board = Board;
        if (board is not ISearchableBoard searchable) return;

        // Signed in first: signed-out search results hide Easy Apply and ignore half the filters.
        // A session already in the view (however it was made) is all that's needed; only without
        // one does JobHunt try the optional saved password.
        var signIn = new SignInResult(SignInStatus.AlreadySignedIn, "");
        if (!await IsBoardSignedInAsync(surface))
        {
            var account = user.BoardAccounts.FirstOrDefault(a => a.BoardId == board.Id);
            signIn = await BoardSignIn.EnsureSignedInAsync(surface, board.SignInUrl, account?.SignInEmail, passwords.Get(userId, board.Id), CancellationToken.None);
        }
        if (signIn.Status is not (SignInStatus.AlreadySignedIn or SignInStatus.SignedIn))
        {
            log.LogWarning("Hunt for user {User} not started: {Board} sign-in {Status}", userId, board.DisplayName, signIn.Status);
            await NotifyAsync(signIn.Status == SignInStatus.NoCredentials
                ? $"Sign in to {board.DisplayName} in the pane on the right (Google, Apple or email all work), then hunt again."
                : signIn.Message, error: true);
            return;
        }

        using var cts = new CancellationTokenSource();
        huntCts = cts;
        await RaiseStatusAsync();
        await SetHuntAsync(new HuntSnapshot(true, "Hunting…", null, null, null, false));
        var lastPushedSeen = 0;
        var progress = new Progress<HuntProgress>(async p =>
        {
            await SetStatusAsync(p.Message);
            await SetHuntAsync(new HuntSnapshot(true, p.Message, p.Seen, p.New, p.Recommended, false));
            if (p.Seen - lastPushedSeen >= 5) { lastPushedSeen = p.Seen; await RefreshJobsAsync(); }
        });

        try
        {
            var pacer = new RandomPacer(() => (settings.Current.MinActionDelayMs, settings.Current.MaxActionDelayMs));
            var summary = await hunter.RunAsync(user, search, searchable, surface, pacer, progress, cts.Token);
            await RefreshJobsAsync();
            await RefreshSearchAsync();
            await SetStatusAsync(summary.Message);
            await SetHuntAsync(new HuntSnapshot(false, summary.Message, summary.Seen, summary.New, summary.Recommended, summary.Recommended > 0));
            await NotifyAsync(summary.Message, error: summary.Stop is HuntStop.Challenge or HuntStop.SignedOut or HuntStop.Unrecognized or HuntStop.Failed);
        }
        finally
        {
            if (ReferenceEquals(huntCts, cts)) huntCts = null;
            await RaiseStatusAsync();
        }
    }

    // ── applicants ──────────────────────────────────────────────────────────────────────────────

    /// <summary>Falls back to the first applicant when the saved active one is gone or deleted.</summary>
    private async Task EnsureActiveUserIsValidAsync()
    {
        var users = await profiles.ListAsync();
        if (ActiveUserId is { } id && users.Any(u => u.Id == id)) return;
        SetActiveUser(users.FirstOrDefault()?.Id);
    }

    private void SetActiveUser(int? id)
    {
        var s = settings.Current;
        if (s.ActiveProfileId == id) return;
        s.ActiveProfileId = id;
        settings.Save(s);
        log.LogInformation("Active applicant is now {User}", id?.ToString() ?? "none");
    }

    public async Task SwitchUserAsync(int id)
    {
        if (await BlockedByHuntAsync("Stop the hunt before switching applicants.")) { await RefreshUsersAsync(); return; }
        if ((await profiles.ListAsync()).All(u => u.Id != id)) return;
        SetActiveUser(id);
        await RefreshAllAsync();
    }

    public async Task SaveProfileAsync(UserProfile incoming)
    {
        var isNew = incoming.Id == 0;
        if (isNew && await BlockedByHuntAsync("Stop the hunt before adding an applicant.")) return;
        if (!isNew && incoming.Id != ActiveUserId)
        {
            // The form was for someone who is no longer the active applicant — don't save it onto them silently.
            await NotifyAsync("That form was for a different applicant. Nothing was saved; the current applicant is shown.", error: true);
            await RefreshProfileAsync();
            return;
        }
        var saved = await profiles.SaveAsync(incoming);
        if (isNew) log.LogInformation("Applicant {User} added", saved.Id);
        else log.LogInformation("Applicant {User} saved", saved.Id);
        if (isNew) SetActiveUser(saved.Id);
        await NotifyAsync(isNew ? $"Applicant {saved.DisplayName} added." : "Applicant saved.");
        if (isNew) await RefreshAllAsync();
        else
        {
            await RefreshUsersAsync();
            await RefreshProfileAsync();
        }
    }

    /// <summary>Hides an applicant (restorable from Settings), once the person confirms.</summary>
    public async Task DeleteUserAsync(int id)
    {
        if (await BlockedByHuntAsync("Stop the hunt before deleting an applicant.")) return;
        var user = await profiles.LoadAsync(id);
        if (user is null) return;
        if (!await shell.ConfirmAsync("Delete applicant",
                $"Delete {user.DisplayName}?\n\nTheir profile, job requirements, jobs and application history are kept, hidden, and can be restored from Settings."))
            return;
        await profiles.DeleteAsync(id);
        log.LogInformation("Applicant {User} deleted", id);
        if (ActiveUserId == id) SetActiveUser((await profiles.ListAsync()).FirstOrDefault()?.Id);
        await RefreshAllAsync();
        await NotifyAsync($"{user.DisplayName} deleted. Restore them from Settings if you need to.");
    }

    public async Task RestoreUserAsync(int id)
    {
        if (await BlockedByHuntAsync("Stop the hunt before restoring an applicant.")) return;
        await profiles.RestoreAsync(id);
        log.LogInformation("Applicant {User} restored", id);
        if (ActiveUserId is null) { SetActiveUser(id); await RefreshAllAsync(); }
        else await RefreshUsersAsync();
        await NotifyAsync("Applicant restored.");
    }

    public async Task SaveBoardPasswordAsync(string boardId, string password)
    {
        if (ActiveUserId is not { } id) throw new InvalidOperationException("Save the applicant before adding a password.");
        passwords.Set(id, boardId, password);
        log.LogInformation("Saved a {Board} password for user {User}", boardId, id);
        await RefreshProfileAsync();
        await NotifyAsync("Password saved, encrypted to your Windows account.");
    }

    public async Task ForgetBoardPasswordAsync(string boardId)
    {
        if (ActiveUserId is { } id)
        {
            passwords.Clear(id, boardId);
            log.LogInformation("Forgot the {Board} password for user {User}", boardId, id);
        }
        await RefreshProfileAsync();
        await NotifyAsync("Password forgotten.");
    }

    // ── job requirements ────────────────────────────────────────────────────────────────────────

    /// <summary>Saves the active applicant's requirements. With <paramref name="preview"/>, shows the
    /// first keyword's search in the board view.</summary>
    public async Task SaveSearchAsync(SearchProfile search, bool preview, bool quiet = false)
    {
        if (ActiveUserId is not { } userId) return;
        if (search.UserProfileId != 0 && search.UserProfileId != userId)
        {
            await NotifyAsync("That form was for a different applicant. Nothing was saved; the current requirements are shown.", error: true);
            await RefreshSearchAsync();
            return;
        }
        search.UserProfileId = userId;
        search.SearchTerms = search.SearchTerms.Select(t => t.Trim()).Where(t => t.Length > 0).Distinct().ToList();
        var saved = await searches.SaveAsync(search);
        log.LogInformation("Job requirements saved for user {User}: {Count} search terms", userId, saved.SearchTerms.Count);
        Snapshot = Snapshot with { Search = new SearchSnapshot(saved, PreviewUrls(saved)) };
        await RaiseAsync(SessionSlice.Search);

        if (preview && Hunting)
            await NotifyAsync($"Saved. The hunt is using the {Board.DisplayName} pane; preview it once the hunt stops.", error: true);
        else if (preview && boardSurface is null)
            await NotifyAsync($"{Board.DisplayName} is still loading. Try again in a moment.", error: true);
        else if (preview && saved.SearchTerms.Count > 0)
        {
            views.Navigate(Board.BuildSearchUrl(saved.SearchTerms[0], saved.Filters));
            await NotifyAsync($"Showing \"{saved.SearchTerms[0]}\" on {Board.DisplayName}.");
        }
        else if (!preview && !quiet) await NotifyAsync("Job requirements saved.");
    }

    /// <summary>The board search each keyword of <paramref name="search"/> runs; nothing is saved or shown.</summary>
    public List<SearchPreview> PreviewUrls(SearchProfile search) =>
        search.SearchTerms.Select(t => new SearchPreview(t, Board.BuildSearchUrl(t, search.Filters))).ToList();

    // ── best fits ───────────────────────────────────────────────────────────────────────────────

    /// <summary>Marks <paramref name="jobIds"/> as the jobs to apply to, and publishes the best fits
    /// with those ticks. A selection made while another applicant (<paramref name="madeFor"/>) was
    /// showing is ignored.</summary>
    public async Task SelectAsync(int? madeFor, IReadOnlyList<int> jobIds)
    {
        await jobsGate.WaitAsync();
        try
        {
            if (ActiveUserId is not { } userId) return;
            if (madeFor is { } other && other != userId) return;
            var selected = await jobs.SetSelectedAsync(userId, jobIds);
            log.LogInformation("User {User} has {Count} job(s) selected to apply to", userId, selected);
            var ticked = jobIds.ToHashSet();
            Snapshot = Snapshot with
            {
                Jobs = new JobsSnapshot(Snapshot.Jobs.Jobs.Select(j => j with { SelectedForApply = ticked.Contains(j.Id) }).ToList()),
                Status = Snapshot.Status with { SelectedCount = selected },
            };
        }
        finally { jobsGate.Release(); }
        await RaiseAsync(SessionSlice.Status);
        await RaiseAsync(SessionSlice.Jobs);
    }

    /// <summary>The Apply button. The Easy Apply engine isn't built yet: nothing is opened or sent.</summary>
    public Task ApplyAsync()
    {
        var count = Snapshot.Status.SelectedCount;
        log.LogInformation("Apply clicked with {Count} selected (dry run {DryRun})", count, settings.Current.DryRun);
        return shell.InformAsync("Apply",
            $"{count} job(s) are selected.\n\nThe Easy Apply engine is milestone 6 in docs/PLAN.md and isn't built yet — nothing was opened or sent.");
    }

    /// <summary>Opens a tailored document in Word (or whatever handles .docx) — only files inside
    /// JobHunt's own documents folder.</summary>
    public async Task OpenDocumentAsync(string path)
    {
        var full = Path.GetFullPath(path);
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(paths.DocumentsRoot)) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
            return;
        await shell.OpenPathAsync(full);
    }

    /// <summary>Saves the settings given (null keeps the current value) to MindAttic Vault's file and publishes them.</summary>
    public async Task SaveSettingsAsync(string? selectedLlmProvider, bool? dryRun, int? dailyApplyCap, bool? preflightQuestionScan)
    {
        if (selectedLlmProvider is not null && !LlmProviders.IsKnown(selectedLlmProvider))
            throw new ArgumentException($"JobHunt has no AI provider \"{selectedLlmProvider}\".", nameof(selectedLlmProvider));

        var s = settings.Load();   // from the file, so a save made in Vault a moment ago isn't undone
        try
        {
            s.SelectedLlmProvider = selectedLlmProvider ?? s.SelectedLlmProvider;
            s.DryRun = dryRun ?? s.DryRun;
            s.DailyApplyCap = Math.Clamp(dailyApplyCap ?? s.DailyApplyCap, 1, 200);
            s.PreflightQuestionScan = preflightQuestionScan ?? s.PreflightQuestionScan;
            settings.Save(s);
        }
        catch
        {
            settings.Load();   // Current must not keep a value that wasn't saved, least of all dry run off
            throw;
        }
        log.LogInformation("Settings saved: provider {Provider}, dry run {DryRun}, {Cap} real applications per day, question scan {Scan}",
            s.SelectedLlmProvider, s.DryRun, s.DailyApplyCap, s.PreflightQuestionScan);
        await RefreshSettingsAsync();
    }

    public async Task OpenVaultAsync()
    {
        if (!shell.OpenVault(JobHuntSettings.AppId))
            await NotifyAsync($"MindAttic Vault isn't installed; edit {settings.VaultFilePath} instead.", error: true);
    }

    // ── publishing ──────────────────────────────────────────────────────────────────────────────

    /// <summary>Republishes everything for the active applicant and shows their board views.</summary>
    public async Task RefreshAllAsync()
    {
        await RefreshUsersAsync();
        await RefreshProfileAsync();
        await RefreshSearchAsync();
        await RefreshJobsAsync();
        await RefreshApplicationsAsync();
        await ShowBoardForAsync(ActiveUserId);
    }

    public async Task RefreshUsersAsync()
    {
        var all = await profiles.ListAsync(includeDeleted: true);
        Snapshot = Snapshot with
        {
            Users = new UsersSnapshot(ActiveUserId, all.Where(u => !u.IsDeleted).ToList(), all.Where(u => u.IsDeleted).ToList()),
        };
        await RaiseAsync(SessionSlice.Users);
    }

    /// <summary>The profile, then the board's sign-in state.</summary>
    public async Task RefreshProfileAsync()
    {
        var user = ActiveUserId is { } id ? await profiles.LoadAsync(id) : null;
        Snapshot = Snapshot with
        {
            Profile = new ProfileSnapshot(
                user,
                user is null ? new Dictionary<string, bool>() : boards.All.ToDictionary(b => b.Id, b => passwords.Has(user.Id, b.Id)),
                boards.All.Select(b => new BoardInfo(b.Id, b.DisplayName, b.SignInUrl)).ToList()),
        };
        await RaiseAsync(SessionSlice.Profile);
        await RaiseAsync(SessionSlice.Boards);
    }

    public async Task RefreshSearchAsync()
    {
        var user = ActiveUserId is { } id ? await profiles.LoadAsync(id) : null;
        var search = user is null ? null : await searches.GetOrCreatePrimaryAsync(user);
        Snapshot = Snapshot with { Search = new SearchSnapshot(search, search is null ? null : PreviewUrls(search)) };
        await RaiseAsync(SessionSlice.Search);
    }

    /// <summary>The best fits, then the status line and selected count they imply.</summary>
    public async Task RefreshJobsAsync()
    {
        await jobsGate.WaitAsync();
        try
        {
            var recommended = ActiveUserId is { } id ? await jobs.RecommendationsAsync(id) : [];
            var status = ActiveUserId is null ? "Add an applicant to get started."
                : recommended.Count == 0 ? $"No best fits yet. Set your job requirements, and sign in to {Board.DisplayName} on the right."
                : $"{recommended.Count} best fits";
            Snapshot = Snapshot with
            {
                Jobs = new JobsSnapshot(recommended.Select(JobCard.From).ToList()),
                Status = StatusWith(Snapshot.Status with { Text = status, SelectedCount = recommended.Count(j => j.SelectedForApply) }),
            };
        }
        finally { jobsGate.Release(); }
        await RaiseAsync(SessionSlice.Status);
        await RaiseAsync(SessionSlice.Jobs);
    }

    public async Task RefreshApplicationsAsync()
    {
        var applications = ActiveUserId is { } id ? await jobs.ApplicationLogAsync(id) : [];
        Snapshot = Snapshot with { Applications = new ApplicationsSnapshot(applications.Select(ApplicationEntry.From).ToList()) };
        await RaiseAsync(SessionSlice.Applications);
    }

    public async Task RefreshSettingsAsync()
    {
        var s = settings.Current;
        Snapshot = Snapshot with
        {
            Settings = new SettingsSnapshot(
                new SettingsValues(s.SelectedLlmProvider, s.DryRun, s.DailyApplyCap, s.PreflightQuestionScan),
                LlmProviders.All.Select(p => new ProviderInfo(p.Id, p.DisplayName, keys.HasKey(p.Id))).ToList()),
            Status = StatusWith(Snapshot.Status with { DryRun = s.DryRun }),
        };
        await RaiseAsync(SessionSlice.Status);
        await RaiseAsync(SessionSlice.Settings);
    }

    // ── import / export ─────────────────────────────────────────────────────────────────────────

    // A chosen path is exact and the picker already confirmed any overwrite.
    private static readonly ArtifactOptions ChosenFile = new() { Existing = ExistingArtifact.Overwrite, SanitizeName = false };

    /// <summary>UTF-8 (no BOM), written atomically through MindAttic.Export.</summary>
    private static Task WriteChosenFileAsync(string path, string content) =>
        ArtifactWriter.WriteTextAsync(Path.GetDirectoryName(path)!, Path.GetFileName(path), content, ChosenFile);

    private static string Bare(string extension) => extension.TrimStart('.');

    public async Task ExportProfileAsync()
    {
        if (ActiveUserId is not { } id || await profiles.LoadAsync(id) is not { } p) return;
        var path = await shell.PickSaveFileAsync("Export this applicant",
            (p.FullName.Length > 0 ? p.FullName.Replace(' ', '-') : "applicant") + ProfileTransfer.FileExtension,
            [new FileType("JobHunt profile", Bare(ProfileTransfer.FileExtension)), new FileType("JSON", "json")]);
        if (path is null) return;
        await WriteChosenFileAsync(path, await profiles.ExportAsync(id));
        log.LogInformation("Profile of user {User} exported", id);
        await NotifyAsync($"Exported to {Path.GetFileName(path)}.");
    }

    public async Task ImportProfileAsync()
    {
        if (await BlockedByHuntAsync("Stop the hunt before importing.")) return;
        var path = await shell.PickOpenFileAsync("Import an applicant",
            [new FileType("JobHunt profile", Bare(ProfileTransfer.FileExtension), "json")]);
        if (path is null) return;
        var imported = await profiles.ImportAsync(await File.ReadAllTextAsync(path));
        log.LogInformation("Profile imported as user {User}", imported.Id);
        SetActiveUser(imported.Id);
        await RefreshAllAsync();
        await NotifyAsync($"Imported {imported.DisplayName} as a new applicant.");
    }

    public async Task ExportBackupAsync()
    {
        var path = await shell.PickSaveFileAsync("Export everything JobHunt holds",
            $"jobhunt-{DateTime.Now:yyyy-MM-dd}{DatabaseTransfer.FileExtension}",
            [new FileType("JobHunt backup", Bare(DatabaseTransfer.FileExtension))]);
        if (path is null) return;
        await WriteChosenFileAsync(path, await transfer.ExportAsync());
        log.LogInformation("Database exported");
        await NotifyAsync($"Exported to {Path.GetFileName(path)}.");
    }

    /// <summary>Replaces everything with a backup, once the person confirms.</summary>
    public async Task ImportBackupAsync()
    {
        if (await BlockedByHuntAsync("Stop the hunt before importing a backup.")) return;
        var path = await shell.PickOpenFileAsync("Import a JobHunt backup",
            [new FileType("JobHunt backup", Bare(DatabaseTransfer.FileExtension), "json")]);
        if (path is null) return;
        var json = await File.ReadAllTextAsync(path);
        DatabaseTransfer.Parse(json);   // reject a wrong file before asking anything
        if (!await shell.ConfirmAsync("Import backup",
                "Importing replaces EVERYTHING in JobHunt (every applicant, their requirements, jobs and application history) with the contents of this backup.\n\n" +
                "Export a backup of what's here first if you might want it back.\n\nReplace everything?"))
            return;

        await transfer.ImportAsync(json);
        settings.Load();
        log.LogInformation("Database imported");
        await RefreshSettingsAsync();
        await RefreshAllAsync();
        await NotifyAsync("Backup imported. Saved job-site passwords belong to the old applicants, so enter them again.");
    }
}
