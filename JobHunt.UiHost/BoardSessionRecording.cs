using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AutoWebNav;
using JobHunt.Core.Boards;
using JobHunt.Core.Data;
using MindAttic.Export.Artifacts;
using JobHunt.Core.Diagnostics;

namespace JobHunt.UiHost;

/// <summary>
/// The session recording the WPF window kept with AutoWebNav's SessionRecording: what the person and the hunt do in the
/// board views, in one <c>JobHunt-session-&lt;stamp&gt;.autowebnav-recording.json</c> in Downloads, rewritten every 30
/// seconds while there is something new and once more at the end.
/// <para>
/// It isn't that class because that one needs the WebView2 package and picks its page by address, not target id, and
/// because this one keeps less (<see cref="Redact"/>): the file is somebody's own session on a job site. Cookies were
/// never recorded and aren't here.
/// </para>
/// </summary>
public sealed partial class BoardSessionRecording : IDisposable
{
    /// <summary>What AutoWebNav's page scripts post to when there is no WebView2 (frames.js).</summary>
    private const string RecorderBinding = "__awnHostPost";
    /// <summary>Has the page-side recorder capture without anyone pressing Record.</summary>
    private const string SessionFlag = "window.__awnSessionRecording = true;";
    private static readonly TimeSpan FlushInterval = TimeSpan.FromSeconds(30);
    private static readonly ArtifactOptions FlushOptions = new() { Existing = ExistingArtifact.Overwrite, SanitizeName = false };

    private readonly List<RecorderEvent> events = [];
    private readonly object gate = new();
    private readonly object writing = new();
    private readonly DateTimeOffset startedAt = DateTimeOffset.Now;
    private readonly ILogger<BoardSessionRecording> log;
    private readonly Timer timer;
    private int writtenCount;
    private bool disposed;

    public BoardSessionRecording(JobHuntPaths paths, ILogger<BoardSessionRecording> log)
    {
        this.log = log;
        OutputPath = Path.Combine(paths.RecordingsDirectory,
            ArtifactNames.Timestamped("JobHunt-session", startedAt.DateTime, RecordingExport.FileExtension));
        timer = new Timer(_ => Flush(), null, FlushInterval, FlushInterval);
    }

    public string OutputPath { get; }

    /// <summary>
    /// Records the page <paramref name="targetId"/>, and no other, until it closes or the result is disposed. This also
    /// installs AutoWebNav's toolkit in the page, so the surface that drives it must not.
    /// </summary>
    public async Task<CdpConnection> AttachAsync(int port, string targetId, IJobBoard board, CancellationToken ct)
    {
        var recorder = new PageRecorder(this, board, targetId);
        CdpConnection? connected = null;
        var page = await CdpConnection.ToTargetAsync(port, targetId, (method, args) =>
        {
            recorder.OnEvent(method, args);
            if (IsNewDocument(method, args) && connected is { } open) _ = BindAgainAsync(open);
        }, ct);
        connected = page;
        try
        {
            recorder.Navigated(page.TargetUrl);
            await page.SendAsync("Runtime.addBinding", new() { ["name"] = RecorderBinding }, ct);
            await page.AddDocumentScriptsAsync([ToolkitScripts.DocumentStartJs, SessionFlag, ToolkitScripts.RecorderJs], ct);
            // The page is usually loaded already, so it gets the scripts now too, unless an earlier attachment left them.
            await page.SendAsync("Runtime.evaluate", new()
            {
                ["expression"] = $"if (!window.__automataFrames) {{\n{ToolkitScripts.DocumentStartJs}\n}}\n{SessionFlag}\n{ToolkitScripts.RecorderJs}",
            }, ct);
            return page;
        }
        catch
        {
            page.Dispose();
            throw;
        }
    }

    private static bool IsNewDocument(string method, JsonObject args) =>
        method == "Page.frameNavigated" && args["frame"] is JsonObject frame && frame["parentId"] is null;

    /// <summary>Gives a new document the binding the recorder posts to. Runtime.enable would make Chromium do it, but a
    /// site can tell that it is on, and the job boards watch for automation; the WPF window never turned it on. The
    /// recorder looks for the binding at each event, so it may arrive after the page has started.</summary>
    private static async Task BindAgainAsync(CdpConnection page)
    {
        try
        {
            await page.SendAsync("Runtime.removeBinding", new() { ["name"] = RecorderBinding }, CancellationToken.None);
            await page.SendAsync("Runtime.addBinding", new() { ["name"] = RecorderBinding }, CancellationToken.None);
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or ObjectDisposedException or System.Net.WebSockets.WebSocketException)
        {
            // The page has closed, or is showing a dialog and binds on its next document.
        }
    }

    /// <summary>One view's events, on its connection's read loop: they arrive in the order they happened.</summary>
    private sealed class PageRecorder(BoardSessionRecording owner, IJobBoard board, string mainFrame)
    {
        private string pageUrl = "";
        private string? lastAddress;

        public void OnEvent(string method, JsonObject args)
        {
            switch (method)
            {
                case "Runtime.bindingCalled" when (string?)args["name"] == RecorderBinding && (string?)args["payload"] is { } payload:
                    if (Parse(payload) is { } posted) owner.Add(Redact(posted, pageUrl, board));
                    break;
                case "Page.frameNavigated" when IsNewDocument(method, args):
                    Navigated((string?)args["frame"]!["url"] ?? "");
                    break;
                // A page's id is its main frame's.
                case "Page.navigatedWithinDocument" when (string?)args["frameId"] == mainFrame:
                    Navigated((string?)args["url"] ?? "", sameDocument: true);
                    break;
            }
        }

        public void Navigated(string url, bool sameDocument = false)
        {
            pageUrl = url;
            var kept = Redact(new RecorderEvent { Kind = "navigate", Url = url, Ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }, url, board);
            // The boards rewrite their own query as they go, which isn't recorded, so nothing has changed here.
            if (kept is null || (sameDocument && kept.Url == lastAddress)) return;
            lastAddress = kept.Url;
            owner.Add(kept);
        }
    }

    private void Add(RecorderEvent? kept)
    {
        if (kept is null) return;
        lock (gate)
        {
            if (!disposed) events.Add(kept);
        }
    }

    // ── what is kept ────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// What may be written of <paramref name="captured"/>, or null for nothing. The WPF window masked password fields and
    /// kept the rest: one-time codes, answers on an application, addresses with their sign-in tokens. Here the event is
    /// built anew from what is known to be safe:
    /// <list type="bullet">
    /// <item>Off the board's site (Google's sign-in, an employer's own form): only which site the page went to.</item>
    /// <item>On the board but not on its job pages (sign-in, checkpoints, messages, profiles): only the address's first
    /// part, since the rest can hold a token or a person's name.</item>
    /// <item>On job pages: addresses without query and fragment, clicks, and that a field was filled in or an answer
    /// chosen, but not what with. Only the two job search boxes (<see cref="IsSearchBox"/>) keep their text.</item>
    /// </list>
    /// </summary>
    /// <param name="pageUrl">The page the event's frame is in.</param>
    internal static RecorderEvent? Redact(RecorderEvent captured, string pageUrl, IJobBoard board)
    {
        if (Web(pageUrl) is not { } page || Web(board.HomeUrl) is not { } home) return null;
        if (captured.Kind == "navigate") return new RecorderEvent { Kind = "navigate", Url = AddressOf(page, home), Ts = captured.Ts };

        if (!IsOnSite(page, home) || !IsJobPage(page) || captured.Fingerprint is not { } target) return null;
        // A frame says its own address. One without an address (about:blank) is part of the page around it.
        var inFrameless = string.IsNullOrEmpty(captured.Url) || captured.Url.StartsWith("about:", StringComparison.OrdinalIgnoreCase);
        var own = inFrameless ? page : Web(captured.Url!);
        if (own is null || !IsOnSite(own, home) || IsSignIn(own)) return null;

        var kept = new RecorderEvent { Kind = captured.Kind, TargetKind = captured.TargetKind, Ts = captured.Ts };
        switch (captured.TargetKind)
        {
            case "checkbox" or "radio" or "option" or "select":
                // Which one was picked is the answer, so the step says only that something was. A native control's change
                // follows its click and says the same.
                if (captured.Kind == "click" && target.Tag is "input" or "option" or "select") return null;
                kept.Kind = "change";
                kept.TargetKind = "text";
                kept.Masked = true;
                kept.Fingerprint = target.Tag == "select" ? Named(target) : new ElementFingerprint
                {
                    Tag = target.Tag,
                    TypeAttr = target.TypeAttr,
                    AriaRole = target.AriaRole,
                    // Radio buttons share their question's name; a checkbox's can be the answer itself.
                    NameAttr = captured.TargetKind == "radio" ? target.NameAttr : null,
                };
                return kept;

            case "text":
                kept.Fingerprint = Named(target);
                if (captured.Kind == "key") kept.Value = "Enter";
                else if (captured.Kind != "click")
                {
                    var search = !captured.Masked && IsSearchBox(target, own, home);
                    kept.Masked = !search;
                    kept.Value = search ? captured.Value : null;
                }
                return kept;

            case "file":
                kept.Fingerprint = Named(target);   // the file's name is often the person's
                return kept;

            case "button" when captured.Kind == "click":
                kept.Fingerprint = Named(target);
                kept.Fingerprint.NearbyLabelText = null;
                // A list box's button shows the answer picked in it.
                if (target.AriaRole is null or "button" or "link" or "tab" or "menuitem") kept.Fingerprint.VisibleText = Clean(target.VisibleText);
                return kept;

            default:
                if (captured.Kind != "click") return null;
                kept.Fingerprint = Named(target);
                kept.Fingerprint.AriaLabel = kept.Fingerprint.NearbyLabelText = null;
                return kept;
        }
    }

    /// <summary>The element without its text, which for a field is what was typed in it, or what can be picked.</summary>
    private static ElementFingerprint Named(ElementFingerprint target) => new()
    {
        Id = target.Id,
        CssSelector = target.CssSelector,
        XPath = target.XPath,
        Tag = target.Tag,
        ClassList = target.ClassList,
        NameAttr = target.NameAttr,
        TypeAttr = target.TypeAttr,
        AriaRole = target.AriaRole,
        AriaLabel = Clean(target.AriaLabel),
        // A label around a text area or a list has its text in it, and without a label this is the nearest heading, so it
        // is only for a field that has no other name.
        NearbyLabelText = target.Tag == "input" && target.AriaLabel is null && target.Placeholder is null ? Clean(target.NearbyLabelText) : null,
        Placeholder = Clean(target.Placeholder),
    };

    /// <summary>The page's own words, without what a site puts in them about the person: e-mail addresses, links, and
    /// numbers of four digits or more (codes, phones). A text naming a document goes whole.</summary>
    private static string? Clean(string? text) =>
        text is null || FileName().IsMatch(text) ? null : Personal().Replace(text, "…");

    [GeneratedRegex(@"\.(pdf|docx?|rtf|txt|odt|pages)\b", RegexOptions.IgnoreCase)]
    private static partial Regex FileName();

    [GeneratedRegex(@"https?://\S+|\S+@\S+|\+?\d(?:[\s().-]*\d){3,}")]
    private static partial Regex Personal();

    /// <summary>
    /// The board's "what" and "where" boxes, by the names the boards give them: LinkedIn's labels, Indeed's field names.
    /// A hunt that finds the wrong jobs can't be understood without them. Not by page: an application opens on top of the
    /// search results, with fields of its own.
    /// </summary>
    private static bool IsSearchBox(ElementFingerprint target, Uri own, Uri home) =>
        own.Host.Equals(home.Host, StringComparison.OrdinalIgnoreCase)
        && target.Tag == "input" && target.TypeAttr?.ToLowerInvariant() is null or "text" or "search"
        && (target.NameAttr is "q" or "l"
            || target.AriaLabel is { } label
                && (label.StartsWith("Search by title, skill", StringComparison.OrdinalIgnoreCase)
                    || label.StartsWith("City, state, or zip", StringComparison.OrdinalIgnoreCase)));

    // ── addresses ───────────────────────────────────────────────────────────────────────────────

    private static Uri? Web(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var url) && url.Scheme is "http" or "https" ? url : null;

    private static string AddressOf(Uri page, Uri home)
    {
        var site = $"{page.Scheme}://{page.Authority}/";   // Authority leaves out a user name and password
        if (!IsOnSite(page, home)) return site;
        return IsJobPage(page) ? site + page.AbsolutePath.TrimStart('/') : site + FirstPart(page);
    }

    /// <summary>On the board's own host or another of its domain (smartapply.indeed.com).</summary>
    private static bool IsOnSite(Uri url, Uri home)
    {
        if (url.Scheme != home.Scheme || url.Port != home.Port) return false;
        if (url.Host.Equals(home.Host, StringComparison.OrdinalIgnoreCase)) return true;
        if (IPAddress.TryParse(home.Host, out _)) return false;
        var parts = home.Host.Split('.');
        return parts.Length >= 2 && url.Host.EndsWith($".{parts[^2]}.{parts[^1]}", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Searching, a posting, or an application: /jobs/…, /viewjob, /applystart, smartapply.indeed.com.</summary>
    private static bool IsJobPage(Uri url) =>
        !IsSignIn(url)
        && (FirstPart(url).Contains("job", StringComparison.OrdinalIgnoreCase)
            || FirstPart(url).Contains("apply", StringComparison.OrdinalIgnoreCase)
            || url.Host.Contains("apply", StringComparison.OrdinalIgnoreCase));

    private static bool IsSignIn(Uri url) => url.Segments.Any(s => SignInPart().IsMatch(s.TrimEnd('/')));

    [GeneratedRegex(@"^(log-?in|sign-?in|sign-?up|auth|uas|checkpoint|challenge|verif|otp|password|passcode|account)", RegexOptions.IgnoreCase)]
    private static partial Regex SignInPart();

    private static string FirstPart(Uri url) => url.Segments.ElementAtOrDefault(1)?.TrimEnd('/') ?? "";

    // ── reading and writing ─────────────────────────────────────────────────────────────────────

    /// <summary>The recorder's own message, or null for anything else a page posts.</summary>
    private static RecorderEvent? Parse(string json)
    {
        try
        {
            if (JsonNode.Parse(json) is not JsonObject message) return null;
            if (message["source"] is not JsonValue source || !source.TryGetValue<string>(out var name) || name != "automata-recorder") return null;
            var posted = message.Deserialize<RecorderEvent>(WebNavJson.Options);
            return posted?.Kind is "click" or "input" or "change" or "key" ? posted : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private void Flush()
    {
        lock (writing)
        {
            RecorderEvent[] snapshot;
            lock (gate)
            {
                if (events.Count == writtenCount) return;
                snapshot = [.. events];
            }
            try
            {
                var steps = RecordingBuilder.Build(snapshot);
                if (steps.Count > 0)
                    ArtifactWriter.WriteTextAsync(Path.GetDirectoryName(OutputPath)!, Path.GetFileName(OutputPath),
                        RecordingExport.Export(steps, startedAt), FlushOptions).GetAwaiter().GetResult();
                writtenCount = snapshot.Length;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                log.LogWarning("The session recording wasn't written; it is tried again: {Error}", LogSafe.Error(ex));
            }
        }
    }

    /// <summary>The final write.</summary>
    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
        }
        timer.Dispose();
        Flush();
    }
}
