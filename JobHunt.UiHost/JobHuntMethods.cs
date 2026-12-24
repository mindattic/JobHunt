using System.Runtime.CompilerServices;
using System.Text.Json;
using JobHunt.Contract;
using JobHunt.Core.Session;
using MindAttic.Components.Electron.Host;
using JobHunt.Core.Diagnostics;

namespace JobHunt.UiHost;

/// <summary>The host methods of the JobHunt contract (src/JobHunt.Electron/contract.ts): one per
/// <see cref="JobHuntSession"/> action, and main's side of <see cref="MainRequests"/>. A method that fails
/// answers with the error, and with its reason when the person can do something about it.</summary>
public sealed class JobHuntMethods(JobHuntSession session, MainRequests main, ElectronBoardViews views, ILogger<JobHuntMethods> log) : IJobHuntMethods
{
    /// <summary>The wire code of an action that failed for a reason the person is told.</summary>
    private const int ActionFailed = 2000;

    private static readonly Done Ok = new();

    // applicants
    public Task<Done> UsersSwitchAsync(UserIdParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.SwitchUserAsync((int)parameters.Id));

    public Task<Done> UsersDeleteAsync(UserIdParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.DeleteUserAsync((int)parameters.Id));

    public Task<Done> UsersRestoreAsync(UserIdParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.RestoreUserAsync((int)parameters.Id));

    public Task<Done> ProfileSaveAsync(JobhuntProfileSaveParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.SaveProfileAsync(ToCore<Core.Profile.UserProfile>(parameters.Profile)));

    public Task<Done> ProfileExportAsync(JobhuntProfileExportParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.ExportProfileAsync());

    public Task<Done> ProfileImportAsync(JobhuntProfileImportParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.ImportProfileAsync());

    // boards
    public Task<Done> BoardsShowAsync(BoardIdParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.ShowBoardAsync(parameters.BoardId));

    public Task<Done> BoardsSavePasswordAsync(JobhuntBoardsSavePasswordParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.SaveBoardPasswordAsync(parameters.BoardId, parameters.Password));

    public Task<Done> BoardsForgetPasswordAsync(BoardIdParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.ForgetBoardPasswordAsync(parameters.BoardId));

    public Task<Done> BoardsOpenSignInAsync(OptionalBoardIdParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.OpenSignInAsync(parameters.BoardId));

    public Task<Done> BoardsSignInAsync(OptionalBoardIdParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.SignInNowAsync(parameters.BoardId));

    public Task<Done> BoardsOpenPostingAsync(JobhuntBoardsOpenPostingParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.OpenPostingAsync(parameters.Url));

    public Task<Done> BoardsNavigatedAsync(JobhuntBoardsNavigatedParams parameters, CancellationToken cancellationToken)
    {
        views.Navigated((int)parameters.UserId, parameters.BoardId, parameters.Url, parameters.Loaded);
        return Task.FromResult(Ok);
    }

    // job requirements and hunting
    public Task<Done> SearchSaveAsync(JobhuntSearchSaveParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.SaveSearchAsync(ToCore<Core.Hunting.SearchProfile>(parameters.Search), preview: false));

    public Task<Done> SearchPreviewAsync(JobhuntSearchPreviewParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.SaveSearchAsync(ToCore<Core.Hunting.SearchProfile>(parameters.Search), preview: true));

    public Task<JobhuntSearchPreviewUrlsResult> SearchPreviewUrlsAsync(JobhuntSearchPreviewUrlsParams parameters, CancellationToken cancellationToken)
    {
        var preview = session.PreviewUrls(ToCore<Core.Hunting.SearchProfile>(parameters.Search));
        return Task.FromResult(new JobhuntSearchPreviewUrlsResult(preview.Select(p => new Contract.SearchPreview(p.Term, p.Url)).ToList()));
    }

    public Task<Done> HuntStartAsync(JobhuntHuntStartParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => parameters.Search is { } search
            ? session.SaveAndHuntAsync(ToCore<Core.Hunting.SearchProfile>(search))
            : session.StartHuntAsync());

    public Task<Done> HuntStopAsync(JobhuntHuntStopParams parameters, CancellationToken cancellationToken)
    {
        session.StopHunt();
        return Task.FromResult(Ok);
    }

    // best fits and applying
    public Task<Done> JobsSelectAsync(JobhuntJobsSelectParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.SelectAsync((int?)parameters.UserId, parameters.JobIds.Select(id => (int)id).ToList()));

    /// <summary>Opens only a document the session itself listed: the page can't have it open a path of its own.</summary>
    public Task<Done> DocumentsOpenAsync(JobhuntDocumentsOpenParams parameters, CancellationToken cancellationToken)
    {
        var listed = session.Snapshot.Jobs.Jobs.SelectMany(j => new[] { j.ResumePath, j.CoverLetterPath })
            .Concat(session.Snapshot.Applications.Applications.SelectMany(a => new[] { a.ResumePath, a.CoverLetterPath }));
        if (parameters.Path.Length == 0 || !listed.Contains(parameters.Path, StringComparer.Ordinal))
            throw new HostMethodException(JsonRpcErrorCodes.Forbidden, "That isn't one of this applicant's documents.");
        return DoAsync(() => session.OpenDocumentAsync(parameters.Path));
    }

    public Task<Done> ApplyStartAsync(JobhuntApplyStartParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.ApplyAsync());

    // settings and backup
    public Task<Done> SettingsSaveAsync(JobhuntSettingsSaveParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.SaveSettingsAsync(
            parameters.SelectedLlmProvider, parameters.DryRun,
            parameters.DailyApplyCap is { } cap ? (int)Math.Clamp(cap, 1, 200) : null, parameters.PreflightQuestionScan));

    public Task<Done> SettingsOpenVaultAsync(JobhuntSettingsOpenVaultParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.OpenVaultAsync());

    public Task<Done> BackupExportAsync(JobhuntBackupExportParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.ExportBackupAsync());

    public Task<Done> BackupImportAsync(JobhuntBackupImportParams parameters, CancellationToken cancellationToken) =>
        DoAsync(() => session.ImportBackupAsync());

    // Electron main's side of MainRequests
    /// <summary>Main can host board views now, or replaced one that closed: show the active applicant's.</summary>
    public async Task<Done> MainReadyAsync(JobhuntMainReadyParams parameters, CancellationToken cancellationToken)
    {
        main.MarkReady();
        if (parameters.DebugPort is { } port) views.Observe((int)port);
        await views.ReattachAsync();
        await session.ShowBoardsAsync();
        return Ok;
    }

    public Task<JobhuntMainReplyResult> MainReplyAsync(JobhuntMainReplyParams parameters, CancellationToken cancellationToken) =>
        Task.FromResult(new JobhuntMainReplyResult(main.Reply(parameters.Id, parameters.Result, parameters.Error)));

    /// <summary>Runs one of the session's actions. The host answers any other exception with only a correlation id, so
    /// one that says what the person can put right (a wrong file, a locked one) is passed on by its message, as the
    /// WPF window shows it; the log keeps the rest.</summary>
    private async Task<Done> DoAsync(Func<Task> action, [CallerMemberName] string name = "")
    {
        try
        {
            await action();
            return Ok;
        }
        catch (Exception ex) when (ex is FormatException or IOException or UnauthorizedAccessException or TimeoutException
            || ex is InvalidOperationException and not ObjectDisposedException)
        {
            log.LogError("{Action} failed: {Error}", name, LogSafe.Error(ex));
            throw new HostMethodException(ActionFailed, ex.Message);
        }
    }

    /// <summary>A contract DTO as the Core type of the same shape: both serialize with the host's JSON options.</summary>
    private static T ToCore<T>(object dto) =>
        JsonSerializer.SerializeToElement(dto, dto.GetType(), HostJson.Options).Deserialize<T>(HostJson.Options)
        ?? throw new JsonException($"The {typeof(T).Name} sent was empty.");
}
