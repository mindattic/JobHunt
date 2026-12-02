using System.Data.Common;
using System.IO;
using MindAttic.Log;
using MindAttic.Log.Extensions;
using MindAttic.Log.Models;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace JobHunt.App;

/// <summary>
/// JobHunt's Serilog pipeline: JobHunt's own code at Debug, the framework only at Warning, every
/// event tagged with its Component and written to the MindAttic.Log.db at the path the host gives
/// (VaultPaths.LoggingDbPath in the app, a temp file in tests).
/// </summary>
internal static class AppLogging
{
    public const string Application = "JobHunt.App";
    public const string Component = "App";

    /// <summary>The logger writing to <paramref name="dbPath"/>, or null when that log can't be
    /// opened — the log is an aid, never a reason JobHunt can't start.</summary>
    public static Logger? Create(string dbPath)
    {
        var configuration = new LoggerConfiguration()
            .MinimumLevel.Debug()
            // JobHunt's own code logs at Debug; the framework (EF's SQL, HttpClient, hosting) only
            // when something is wrong, so the log stays readable.
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("System", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Component", Component);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);
            return configuration
                .WriteToMindAtticLog(new MindAtticLogOptions { Application = Application, DbPath = dbPath, MinimumLevel = LogSeverity.Debug })
                .CreateLogger();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or DbException)
        {
            System.Diagnostics.Trace.WriteLine($"[{Application}] MindAttic.Log unavailable ({ex.Message}); not logging to {dbPath}.");
            return null;
        }
    }
}
