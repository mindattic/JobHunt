using JobHunt.Core.Data;
using JobHunt.Core.Extensions;
using JobHunt.Core.Jobs;
using JobHunt.Core.Profile;
using JobHunt.Core.Session;
using MindAttic.Components.Electron.Host;
using MindAttic.Vault.Paths;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace JobHunt.UiHost.Tests;

/// <summary>
/// The ticked jobs a renderer reads after a reload are the ones Apply sends (JH-T164). The host's own services
/// run over a temp database; the state store is the one a reloaded renderer gets its snapshots from.
/// </summary>
[TestFixture, NonParallelizable]
public class SelectionStateTests
{
    private string root = "";
    private ServiceProvider services = null!;
    private SessionStatePublisher publisher = null!;
    private JobHuntSession session = null!;
    private StateStore state = null!;
    private JobStore jobs = null!;
    private int user;

    [SetUp]
    public async Task SetUp()
    {
        root = Path.Combine(Path.GetTempPath(), "JobHuntUiHost-" + Guid.NewGuid().ToString("N"));
        // Nothing here may write the real Vault folders.
        Environment.SetEnvironmentVariable(VaultPaths.RoamingRootEnvVar, Path.Combine(root, "roaming"));
        Environment.SetEnvironmentVariable(VaultPaths.LocalRootEnvVar, Path.Combine(root, "local"));

        state = new StateStore();
        services = new ServiceCollection()
            .AddLogging()
            .AddJobHuntCore(new JobHuntPaths(Path.Combine(root, "data"), Path.Combine(root, "documents")))
            .AddSingleton<IElectronState>(state)
            .AddSingleton<IElectronEvents, NoEvents>()
            .AddSingleton<IElectronMain, NoMain>()
            .AddSingleton<BoardSessionRecording>()
            .AddSingleton<ElectronBoardViews>()
            .AddSingleton<ElectronShellActions>()
            .AddSingleton<SessionStatePublisher>()
            .BuildServiceProvider();
        services.MigrateJobHuntDatabase();
        jobs = services.GetRequiredService<JobStore>();
        session = services.GetRequiredService<JobHuntSession>();
        publisher = services.GetRequiredService<SessionStatePublisher>();
        user = (await services.GetRequiredService<ProfileStore>()
            .SaveAsync(new UserProfile { Contact = { FirstName = "Ada", LastName = "Sample" } })).Id;
    }

    [TearDown]
    public async Task TearDown()
    {
        await publisher.StopAsync(CancellationToken.None);
        await services.DisposeAsync();
        SqliteConnection.ClearAllPools();
        Environment.SetEnvironmentVariable(VaultPaths.RoamingRootEnvVar, null);
        Environment.SetEnvironmentVariable(VaultPaths.LocalRootEnvVar, null);
        try { Directory.Delete(root, recursive: true); } catch { }
    }

    private async Task<int> BestFitAsync(string externalId)
    {
        var (job, _) = await jobs.UpsertFoundAsync(user, new JobPosting
        {
            BoardId = "linkedin", ExternalId = externalId, Title = "Developer", Company = "Acme",
            Url = $"https://www.linkedin.com/jobs/view/{externalId}/",
        }, "s");
        job.Status = JobStatus.Recommended;
        await jobs.SaveAsync(job);
        return job.Id;
    }

    /// <summary>The ticks a renderer that has just loaded shows.</summary>
    private int[] TicksAfterReload() =>
        state.Get(SessionStatePublisher.PathOf(SessionSlice.Jobs))!["jobs"]!.AsArray()
            .Where(job => job!["selectedForApply"]!.GetValue<bool>())
            .Select(job => job!["id"]!.GetValue<int>()).ToArray();

    private async Task AssertTicksAsync(params int[] expected)
    {
        var stored = (await jobs.RecommendationsAsync(user)).Where(j => j.SelectedForApply).Select(j => j.Id);
        Assert.Multiple(() =>
        {
            Assert.That(TicksAfterReload(), Is.EquivalentTo(expected), "ticked after a reload");
            Assert.That(stored, Is.EquivalentTo(expected), "what Apply sends");
            Assert.That(state.Get(SessionStatePublisher.PathOf(SessionSlice.Status))!["selectedCount"]!.GetValue<int>(), Is.EqualTo(expected.Length), "Apply (n)");
        });
    }

    [Test]
    public async Task Select_ThenReload_ShowsTheJobsApplySends()
    {
        var a = await BestFitAsync("1");
        var b = await BestFitAsync("2");
        var c = await BestFitAsync("3");
        await publisher.StartAsync(CancellationToken.None);

        await session.SelectAsync(user, [a, c]);
        await AssertTicksAsync(a, c);

        await session.SelectAsync(user, [b]);
        await AssertTicksAsync(b);

        await session.SelectAsync(user, []);
        await AssertTicksAsync();
    }

    [Test]
    public async Task Select_MadeForAnotherApplicant_LeavesTheTicksAlone()
    {
        var a = await BestFitAsync("1");
        var b = await BestFitAsync("2");
        await publisher.StartAsync(CancellationToken.None);
        await session.SelectAsync(user, [a]);

        await session.SelectAsync(user + 1, [b]);
        await AssertTicksAsync(a);
    }

    /// <summary>No Electron app is connected.</summary>
    private sealed class NoMain : IElectronMain
    {
        public bool IsConnected => false;
        public event EventHandler? Connected { add { } remove { } }
        public Task<TResult?> RequestAsync<TResult>(string method, object? parameters = null, TimeSpan? timeout = null,
            CancellationToken cancellationToken = default) => Task.FromResult<TResult?>(default);
        public Task RequestAsync(string method, object? parameters = null, TimeSpan? timeout = null,
            CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class NoEvents : IElectronEvents
    {
        public void Publish(string name, object? payload = null) { }
    }
}
