using System.Text.Json;
using JobHunt.Core.Hunting;
using JobHunt.Core.Profile;
using JobHunt.Core.Session;
using MindAttic.Components.Electron.Host;

namespace JobHunt.UiHost;

public sealed record ProfileSaveParams(UserProfile Profile);

public sealed record SearchParams(SearchProfile Search);

public sealed record HuntStartParams(SearchProfile? Search);

/// <summary>The host methods: one per <see cref="JobHuntSession"/> action (names from docs/ELECTRON-PORT.md),
/// and main's side of <see cref="MainRequests"/>. A method that fails answers with the error; the
/// session has already told the person through <c>jobhunt.toast</c> where it could.</summary>
public sealed class JobHuntMethods(JobHuntSession session, MainRequests main)
{
    // applicants
    [HostMethod("jobhunt.users.switch")] public Task SwitchUser(int id) => session.SwitchUserAsync(id);
    [HostMethod("jobhunt.users.delete")] public Task DeleteUser(int id) => session.DeleteUserAsync(id);
    [HostMethod("jobhunt.users.restore")] public Task RestoreUser(int id) => session.RestoreUserAsync(id);
    [HostMethod("jobhunt.profile.save")] public Task SaveProfile(ProfileSaveParams p) => session.SaveProfileAsync(p.Profile);
    [HostMethod("jobhunt.profile.export")] public Task ExportProfile() => session.ExportProfileAsync();
    [HostMethod("jobhunt.profile.import")] public Task ImportProfile() => session.ImportProfileAsync();

    // boards
    [HostMethod("jobhunt.boards.show")] public Task ShowBoard(string boardId) => session.ShowBoardAsync(boardId);
    [HostMethod("jobhunt.boards.savePassword")] public Task SavePassword(string boardId, string password) => session.SaveBoardPasswordAsync(boardId, password);
    [HostMethod("jobhunt.boards.forgetPassword")] public Task ForgetPassword(string boardId) => session.ForgetBoardPasswordAsync(boardId);
    [HostMethod("jobhunt.boards.openSignIn")] public Task OpenSignIn(string? boardId) => session.OpenSignInAsync(boardId);
    [HostMethod("jobhunt.boards.signIn")] public Task SignIn(string? boardId) => session.SignInNowAsync(boardId);
    [HostMethod("jobhunt.boards.openPosting")] public Task OpenPosting(string url) => session.OpenPostingAsync(url);

    // job requirements and hunting
    [HostMethod("jobhunt.search.save")] public Task SaveSearch(SearchParams p) => session.SaveSearchAsync(p.Search, preview: false);
    [HostMethod("jobhunt.search.preview")] public Task PreviewSearch(SearchParams p) => session.SaveSearchAsync(p.Search, preview: true);
    /// <summary>With requirements, saves them first (the panel's Save &amp; hunt); without, the Hunt button.</summary>
    [HostMethod("jobhunt.hunt.start")] public Task StartHunt(HuntStartParams p) =>
        p.Search is { } search ? session.SaveAndHuntAsync(search) : session.StartHuntAsync();
    [HostMethod("jobhunt.hunt.stop")] public void StopHunt() => session.StopHunt();

    // best fits and applying
    [HostMethod("jobhunt.jobs.select")] public Task Select(int? userId, IReadOnlyList<int> jobIds) => session.SelectAsync(userId, jobIds);
    [HostMethod("jobhunt.documents.open")] public void OpenDocument(string path) => session.OpenDocument(path);
    [HostMethod("jobhunt.apply.start")] public Task Apply() => session.ApplyAsync();

    // settings and backup
    [HostMethod("jobhunt.settings.openVault")] public Task OpenVault() => session.OpenVaultAsync();
    [HostMethod("jobhunt.backup.export")] public Task ExportBackup() => session.ExportBackupAsync();
    [HostMethod("jobhunt.backup.import")] public Task ImportBackup() => session.ImportBackupAsync();

    // Electron main's side of MainRequests
    /// <summary>Main can host board views now: show the active applicant's.</summary>
    [HostMethod("jobhunt.main.ready")] public Task MainReady()
    {
        main.MarkReady();
        return session.ShowBoardsAsync();
    }

    [HostMethod("jobhunt.main.reply")] public bool Reply(string id, JsonElement? result, string? error) => main.Reply(id, result, error);
}
