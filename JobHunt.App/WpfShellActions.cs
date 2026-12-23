using System.Diagnostics;
using System.Windows;
using JobHunt.Core.Session;
using Microsoft.Win32;

namespace JobHunt.App;

/// <summary>The desktop actions JobHunt's session asks for, as WPF dialogs and the Windows shell.</summary>
internal sealed class WpfShellActions(Window owner) : IShellActions
{
    public Task OpenPathAsync(string path) => Start(path);

    public Task OpenUrlAsync(string url) => Start(url);

    private static Task Start(string target)
    {
        Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        return Task.CompletedTask;
    }

    public Task<string?> PickOpenFileAsync(string title, IReadOnlyList<FileType> types)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = Filter(types) };
        return Task.FromResult(dialog.ShowDialog(owner) == true ? dialog.FileName : null);
    }

    public Task<string?> PickSaveFileAsync(string title, string fileName, IReadOnlyList<FileType> types)
    {
        var dialog = new SaveFileDialog { Title = title, FileName = fileName, Filter = Filter(types) };
        return Task.FromResult(dialog.ShowDialog(owner) == true ? dialog.FileName : null);
    }

    public Task<bool> ConfirmAsync(string title, string message) =>
        Task.FromResult(MessageBox.Show(owner, message, title, MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel)
            == MessageBoxResult.OK);

    public Task InformAsync(string title, string message)
    {
        MessageBox.Show(owner, message, title, MessageBoxButton.OK, MessageBoxImage.Information);
        return Task.CompletedTask;
    }

    public bool OpenVault(string appId) => MindAttic.Vault.Launch.VaultSettings.Open(appId);

    /// <summary>"Name (*.a;*.b)|*.a;*.b|..." — the WPF filter for <paramref name="types"/>.</summary>
    private static string Filter(IReadOnlyList<FileType> types) => string.Join("|", types.Select(t =>
    {
        var patterns = string.Join(";", t.Extensions.Select(e => "*." + e));
        return $"{t.Name} ({patterns})|{patterns}";
    }));
}
