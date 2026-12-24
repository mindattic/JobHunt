using System.Text.Json;
using AutoWebNav;
using JobHunt.Core.Boards;
using JobHunt.Core.Boards.Indeed;
using JobHunt.Core.Boards.LinkedIn;

namespace JobHunt.Tests;

[TestFixture]
public class BoardSitesTests
{
    private const string StandIn = "http://127.0.0.1:5005";

    [Test]
    public void IndeedSignIn_IsTheRealAddressWithoutAnOverride() =>
        Assert.That(new IndeedJobBoard(baseUrl: IndeedJobBoard.DefaultBaseUrl).SignInUrl, Is.EqualTo("https://secure.indeed.com/auth"));

    [Test]
    public void EveryAddressOfAnOverriddenBoard_IsOnTheStandIn()
    {
        foreach (var board in new ISearchableBoard[] { new IndeedJobBoard(baseUrl: StandIn + "/"), new LinkedInJobBoard(baseUrl: StandIn) })
            foreach (var url in new[] { board.SignInUrl, board.HomeUrl, board.BuildSearchUrl("C#", new()) })
                Assert.That(url, Does.StartWith(StandIn + "/"), board.Id);
    }

    [TestCase("https://secure.indeed.com/auth")]
    [TestCase("https://indeed.com/")]
    [TestCase("http://WWW.LinkedIn.com./jobs")]
    [TestCase("https://lnkd.in/abc")]
    public void OneOverride_RefusesBothRealSites(string url)
    {
        var half = new JobBoardRegistry([
            new LinkedInJobBoard(baseUrl: LinkedInJobBoard.DefaultBaseUrl), new IndeedJobBoard(baseUrl: StandIn)]);
        var none = new JobBoardRegistry([
            new LinkedInJobBoard(baseUrl: LinkedInJobBoard.DefaultBaseUrl), new IndeedJobBoard(baseUrl: IndeedJobBoard.DefaultBaseUrl)]);
        Assert.Multiple(() =>
        {
            Assert.That(half.Refusal(url), Does.Contain("test run"));
            Assert.That(half.Refusal(StandIn + "/auth"), Is.Null);
            Assert.That(none.Refusal(url), Is.Null);
        });
    }

    [TestCase("https://smartapply.indeed.com/x", "https://secure.indeed.com/auth", true)]
    [TestCase("https://indeed.com.evil.example/auth", "https://secure.indeed.com/auth", false)]
    [TestCase("http://secure.indeed.com/auth", "https://secure.indeed.com/auth", false)]
    [TestCase("https://accounts.google.com/", "https://www.linkedin.com/login", false)]
    [TestCase("http://127.0.0.1:5006/auth", StandIn + "/auth", false)]
    [TestCase("http://other.test.local/", "http://fake.test.local/auth", false)]
    public void IsOnSite_IsTheBoardsOwnHosts(string url, string home, bool expected) =>
        Assert.That(BoardSites.IsOnSite(url, home), Is.EqualTo(expected));

    [TestCase("https://secure.indeed.com/auth", "https://secure.indeed.com/auth", "INPUT", true)]
    [TestCase("https://employer.example/apply", "https://employer.example/apply", "INPUT", false)]
    [TestCase("https://secure.indeed.com/auth", "https://employer.example/frame", "INPUT", false)]
    [TestCase("https://secure.indeed.com/auth", null, null, false)]
    public async Task SavedText_IsTypedOnlyIntoTheBoardsOwnFields(string top, string? focus, string? tag, bool typed)
    {
        var browser = new FocusBrowser(JsonSerializer.Serialize(new { top, focus, tag }));
        var typing = new OwnSiteTyping(browser, "https://secure.indeed.com/auth");
        if (typed) await typing.TypeTextAsync("s3cret", default);
        else Assert.ThrowsAsync<OffBoardException>(() => typing.TypeTextAsync("s3cret", default));
        Assert.That(browser.Typed, Has.Count.EqualTo(typed ? 1 : 0));
    }

    private sealed class FocusBrowser(string focus) : IBrowserSurface
    {
        public List<string> Typed { get; } = [];
        public string CurrentUrl => "";
        public Task<string> EvalAsync(string script, CancellationToken ct) => Task.FromResult(focus);
        public Task TypeTextAsync(string text, CancellationToken ct) { Typed.Add(text); return Task.CompletedTask; }
        public Task NavigateAsync(string url, CancellationToken ct) => Task.CompletedTask;
        public Task InjectFileAsync(string filePath, string elementJs, CancellationToken ct) => Task.CompletedTask;
        public Task ClickAtPointAsync(double x, double y, CancellationToken ct) => Task.CompletedTask;
        public Task PressEnterAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<double> SetZoomAsync(double factor, CancellationToken ct) => Task.FromResult(1.0);
    }
}
