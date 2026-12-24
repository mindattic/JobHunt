using AutoWebNav;
using JobHunt.Core.Boards;
using JobHunt.Core.Boards.Indeed;
using JobHunt.Core.Boards.LinkedIn;

namespace JobHunt.UiHost.Tests;

/// <summary>What the session recording keeps of a page event, and what never reaches the file (JH-T149).</summary>
[TestFixture]
public class BoardSessionRecordingTests
{
    private const string Search = "https://www.linkedin.com/jobs/search/?keywords=dev&currentJobId=1";
    private static readonly IJobBoard LinkedIn = new LinkedInJobBoard(baseUrl: LinkedInJobBoard.DefaultBaseUrl);
    private static readonly IJobBoard Indeed = new IndeedJobBoard(baseUrl: IndeedJobBoard.DefaultBaseUrl);

    private static string? Goes(string url, IJobBoard board) =>
        BoardSessionRecording.Redact(new RecorderEvent { Kind = "navigate", Url = url }, url, board)?.Url;

    private static RecorderEvent? On(string page, string kind, string targetKind, ElementFingerprint target, string? value = null, string? own = null) =>
        BoardSessionRecording.Redact(
            new RecorderEvent { Kind = kind, TargetKind = targetKind, Fingerprint = target, Value = value, SelectedText = value, Checked = true, Url = own ?? page },
            page, LinkedIn);

    [TestCase(Search, "https://www.linkedin.com/jobs/search/")]
    [TestCase("https://www.linkedin.com/checkpoint/challenge/AgFtoken?x=y#z", "https://www.linkedin.com/checkpoint")]
    [TestCase("https://www.linkedin.com/in/ada-sample-123/", "https://www.linkedin.com/in")]
    [TestCase("https://ada:secret@www.linkedin.com/jobs/", "https://www.linkedin.com/jobs/")]
    [TestCase("https://accounts.google.com/o/oauth2/auth?login_hint=ada", "https://accounts.google.com/")]
    [TestCase("https://notlinkedin.com/jobs/ada", "https://notlinkedin.com/")]
    [TestCase("about:blank", null)]
    public void An_address_loses_its_query_and_a_private_page_its_path(string url, string? kept) =>
        Assert.That(Goes(url, LinkedIn), Is.EqualTo(kept));

    [Test]
    public void Indeeds_application_pages_are_its_own() =>
        Assert.That(Goes("https://smartapply.indeed.com/beta/form/resume?t=1", Indeed), Is.EqualTo("https://smartapply.indeed.com/beta/form/resume"));

    [TestCase("https://www.linkedin.com/login", null)]
    [TestCase("https://www.linkedin.com/jobs/login", null)]
    [TestCase("https://www.linkedin.com/messaging/thread/1", null)]
    [TestCase("https://accounts.google.com/signin", null)]
    [TestCase(Search, "https://accounts.google.com/gsi/button")]
    [TestCase(Search, "https://www.linkedin.com/checkpoint/frame")]
    public void Nothing_done_on_a_sign_in_or_private_page_is_kept(string page, string? own)
    {
        Assert.That(On(page, "input", "text", new() { Tag = "input" }, "secret", own), Is.Null);
        Assert.That(On(page, "click", "button", new() { Tag = "button", VisibleText = "Ada" }, own: own), Is.Null);
    }

    [Test]
    public void Typed_text_is_masked_except_in_the_job_search_boxes()
    {
        var phone = On(Search, "input", "text", new() { Tag = "input", NearbyLabelText = "Phone", VisibleText = "555" }, "555")!;
        Assert.That((phone.Masked, phone.Value, phone.Fingerprint!.VisibleText, phone.Fingerprint.NearbyLabelText), Is.EqualTo((true, (string?)null, (string?)null, "Phone")));

        var what = On(Search, "input", "text", new() { Tag = "input", AriaLabel = "Search by title, skill, or company" }, "developer")!;
        Assert.That((what.Masked, what.Value), Is.EqualTo((false, "developer")));
    }

    [TestCase("checkbox", "input")]
    [TestCase("radio", "input")]
    [TestCase("select", "select")]
    [TestCase("radio", "div")]
    public void An_answer_is_recorded_as_given_not_which(string targetKind, string tag)
    {
        var target = new ElementFingerprint { Tag = tag, Id = "veteran-yes", NearbyLabelText = "Yes, veteran", AriaLabel = tag == "select" ? "Veteran status" : "Yes, veteran", VisibleText = "Yes, veteran" };
        var kept = On(Search, "change", targetKind, target, "Yes, veteran")!;
        Assert.That(System.Text.Json.JsonSerializer.Serialize(kept), Does.Not.Contain("Yes, veteran"));
        Assert.That((kept.Masked, kept.Checked, kept.TargetKind), Is.EqualTo((true, (bool?)null, "text")));
    }

    [TestCase("Easy Apply", "Easy Apply")]
    [TestCase("Code 482913 sent to ada@example.com", "Code … sent to …")]
    [TestCase("Ada Sample.pdf", null)]
    public void A_buttons_text_is_kept_without_the_persons_details(string text, string? kept) =>
        Assert.That(On(Search, "click", "button", new() { Tag = "button", AriaRole = "button", VisibleText = text })!.Fingerprint!.VisibleText, Is.EqualTo(kept));
}
