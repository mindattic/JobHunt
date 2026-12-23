namespace JobHunt.Core.Session;

/// <summary>A file type offered by a file picker: its name and extensions without the dot.</summary>
public sealed record FileType(string Name, params string[] Extensions);

/// <summary>What JobHunt asks of the desktop: open files and links, pick files, ask the person,
/// and open MindAttic Vault. The WPF window and the Electron main process each implement it.</summary>
public interface IShellActions
{
    /// <summary>Opens a file in whatever handles it (a .docx in Word).</summary>
    Task OpenPathAsync(string path);

    /// <summary>Opens a link in the default browser.</summary>
    Task OpenUrlAsync(string url);

    /// <summary>The file the person picked to open; null when they cancelled.</summary>
    Task<string?> PickOpenFileAsync(string title, IReadOnlyList<FileType> types);

    /// <summary>The path the person picked to save to (any overwrite already confirmed); null when they cancelled.</summary>
    Task<string?> PickSaveFileAsync(string title, string fileName, IReadOnlyList<FileType> types);

    /// <summary>Asks the person to confirm a warning; true for OK.</summary>
    Task<bool> ConfirmAsync(string title, string message);

    /// <summary>Tells the person something they must acknowledge.</summary>
    Task InformAsync(string title, string message);

    /// <summary>Opens JobHunt's settings in MindAttic Vault; false when Vault isn't installed.</summary>
    bool OpenVault(string appId);
}
