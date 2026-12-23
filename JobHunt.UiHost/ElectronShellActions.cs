using JobHunt.Contract;
using JobHunt.Core.Session;
using MindAttic.Components.Electron.Host;
using MindAttic.Vault.Launch;

namespace JobHunt.UiHost;

/// <summary>The desktop actions JobHunt's session asks for, done by Electron (its dialogs and
/// shell), except opening Vault, which the UiHost does itself.</summary>
public sealed class ElectronShellActions(MainRequests main, IElectronEvents events, ILogger<ElectronShellActions> log) : IShellActions
{
    /// <summary>Starting Word on a busy PC can take a while.</summary>
    private static readonly TimeSpan OpenTimeout = TimeSpan.FromMinutes(2);

    public void OpenPath(string path) =>
        _ = OpenAsync(JobHuntEventNames.ShellOpenPath, new OpenPathRequest(path), Path.GetFileName(path));

    public void OpenUrl(string url) =>
        _ = OpenAsync(JobHuntEventNames.ShellOpenExternal, new OpenExternalRequest(url), "The link");

    public async Task<string?> PickOpenFileAsync(string title, IReadOnlyList<FileType> types) =>
        (await main.RequestAsync(JobHuntEventNames.ShellPickFile, new PickFileRequest(PickFileRequestMode.Open, title, Filters(types))))?.Path;

    public async Task<string?> PickSaveFileAsync(string title, string fileName, IReadOnlyList<FileType> types) =>
        (await main.RequestAsync(JobHuntEventNames.ShellPickFile, new PickFileRequest(PickFileRequestMode.Save, title, Filters(types), fileName)))?.Path;

    public async Task<bool> ConfirmAsync(string title, string message) =>
        (await main.RequestAsync(JobHuntEventNames.ShellConfirm, new ConfirmRequest(title, message)))?.Ok == true;

    public Task InformAsync(string title, string message) => main.RequestAsync(JobHuntEventNames.ShellInform, new InformRequest(title, message));

    public bool OpenVault(string appId) => VaultSettings.Open(appId);

    /// <summary>Nothing waits for these, so a failure reaches the person as a notice.</summary>
    private async Task OpenAsync(string method, object request, string what)
    {
        try { await main.RequestAsync(method, request, OpenTimeout); }
        catch (Exception ex)
        {
            log.LogWarning(ex, "{Method} failed", method);
            events.Publish(JobHuntEventNames.Toast, new JobhuntToastEvent($"{what} didn't open: {ex.Message}", true));
        }
    }

    private static FileFilter[] Filters(IReadOnlyList<FileType> types) =>
        types.Select(t => new FileFilter(t.Name, t.Extensions)).ToArray();
}
