using System.Text;
using System.Text.RegularExpressions;

namespace JobHunt.Core.Diagnostics;

/// <summary>
/// What a log line may show. The log keeps which board and what happened, never the applicant's details or anything
/// typed: an address loses its query, and text JobHunt didn't write (an exception's message) is scrubbed.
/// </summary>
public static partial class LogSafe
{
    private const int MaxMessage = 300;

    /// <summary>A page's address as scheme, host and path. The query (the search and where the applicant is looking),
    /// the fragment and a <c>user:password@</c> part are left out.</summary>
    public static string Address(string? url)
    {
        if (string.IsNullOrEmpty(url)) return "no address";
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Host.Length == 0) return "another kind of address";
        return $"{uri.Scheme}://{uri.Authority}{uri.AbsolutePath}";
    }

    /// <summary>An exception and its inner ones as type, scrubbed message and stack. Pass this to the log instead of
    /// the exception: a message can name a file (an export is named after the applicant), an address or typed text.</summary>
    public static string Error(Exception? exception)
    {
        if (exception is null) return "no exception";
        var text = new StringBuilder();
        for (var e = exception; e is not null; e = e.InnerException)
        {
            if (text.Length > 0) text.Append("\n caused by ");
            text.Append(e.GetType().FullName).Append(": ").Append(Text(e.Message));
            if (e.StackTrace is { } stack) text.Append('\n').Append(stack);
        }
        return text.ToString();
    }

    /// <summary><paramref name="text"/> with addresses cut, and file paths, e-mail addresses, quoted values and long
    /// numbers (phones, codes) replaced.</summary>
    public static string Text(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var safe = Addresses().Replace(text, m => Address(m.Value));
        safe = FilePaths().Replace(safe, "[path]");
        safe = Emails().Replace(safe, "[email]");
        safe = Quoted().Replace(safe, "[quoted]");
        safe = Numbers().Replace(safe, "[number]");
        return safe.Length <= MaxMessage ? safe : safe[..MaxMessage] + "…";
    }

    /// <summary>What a board's sign-in error is about. Its own words aren't logged: they can repeat the account's
    /// e-mail, phone or name.</summary>
    public static string SignInError(string? error)
    {
        bool Says(string word) => error?.Contains(word, StringComparison.OrdinalIgnoreCase) == true;
        if (Says("verif") || Says("captcha") || Says("code")) return "about verification";
        if (Says("password")) return "about the password";
        if (Says("mail") || Says("phone") || Says("account") || Says("user")) return "about the account";
        return "about something else";
    }

    [GeneratedRegex("""\b(?:https?|wss?|file)://[^\s"'<>`]+""", RegexOptions.IgnoreCase)]
    private static partial Regex Addresses();

    // A drive or UNC path runs to the next quote or the end of the line: file names hold spaces.
    [GeneratedRegex("""(?<![A-Za-z])(?:[A-Za-z]:[\\/](?![\\/])|\\\\)[^"'<>|*?\r\n]+""")]
    private static partial Regex FilePaths();

    [GeneratedRegex(@"[^\s""'<>()\[\],;:]+@[^\s""'<>()\[\],;:]+")]
    private static partial Regex Emails();

    // An apostrophe inside a word ("couldn't") opens nothing.
    [GeneratedRegex("""(?<![A-Za-z])'[^'\r\n]*'(?![A-Za-z])|"[^"\r\n]*"|“[^”\r\n]*”""")]
    private static partial Regex Quoted();

    [GeneratedRegex(@"\+?\(?\d(?:[\s().-]{0,2}\d){5,}")]
    private static partial Regex Numbers();
}
