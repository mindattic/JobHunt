using JobHunt.Core.Boards;
using JobHunt.Core.Boards.LinkedIn;
using JobHunt.Core.Data;
using JobHunt.Core.Hunting;
using JobHunt.Core.Jobs;
using JobHunt.Core.Llm;
using JobHunt.Core.Profile;
using JobHunt.Core.Settings;
using Microsoft.Extensions.Logging;
using MindAttic.Export.Artifacts;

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
    ILogger<JobHuntSession> log)
{
    private bool watchingSettings;

    public JobHuntSnapshot Snapshot { get; private set; } = JobHuntSnapshot.Empty with { Board = new BoardStatusSnapshot(LinkedInJobBoard.BoardId, null) };

    /// <summary>A part of <see cref="Snapshot"/> was replaced. Handlers run in turn and are awaited,
    /// so a front door sees the parts in the order they changed. Raised off the caller's thread
    /// when the settings file changes outside JobHunt.</summary>
    public event Func<SessionSlice, Task>? Changed;

    /// <summary>A short message for the person (a toast); true when it reports a failure.</summary>
    public event Func<string, bool, Task>? Notice;

    /// <summary>The active applicant changed or was reloaded: show their board views.</summary>
    public event Func<Task>? ApplicantShown;

    public int? ActiveUserId => settings.Current.ActiveProfileId;

    /// <summary>True while a hunt holds the board view (sign-in included). Set by the front door
    /// that runs the hunt.</summary>
    public bool Hunting { get; set; }

    public string ActiveBoardId { get; private set; } = LinkedInJobBoard.BoardId;

    public IJobBoard Board => boards.Get(ActiveBoardId);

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

    /// <summary>The board view now shows <paramref name="boardId"/>; its sign-in state is unknown
    /// until <see cref="SetBoardSignedInAsync"/>.</summary>
    public void SelectBoard(string boardId)
    {
        ActiveBoardId = boardId;
        Snapshot = Snapshot with { Board = new BoardStatusSnapshot(boardId, null) };
    }

    public Task SetBoardSignedInAsync(bool signedIn)
    {
        Snapshot = Snapshot with { Board = new BoardStatusSnapshot(ActiveBoardId, signedIn) };
        return RaiseAsync(SessionSlice.Boards);
    }

    public Task SetStatusAsync(string text)
    {
        Snapshot = Snapshot with { Status = Snapshot.Status with { Text = text } };
        return RaiseAsync(SessionSlice.Status);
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

    public Task<UserProfile?> LoadUserAsync(int id) => profiles.LoadAsync(id);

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

    /// <summary>Hides an applicant (restorable from Settings). The front door asks the person first.</summary>
    public async Task DeleteUserAsync(int id)
    {
        if (await BlockedByHuntAsync("Stop the hunt before deleting an applicant.")) return;
        var user = await profiles.LoadAsync(id);
        if (user is null) return;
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
    /// first keyword's search through <paramref name="showInBoard"/>, which is null while the board
    /// view is still loading.</summary>
    public async Task SaveSearchAsync(SearchProfile search, bool preview, bool quiet = false, Action<string>? showInBoard = null)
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
        log.LogInformation("Job requirements saved for user {User}: {Terms}", userId, string.Join(", ", saved.SearchTerms));
        Snapshot = Snapshot with { Search = new SearchSnapshot(saved, PreviewUrls(saved)) };
        await RaiseAsync(SessionSlice.Search);

        if (preview && Hunting)
            await NotifyAsync($"Saved. The hunt is using the {Board.DisplayName} pane; preview it once the hunt stops.", error: true);
        else if (preview && showInBoard is null)
            await NotifyAsync($"{Board.DisplayName} is still loading. Try again in a moment.", error: true);
        else if (preview && saved.SearchTerms.Count > 0)
        {
            showInBoard!(Board.BuildSearchUrl(saved.SearchTerms[0], saved.Filters));
            await NotifyAsync($"Showing \"{saved.SearchTerms[0]}\" on {Board.DisplayName}.");
        }
        else if (!preview && !quiet) await NotifyAsync("Job requirements saved.");
    }

    private List<SearchPreview> PreviewUrls(SearchProfile search) =>
        search.SearchTerms.Select(t => new SearchPreview(t, Board.BuildSearchUrl(t, search.Filters))).ToList();

    // ── best fits ───────────────────────────────────────────────────────────────────────────────

    /// <summary>Marks <paramref name="jobIds"/> as the jobs to apply to. A selection made while
    /// another applicant (<paramref name="madeFor"/>) was showing is ignored.</summary>
    public async Task SelectAsync(int? madeFor, IReadOnlyList<int> jobIds)
    {
        if (ActiveUserId is not { } userId) return;
        if (madeFor is { } other && other != userId) return;
        var selected = await jobs.SetSelectedAsync(userId, jobIds);
        log.LogInformation("User {User} has {Count} job(s) selected to apply to", userId, selected);
        Snapshot = Snapshot with { Status = Snapshot.Status with { SelectedCount = selected } };
        await RaiseAsync(SessionSlice.Status);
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
        if (ApplicantShown is { } shown) await shown();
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
        var recommended = ActiveUserId is { } id ? await jobs.RecommendationsAsync(id) : [];
        var status = ActiveUserId is null ? "Add an applicant to get started."
            : recommended.Count == 0 ? $"No best fits yet. Set your job requirements, and sign in to {Board.DisplayName} on the right."
            : $"{recommended.Count} best fits";
        Snapshot = Snapshot with
        {
            Jobs = new JobsSnapshot(recommended.Select(JobCard.From).ToList()),
            Status = Snapshot.Status with { Text = status, SelectedCount = recommended.Count(j => j.SelectedForApply) },
        };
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
            Status = Snapshot.Status with { DryRun = s.DryRun },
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

    /// <summary>The file name to offer when exporting the active applicant; null without one.</summary>
    public async Task<string?> ProfileFileNameAsync()
    {
        if (ActiveUserId is not { } id || await profiles.LoadAsync(id) is not { } p) return null;
        return (p.FullName.Length > 0 ? p.FullName.Replace(' ', '-') : "applicant") + ProfileTransfer.FileExtension;
    }

    public async Task ExportProfileAsync(string path)
    {
        if (ActiveUserId is not { } id) return;
        await WriteChosenFileAsync(path, await profiles.ExportAsync(id));
        log.LogInformation("Profile of user {User} exported to {Path}", id, path);
        await NotifyAsync($"Exported to {Path.GetFileName(path)}.");
    }

    public async Task ImportProfileAsync(string path)
    {
        if (await BlockedByHuntAsync("Stop the hunt before importing.")) return;
        var imported = await profiles.ImportAsync(await File.ReadAllTextAsync(path));
        log.LogInformation("Profile imported from {Path} as user {User}", path, imported.Id);
        SetActiveUser(imported.Id);
        await RefreshAllAsync();
        await NotifyAsync($"Imported {imported.DisplayName} as a new applicant.");
    }

    public static string BackupFileName(DateTime now) => $"jobhunt-{now:yyyy-MM-dd}{DatabaseTransfer.FileExtension}";

    public async Task ExportBackupAsync(string path)
    {
        await WriteChosenFileAsync(path, await transfer.ExportAsync());
        log.LogInformation("Database exported to {Path}", path);
        await NotifyAsync($"Exported to {Path.GetFileName(path)}.");
    }

    /// <summary>Reads a backup and rejects a wrong file, before the person is asked to replace everything.</summary>
    public static async Task<string> ReadBackupAsync(string path)
    {
        var json = await File.ReadAllTextAsync(path);
        DatabaseTransfer.Parse(json);
        return json;
    }

    /// <summary>Replaces everything with a backup read by <see cref="ReadBackupAsync"/>. The front
    /// door asks the person first.</summary>
    public async Task ImportBackupAsync(string json, string path)
    {
        if (await BlockedByHuntAsync("Stop the hunt before importing a backup.")) return;
        await transfer.ImportAsync(json);
        settings.Load();
        log.LogInformation("Database imported from {Path}", path);
        await RefreshSettingsAsync();
        await RefreshAllAsync();
        await NotifyAsync("Backup imported. Saved job-site passwords belong to the old applicants, so enter them again.");
    }
}
