using JobHunt.Contract;
using JobHunt.Core.Session;
using MindAttic.Vault.Launch;

namespace JobHunt.UiHost;

/// <summary>The desktop actions JobHunt's session asks for, done by Electron (its dialogs and
/// shell), except opening Vault, which the UiHost does itself.</summary>
public sealed class ElectronShellActions(MainRequests main) : IShellActions
{
    /// <summary>Starting Word on a busy PC can take a while.</summary>
    private static readonly TimeSpan OpenTimeout = TimeSpan.FromMinutes(2);

    public Task OpenPathAsync(string path) => OpenAsync(JobHuntEventNames.ShellOpenPath, new OpenPathRequest(path));

    public Task OpenUrlAsync(string url) => OpenAsync(JobHuntEventNames.ShellOpenExternal, new OpenExternalRequest(url));

    public async Task<string?> PickOpenFileAsync(string title, IReadOnlyList<FileType> types) =>
        (await main.RequestAsync(JobHuntEventNames.ShellPickFile, new PickFileRequest(PickFileRequestMode.Open, title, Filters(types))))?.Path;

    public async Task<string?> PickSaveFileAsync(string title, string fileName, IReadOnlyList<FileType> types) =>
        (await main.RequestAsync(JobHuntEventNames.ShellPickFile, new PickFileRequest(PickFileRequestMode.Save, title, Filters(types), fileName)))?.Path;

    public async Task<bool> ConfirmAsync(string title, string message) =>
        (await main.RequestAsync(JobHuntEventNames.ShellConfirm, new ConfirmRequest(title, message)))?.Ok == true;

    public Task InformAsync(string title, string message) => main.RequestAsync(JobHuntEventNames.ShellInform, new InformRequest(title, message));

    public bool OpenVault(string appId) => VaultSettings.Open(appId);

    private Task OpenAsync(string method, object request) =>
        // Main hears nothing until it has connected, a moment after the window shows.
        main.Ready
            ? main.RequestAsync(method, request, OpenTimeout)
            : throw new InvalidOperationException("JobHunt is still starting. Try again in a moment.");

    private static FileFilter[] Filters(IReadOnlyList<FileType> types) =>
        types.Select(t => new FileFilter(t.Name, t.Extensions)).ToArray();
}
