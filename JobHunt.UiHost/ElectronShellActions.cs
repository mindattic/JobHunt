using JobHunt.Contract;
using JobHunt.Core.Session;
using MindAttic.Vault.Launch;

namespace JobHunt.UiHost;

/// <summary>The desktop actions JobHunt's session asks for, done by Electron's main process (its
/// dialogs and shell), except opening Vault, which the UiHost does itself.</summary>
public sealed class ElectronShellActions(MainRequests main) : IShellActions
{
    public void OpenPath(string path) => main.Send(JobHuntEventNames.ShellOpenPath, new OpenPathRequest(path));

    public void OpenUrl(string url) => main.Send(JobHuntEventNames.ShellOpenExternal, new OpenExternalRequest(url));

    public async Task<string?> PickOpenFileAsync(string title, IReadOnlyList<FileType> types) =>
        (await main.RequestAsync(JobHuntEventNames.ShellPickFile, new PickFileRequest(PickFileRequestMode.Open, title, Filters(types))))?.Path;

    public async Task<string?> PickSaveFileAsync(string title, string fileName, IReadOnlyList<FileType> types) =>
        (await main.RequestAsync(JobHuntEventNames.ShellPickFile, new PickFileRequest(PickFileRequestMode.Save, title, Filters(types), fileName)))?.Path;

    public async Task<bool> ConfirmAsync(string title, string message) =>
        (await main.RequestAsync(JobHuntEventNames.ShellConfirm, new ConfirmRequest(title, message)))?.Ok == true;

    public Task InformAsync(string title, string message) => main.RequestAsync(JobHuntEventNames.ShellInform, new InformRequest(title, message));

    public bool OpenVault(string appId) => VaultSettings.Open(appId);

    private static FileFilter[] Filters(IReadOnlyList<FileType> types) =>
        types.Select(t => new FileFilter(t.Name, t.Extensions)).ToArray();
}
