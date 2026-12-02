using AutoWebNav;
using JobHunt.Core.Boards;
using JobHunt.Core.Boards.LinkedIn;
using Microsoft.Extensions.Logging.Abstractions;

namespace JobHunt.Tests;

[TestFixture]
public class LinkedInSearcherTests
{
    private const string Url = "https://example.test/jobs/search/?keywords=dev";

    private static LinkedInSearcher Searcher(FakeBrowser browser, TimeSpan? resultsTimeout = null,
        TimeSpan? detailsTimeout = null, int maxScrollSteps = 20) =>
        new(browser, new NoPacer(), NullLogger.Instance, "https://example.test")
        {
            ResultsTimeout = resultsTimeout ?? TimeSpan.FromSeconds(25),
            DetailsTimeout = detailsTimeout ?? TimeSpan.FromSeconds(15),
            MaxScrollSteps = maxScrollSteps,
        };

    private static string ResultsJson(string state, params string[] cards) =>
        $$"""{"state":"{{state}}","cards":[{{string.Join(',', cards)}}]}""";

    private static string Card(string id, string title = "Dev", string company = "Acme", string location = "Remote",
        bool quickApply = false, bool applied = false, bool promoted = false) =>
        $$"""{"id":"{{id}}","title":"{{title}}","company":"{{company}}","location":"{{location}}","quickApply":{{Lower(quickApply)}},"applied":{{Lower(applied)}},"promoted":{{Lower(promoted)}}}""";

    private static string Scroll(bool atBottom) => $$"""{"atBottom":{{Lower(atBottom)}}}""";

    private static string Target(bool found, double x = 10, double y = 20) =>
        $$"""{"found":{{Lower(found)}},"x":{{x}},"y":{{y}}}""";

    private static string Details(string state, string? id = null, string? title = null, string? company = null,
        string? location = null, string apply = "none") =>
        $$"""{"state":"{{state}}","id":{{Json(id)}},"title":{{Json(title)}},"company":{{Json(company)}},"location":{{Json(location)}},"facts":[],"insights":[],"description":"","apply":"{{apply}}"}""";

    private static string Lower(bool b) => b ? "true" : "false";
    private static string Json(string? s) => s is null ? "null" : $"\"{s}\"";

    [Test]
    public async Task OpenResultsAsync_Challenge_ReturnsChallengeState()
    {
        var browser = new FakeBrowser(results: [ResultsJson("challenge")]);
        var page = await Searcher(browser).OpenResultsAsync(Url, default);
        Assert.That(page.State, Is.EqualTo(ResultsState.Challenge));
    }

    [Test]
    public async Task OpenResultsAsync_SignedOut_ReturnsSignedOutState()
    {
        var browser = new FakeBrowser(results: [ResultsJson("signedOut")]);
        var page = await Searcher(browser).OpenResultsAsync(Url, default);
        Assert.That(page.State, Is.EqualTo(ResultsState.SignedOut));
    }

    [Test]
    public async Task OpenResultsAsync_NoResults_ReturnsNoResultsState()
    {
        var browser = new FakeBrowser(results: [ResultsJson("noResults")]);
        var page = await Searcher(browser).OpenResultsAsync(Url, default);
        Assert.That(page.State, Is.EqualTo(ResultsState.NoResults));
    }

    [Test]
    public async Task OpenResultsAsync_NeverRecognized_ReturnsUnrecognizedAfterTimeout()
    {
        var browser = new FakeBrowser(results: [ResultsJson("loading")]);
        var page = await Searcher(browser, resultsTimeout: TimeSpan.FromMilliseconds(20)).OpenResultsAsync(Url, default);
        Assert.That(page.State, Is.EqualTo(ResultsState.Unrecognized));
    }

    [Test]
    public async Task OpenResultsAsync_DropsBlankIdCards_AndUndoublesText()
    {
        var browser = new FakeBrowser(
            results:
            [
                ResultsJson("results", Card("1")),
                ResultsJson("results", Card("", title: "Ghost"), Card("42", title: "Senior Dev Senior Dev", company: "Acme Acme")),
            ],
            scrolls: [Scroll(atBottom: true)]);

        var page = await Searcher(browser).OpenResultsAsync(Url, default);

        Assert.That(page.State, Is.EqualTo(ResultsState.Results));
        Assert.That(page.Cards, Has.Count.EqualTo(1));
        Assert.That(page.Cards[0].ExternalId, Is.EqualTo("42"));
        Assert.That(page.Cards[0].Title, Is.EqualTo("Senior Dev"));
        Assert.That(page.Cards[0].Company, Is.EqualTo("Acme"));
    }

    [Test]
    public async Task OpenResultsAsync_ScrollsUntilAtBottom()
    {
        var browser = new FakeBrowser(
            results: [ResultsJson("results", Card("1")), ResultsJson("results", Card("1"))],
            scrolls: [Scroll(atBottom: false), Scroll(atBottom: false), Scroll(atBottom: true)]);

        await Searcher(browser).OpenResultsAsync(Url, default);

        Assert.That(browser.ScrollCalls, Is.EqualTo(3));
    }

    [Test]
    public async Task OpenResultsAsync_StopsScrollingAtMaxScrollSteps_WhenNeverAtBottom()
    {
        var browser = new FakeBrowser(
            results: [ResultsJson("results", Card("1")), ResultsJson("results", Card("1"))],
            scrolls: [Scroll(atBottom: false)]);

        await Searcher(browser, maxScrollSteps: 3).OpenResultsAsync(Url, default);

        Assert.That(browser.ScrollCalls, Is.EqualTo(3));
    }

    [Test]
    public async Task OpenListingAsync_ClicksTheCardTarget_WhenFound()
    {
        var card = new ListingCard("42", "Dev", "Acme", "Remote", false, false, false);
        var browser = new FakeBrowser(targets: [Target(found: true)], details: [Details("details", id: "42", title: "Dev")]);

        var details = await Searcher(browser).OpenListingAsync(card, default);

        Assert.Multiple(() =>
        {
            Assert.That(details, Is.Not.Null);
            Assert.That(details!.ExternalId, Is.EqualTo("42"));
            Assert.That(browser.Clicks, Has.Count.EqualTo(1));
            Assert.That(browser.Navigated, Is.Empty);
        });
    }

    [Test]
    public async Task OpenListingAsync_NavigatesToViewUrl_WhenCardNotFound()
    {
        var card = new ListingCard("42", "Dev", "Acme", "Remote", false, false, false);
        var browser = new FakeBrowser(targets: [Target(found: false)], details: [Details("details", id: "42", title: "Dev")]);

        var details = await Searcher(browser).OpenListingAsync(card, default);

        Assert.Multiple(() =>
        {
            Assert.That(details, Is.Not.Null);
            Assert.That(browser.Clicks, Is.Empty);
            Assert.That(browser.Navigated, Is.EqualTo(new[] { LinkedInText.ViewUrl("42", "https://example.test") }));
        });
    }

    [Test]
    public async Task OpenListingAsync_IgnoresPane_ShowingADifferentJobId()
    {
        var card = new ListingCard("42", "Dev", "Acme", "Remote", false, false, false);
        var browser = new FakeBrowser(
            targets: [Target(found: true)],
            details: [Details("details", id: "999", title: "Other"), Details("details", id: "42", title: "Dev")]);

        var details = await Searcher(browser).OpenListingAsync(card, default);

        Assert.That(details, Is.Not.Null);
        Assert.That(details!.ExternalId, Is.EqualTo("42"));
    }

    [Test]
    public async Task OpenListingAsync_ReturnsNull_OnDetailsTimeout()
    {
        var card = new ListingCard("42", "Dev", "Acme", "Remote", false, false, false);
        var browser = new FakeBrowser(targets: [Target(found: true)], details: [Details("loading")]);

        var details = await Searcher(browser, detailsTimeout: TimeSpan.FromMilliseconds(20)).OpenListingAsync(card, default);

        Assert.That(details, Is.Null);
    }

    [Test]
    public void OpenListingAsync_ThrowsBoardChallengeException_WhenChallenged()
    {
        var card = new ListingCard("42", "Dev", "Acme", "Remote", false, false, false);
        var browser = new FakeBrowser(targets: [Target(found: true)], details: [Details("challenge")]);

        Assert.ThrowsAsync<BoardChallengeException>(() => Searcher(browser).OpenListingAsync(card, default));
    }

    [Test]
    public void OpenListingAsync_ThrowsBoardSignedOutException_WhenSignedOut()
    {
        var card = new ListingCard("42", "Dev", "Acme", "Remote", false, false, false);
        var browser = new FakeBrowser(targets: [Target(found: true)], details: [Details("signedOut")]);

        Assert.ThrowsAsync<BoardSignedOutException>(() => Searcher(browser).OpenListingAsync(card, default));
    }

    [Test]
    public void EmbeddedScripts_Load()
    {
        Assert.Multiple(() =>
        {
            Assert.That(LinkedInScripts.Results, Is.Not.Empty);
            Assert.That(LinkedInScripts.Scroll, Is.Not.Empty);
            Assert.That(LinkedInScripts.Details, Is.Not.Empty);
            Assert.That(LinkedInScripts.CardTarget("42"), Does.Contain("42"));
        });
    }

    /// <summary>Answers each embedded LinkedIn script with a scripted sequence of JSON envelopes,
    /// matched by the script's own doc comment (so each script's queue is independent); the last
    /// envelope in a queue repeats.</summary>
    private sealed class FakeBrowser(IEnumerable<string>? results = null, IEnumerable<string>? scrolls = null,
        IEnumerable<string>? details = null, IEnumerable<string>? targets = null) : IBrowserSurface
    {
        private readonly Queue<string> results = new(results ?? []);
        private readonly Queue<string> scrolls = new(scrolls ?? []);
        private readonly Queue<string> details = new(details ?? []);
        private readonly Queue<string> targets = new(targets ?? []);

        public List<(double X, double Y)> Clicks { get; } = [];
        public List<string> Navigated { get; } = [];
        public int ScrollCalls { get; private set; }
        public string CurrentUrl { get; set; } = "";

        public Task<string> EvalAsync(string script, CancellationToken ct)
        {
            if (script.Contains("Reads a LinkedIn job-search results page")) return Task.FromResult(Next(this.results));
            if (script.Contains("Scrolls the results list"))
            {
                ScrollCalls++;
                return Task.FromResult(Next(scrolls));
            }
            if (script.Contains("Reads the job-details pane")) return Task.FromResult(Next(details));
            if (script.Contains("Finds the clickable title of the card for")) return Task.FromResult(Next(targets));
            throw new InvalidOperationException("Unexpected script: " + script);
        }

        private static string Next(Queue<string> q) => q.Count > 1 ? q.Dequeue() : q.Peek();

        public Task TypeTextAsync(string text, CancellationToken ct) => Task.CompletedTask;

        public Task ClickAtPointAsync(double x, double y, CancellationToken ct)
        {
            Clicks.Add((x, y));
            return Task.CompletedTask;
        }

        public Task NavigateAsync(string url, CancellationToken ct)
        {
            Navigated.Add(url);
            CurrentUrl = url;
            return Task.CompletedTask;
        }

        public Task InjectFileAsync(string filePath, string elementJs, CancellationToken ct) => Task.CompletedTask;
        public Task PressEnterAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<double> SetZoomAsync(double factor, CancellationToken ct) => Task.FromResult(1.0);
    }
}
