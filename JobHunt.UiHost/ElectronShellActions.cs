using JobHunt.Core.Session;
using MindAttic.Components.Electron.Host;
using MindAttic.Vault.Launch;

namespace JobHunt.UiHost;

/// <summary>The desktop actions JobHunt's session asks for, done by Electron (its dialogs and
/// shell), except opening Vault, which the UiHost does itself.</summary>
public sealed class ElectronShellActions(IElectronMain main) : IShellActions
{
    public Task OpenPathAsync(string path) => OpenAsync(MainMethods.ShellOpenPath, new OpenPathRequest(path));

    public Task OpenUrlAsync(string url) => OpenAsync(MainMethods.ShellOpenExternal, new OpenExternalRequest(url));

    public async Task<string?> PickOpenFileAsync(string title, IReadOnlyList<FileType> types) =>
        (await main.AskAsync(MainMethods.ShellPickFile, new PickFileRequest("open", title, Filters(types))))?.Path;

    public async Task<string?> PickSaveFileAsync(string title, string fileName, IReadOnlyList<FileType> types) =>
        (await main.AskAsync(MainMethods.ShellPickFile, new PickFileRequest("save", title, Filters(types), fileName)))?.Path;

    public async Task<bool> ConfirmAsync(string title, string message) =>
        (await main.AskAsync(MainMethods.ShellConfirm, new ConfirmRequest(title, message)))?.Ok == true;

    public Task InformAsync(string title, string message) => main.AskAsync(MainMethods.ShellInform, new InformRequest(title, message));

    public bool OpenVault(string appId) => VaultSettings.Open(appId);

    private Task OpenAsync(string method, object request) =>
        // Main connects a moment after the window shows.
        main.IsConnected
            ? main.AskAsync(method, request)
            : throw new InvalidOperationException("JobHunt is still starting. Try again in a moment.");

    private static FileFilter[] Filters(IReadOnlyList<FileType> types) =>
        types.Select(t => new FileFilter(t.Name, t.Extensions)).ToArray();
}
