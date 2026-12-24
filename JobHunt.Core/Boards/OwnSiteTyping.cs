using System.Text.Json;
using AutoWebNav;

namespace JobHunt.Core.Boards;

/// <summary>The field that has the focus isn't on the board's own site, so nothing was typed.</summary>
public sealed class OffBoardException() : InvalidOperationException("The focused field isn't on the board's own site.");

/// <summary>
/// The surface a sign-in types a saved e-mail and password through. Before any text goes to the page it
/// reads where the focus really is, and types only into a field on the board's own hosts: not into a
/// page the view wandered to, and not into a frame from another site.
/// </summary>
internal sealed class OwnSiteTyping(IBrowserSurface inner, string signInUrl) : IBrowserSurface
{
    /// <summary>The top page, and the focused field with the address of the document it is in. A frame
    /// that can't be read (another origin) gives no address, and an about: frame has its parent's.</summary>
    internal const string FocusScript = """
        (function () {
          var doc = document, at = location.href, el = doc.activeElement;
          while (el) {
            if (el.tagName === 'IFRAME' || el.tagName === 'FRAME') {
              try { doc = el.contentDocument; el = doc.activeElement; } catch (e) { return JSON.stringify({ top: location.href }); }
              if (doc.location.protocol !== 'about:') at = doc.location.href;
              continue;
            }
            if (el.shadowRoot && el.shadowRoot.activeElement) { el = el.shadowRoot.activeElement; continue; }
            break;
          }
          return JSON.stringify({ top: location.href, focus: at, tag: el ? el.tagName : '' });
        })()
        """;

    private sealed record Focus(string? Top, [property: System.Text.Json.Serialization.JsonPropertyName("focus")] string? At, string? Tag);

    public async Task TypeTextAsync(string text, CancellationToken ct)
    {
        var raw = await inner.EvalAsync(FocusScript, ct);
        Focus? focus;
        try { focus = JsonSerializer.Deserialize<Focus>(raw, JsonSerializerOptions.Web); }
        catch (JsonException) { focus = null; }
        if (focus is not { Tag: "INPUT" }
            || !BoardSites.IsOnSite(focus.Top, signInUrl) || !BoardSites.IsOnSite(focus.At, signInUrl))
            throw new OffBoardException();
        await inner.TypeTextAsync(text, ct);
    }

    public string CurrentUrl => inner.CurrentUrl;
    public Task NavigateAsync(string url, CancellationToken ct) => inner.NavigateAsync(url, ct);
    public Task<string> EvalAsync(string script, CancellationToken ct) => inner.EvalAsync(script, ct);
    public Task InjectFileAsync(string filePath, string elementJs, CancellationToken ct) => inner.InjectFileAsync(filePath, elementJs, ct);
    public Task ClickAtPointAsync(double x, double y, CancellationToken ct) => inner.ClickAtPointAsync(x, y, ct);
    public Task PressEnterAsync(CancellationToken ct) => inner.PressEnterAsync(ct);
    public Task<double> SetZoomAsync(double factor, CancellationToken ct) => inner.SetZoomAsync(factor, ct);

    /// <summary>What the person is told when the typing was refused.</summary>
    public static SignInResult Refused(string board) =>
        new(SignInStatus.Failed, $"JobHunt types your saved e-mail and password only on {board}'s own pages. Sign in in the {board} pane yourself.");
}
