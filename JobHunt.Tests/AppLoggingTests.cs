using JobHunt.App;
using Microsoft.Data.Sqlite;

namespace JobHunt.Tests;

[TestFixture]
public class AppLoggingTests
{
    private string dir = null!;
    private string dbPath = null!;

    [SetUp]
    public void SetUp()
    {
        dir = Path.Combine(Path.GetTempPath(), "jobhunt-log-" + Guid.NewGuid().ToString("N"));
        dbPath = Path.Combine(dir, "MindAttic.Log.db");
    }

    [TearDown]
    public void TearDown()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    private List<(long Level, string Application, string? Category, string Message, string? Properties)> Rows()
    {
        using var connection = new SqliteConnection($"Data Source={dbPath}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Level, Application, Category, Message, PropertiesJson FROM MindAttic_Log ORDER BY Id";
        using var reader = command.ExecuteReader();
        var rows = new List<(long, string, string?, string, string?)>();
        while (reader.Read())
            rows.Add((reader.GetInt64(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4)));
        return rows;
    }

    [Test]
    public void WritesToTheGivenFile_TaggedWithApplicationAndComponent()
    {
        using (var logger = AppLogging.Create(dbPath))
        {
            Assert.That(logger, Is.Not.Null);
            logger!.ForContext("SourceContext", "JobHunt.Core.Jobs.JobStore").Debug("Saved job {JobId}", 42);
        }

        var rows = Rows();
        Assert.That(rows, Has.Count.EqualTo(1));
        Assert.That(rows[0].Application, Is.EqualTo(AppLogging.Application));
        Assert.That(rows[0].Category, Is.EqualTo("JobHunt.Core.Jobs.JobStore"));
        Assert.That(rows[0].Message, Is.EqualTo("Saved job 42"));
        Assert.That(rows[0].Properties, Does.Contain("Component").And.Contain(AppLogging.Component));
    }

    [Test]
    public void FrameworkLogsOnlyAtWarning_JobHuntAtDebug()
    {
        using (var logger = AppLogging.Create(dbPath)!)
        {
            logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Database.Command").Information("SELECT 1");
            logger.ForContext("SourceContext", "System.Net.Http.HttpClient").Debug("GET /");
            logger.ForContext("SourceContext", "Microsoft.Hosting.Lifetime").Warning("Slow start");
            logger.ForContext("SourceContext", "JobHunt.Core.Hunting.HuntRunner").Debug("Hunt step");
        }

        Assert.That(Rows().Select(r => r.Message), Is.EqualTo(new[] { "Slow start", "Hunt step" }));
    }

    [Test]
    public void UnusablePath_ReturnsNullInsteadOfThrowing()
    {
        // A file where the log's folder should be: the folder can't be created.
        Directory.CreateDirectory(dir);
        var blocker = Path.Combine(dir, "blocker");
        File.WriteAllText(blocker, "");

        Assert.That(AppLogging.Create(Path.Combine(blocker, "MindAttic.Log.db")), Is.Null);
    }
}
