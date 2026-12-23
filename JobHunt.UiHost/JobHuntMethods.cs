using System.Text.Json;
using JobHunt.Contract;
using JobHunt.Core.Session;
using MindAttic.Components.Electron.Host;

namespace JobHunt.UiHost;

/// <summary>The host methods of the JobHunt contract (src/JobHunt.Electron/contract.ts): one per
/// <see cref="JobHuntSession"/> action, and main's side of <see cref="MainRequests"/>. A method that fails
/// answers with the error; the session has already told the person through <c>jobhunt.toast</c> where it could.</summary>
public sealed class JobHuntMethods(JobHuntSession session, MainRequests main, ElectronBoardViews views) : IJobHuntMethods
{
    private static readonly Done Ok = new();

    // applicants
    public async Task<Done> UsersSwitchAsync(UserIdParams parameters, CancellationToken cancellationToken)
    {
        await session.SwitchUserAsync((int)parameters.Id);
        return Ok;
    }

    public async Task<Done> UsersDeleteAsync(UserIdParams parameters, CancellationToken cancellationToken)
    {
        await session.DeleteUserAsync((int)parameters.Id);
        return Ok;
    }

    public async Task<Done> UsersRestoreAsync(UserIdParams parameters, CancellationToken cancellationToken)
    {
        await session.RestoreUserAsync((int)parameters.Id);
        return Ok;
    }

    public async Task<Done> ProfileSaveAsync(JobhuntProfileSaveParams parameters, CancellationToken cancellationToken)
    {
        await session.SaveProfileAsync(ToCore<Core.Profile.UserProfile>(parameters.Profile));
        return Ok;
    }

    public async Task<Done> ProfileExportAsync(JobhuntProfileExportParams parameters, CancellationToken cancellationToken)
    {
        await session.ExportProfileAsync();
        return Ok;
    }

    public async Task<Done> ProfileImportAsync(JobhuntProfileImportParams parameters, CancellationToken cancellationToken)
    {
        await session.ImportProfileAsync();
        return Ok;
    }

    // boards
    public async Task<Done> BoardsShowAsync(BoardIdParams parameters, CancellationToken cancellationToken)
    {
        await session.ShowBoardAsync(parameters.BoardId);
        return Ok;
    }

    public async Task<Done> BoardsSavePasswordAsync(JobhuntBoardsSavePasswordParams parameters, CancellationToken cancellationToken)
    {
        await session.SaveBoardPasswordAsync(parameters.BoardId, parameters.Password);
        return Ok;
    }

    public async Task<Done> BoardsForgetPasswordAsync(BoardIdParams parameters, CancellationToken cancellationToken)
    {
        await session.ForgetBoardPasswordAsync(parameters.BoardId);
        return Ok;
    }

    public async Task<Done> BoardsOpenSignInAsync(OptionalBoardIdParams parameters, CancellationToken cancellationToken)
    {
        await session.OpenSignInAsync(parameters.BoardId);
        return Ok;
    }

    public async Task<Done> BoardsSignInAsync(OptionalBoardIdParams parameters, CancellationToken cancellationToken)
    {
        await session.SignInNowAsync(parameters.BoardId);
        return Ok;
    }

    public async Task<Done> BoardsOpenPostingAsync(JobhuntBoardsOpenPostingParams parameters, CancellationToken cancellationToken)
    {
        await session.OpenPostingAsync(parameters.Url);
        return Ok;
    }

    public Task<Done> BoardsNavigatedAsync(JobhuntBoardsNavigatedParams parameters, CancellationToken cancellationToken)
    {
        views.Navigated((int)parameters.UserId, parameters.BoardId, parameters.Url, parameters.Loaded);
        return Task.FromResult(Ok);
    }

    // job requirements and hunting
    public async Task<Done> SearchSaveAsync(JobhuntSearchSaveParams parameters, CancellationToken cancellationToken)
    {
        await session.SaveSearchAsync(ToCore<Core.Hunting.SearchProfile>(parameters.Search), preview: false);
        return Ok;
    }

    public async Task<Done> SearchPreviewAsync(JobhuntSearchPreviewParams parameters, CancellationToken cancellationToken)
    {
        await session.SaveSearchAsync(ToCore<Core.Hunting.SearchProfile>(parameters.Search), preview: true);
        return Ok;
    }

    public Task<JobhuntSearchPreviewUrlsResult> SearchPreviewUrlsAsync(JobhuntSearchPreviewUrlsParams parameters, CancellationToken cancellationToken)
    {
        var preview = session.PreviewUrls(ToCore<Core.Hunting.SearchProfile>(parameters.Search));
        return Task.FromResult(new JobhuntSearchPreviewUrlsResult(preview.Select(p => new Contract.SearchPreview(p.Term, p.Url)).ToList()));
    }

    public async Task<Done> HuntStartAsync(JobhuntHuntStartParams parameters, CancellationToken cancellationToken)
    {
        await (parameters.Search is { } search
            ? session.SaveAndHuntAsync(ToCore<Core.Hunting.SearchProfile>(search))
            : session.StartHuntAsync());
        return Ok;
    }

    public Task<Done> HuntStopAsync(JobhuntHuntStopParams parameters, CancellationToken cancellationToken)
    {
        session.StopHunt();
        return Task.FromResult(Ok);
    }

    // best fits and applying
    public async Task<Done> JobsSelectAsync(JobhuntJobsSelectParams parameters, CancellationToken cancellationToken)
    {
        await session.SelectAsync((int?)parameters.UserId, parameters.JobIds.Select(id => (int)id).ToList());
        return Ok;
    }

    /// <summary>Opens only a document the session itself listed: the page can't have it open a path of its own.</summary>
    public Task<Done> DocumentsOpenAsync(JobhuntDocumentsOpenParams parameters, CancellationToken cancellationToken)
    {
        var listed = session.Snapshot.Jobs.Jobs.SelectMany(j => new[] { j.ResumePath, j.CoverLetterPath })
            .Concat(session.Snapshot.Applications.Applications.SelectMany(a => new[] { a.ResumePath, a.CoverLetterPath }));
        if (parameters.Path.Length == 0 || !listed.Contains(parameters.Path, StringComparer.Ordinal))
            throw new HostMethodException(JsonRpcErrorCodes.Forbidden, "That isn't one of this applicant's documents.");
        session.OpenDocument(parameters.Path);
        return Task.FromResult(Ok);
    }

    public async Task<Done> ApplyStartAsync(JobhuntApplyStartParams parameters, CancellationToken cancellationToken)
    {
        await session.ApplyAsync();
        return Ok;
    }

    // settings and backup
    public async Task<Done> SettingsSaveAsync(JobhuntSettingsSaveParams parameters, CancellationToken cancellationToken)
    {
        await session.SaveSettingsAsync(
            parameters.SelectedLlmProvider, parameters.DryRun,
            parameters.DailyApplyCap is { } cap ? (int)Math.Clamp(cap, 1, 200) : null, parameters.PreflightQuestionScan);
        return Ok;
    }

    public async Task<Done> SettingsOpenVaultAsync(JobhuntSettingsOpenVaultParams parameters, CancellationToken cancellationToken)
    {
        await session.OpenVaultAsync();
        return Ok;
    }

    public async Task<Done> BackupExportAsync(JobhuntBackupExportParams parameters, CancellationToken cancellationToken)
    {
        await session.ExportBackupAsync();
        return Ok;
    }

    public async Task<Done> BackupImportAsync(JobhuntBackupImportParams parameters, CancellationToken cancellationToken)
    {
        await session.ImportBackupAsync();
        return Ok;
    }

    // Electron main's side of MainRequests
    /// <summary>Main can host board views now, or replaced one that closed: show the active applicant's.</summary>
    public async Task<Done> MainReadyAsync(JobhuntMainReadyParams parameters, CancellationToken cancellationToken)
    {
        main.MarkReady();
        await views.ReattachAsync();
        await session.ShowBoardsAsync();
        return Ok;
    }

    public Task<JobhuntMainReplyResult> MainReplyAsync(JobhuntMainReplyParams parameters, CancellationToken cancellationToken) =>
        Task.FromResult(new JobhuntMainReplyResult(main.Reply(parameters.Id, parameters.Result, parameters.Error)));

    /// <summary>A contract DTO as the Core type of the same shape: both serialize with the host's JSON options.</summary>
    private static T ToCore<T>(object dto) =>
        JsonSerializer.SerializeToElement(dto, dto.GetType(), HostJson.Options).Deserialize<T>(HostJson.Options)
        ?? throw new JsonException($"The {typeof(T).Name} sent was empty.");
}
