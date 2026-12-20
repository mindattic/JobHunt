using JobHunt.Core.Session;
using MindAttic.Vault.Launch;

namespace JobHunt.UiHost;

/// <summary>The desktop actions JobHunt's session asks for, done by Electron's main process (its
/// dialogs and shell), except opening Vault, which the UiHost does itself.</summary>
public sealed class ElectronShellActions(MainRequests main) : IShellActions
{
    private sealed record PickedFile(string? Path);

    private sealed record Confirmed(bool Ok);

    public void OpenPath(string path) => main.Send("shell.openPath", new { path });

    public void OpenUrl(string url) => main.Send("shell.openExternal", new { url });

    public async Task<string?> PickOpenFileAsync(string title, IReadOnlyList<FileType> types) =>
        (await main.RequestAsync<PickedFile>("shell.pickFile", new { mode = "open", title, filters = Filters(types) }))?.Path;

    public async Task<string?> PickSaveFileAsync(string title, string fileName, IReadOnlyList<FileType> types) =>
        (await main.RequestAsync<PickedFile>("shell.pickFile", new { mode = "save", title, fileName, filters = Filters(types) }))?.Path;

    public async Task<bool> ConfirmAsync(string title, string message) =>
        (await main.RequestAsync<Confirmed>("shell.confirm", new { title, message }))?.Ok == true;

    public Task InformAsync(string title, string message) => main.RequestAsync<object>("shell.inform", new { title, message });

    public bool OpenVault(string appId) => VaultSettings.Open(appId);

    private static object[] Filters(IReadOnlyList<FileType> types) =>
        types.Select(t => (object)new { name = t.Name, extensions = t.Extensions }).ToArray();
}
