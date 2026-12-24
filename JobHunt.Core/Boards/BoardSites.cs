using System.Net;

namespace JobHunt.Core.Boards;

/// <summary>Which addresses are a board's own, and which are a board's real site.</summary>
public static class BoardSites
{
    /// <summary>The real sites of the boards, each with every host under it.</summary>
    private static readonly string[] RealDomains = ["indeed.com", "linkedin.com", "lnkd.in"];

    /// <summary>True when <paramref name="url"/> is on a real board's site, a stand-in board's or not.</summary>
    public static bool IsRealSite(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var parsed) && RealDomainOf(parsed.IdnHost) is not null;

    /// <summary>
    /// On <paramref name="home"/>'s own host or, for a real board, another host under its domain
    /// (smartapply.indeed.com), over the same scheme and port. A stand-in is one host only. The parsed
    /// host is compared: a prefix check would let "linkedin.com.evil.example" through.
    /// </summary>
    public static bool IsOnSite(Uri url, Uri home)
    {
        if (url.Scheme != home.Scheme || url.Port != home.Port) return false;
        if (url.Host.Equals(home.Host, StringComparison.OrdinalIgnoreCase)) return true;
        if (IPAddress.TryParse(home.Host, out _)) return false;
        return RealDomainOf(home.Host) is { } domain && url.Host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsOnSite(string? url, string home) =>
        Uri.TryCreate(url, UriKind.Absolute, out var page) && Uri.TryCreate(home, UriKind.Absolute, out var site)
        && IsOnSite(page, site);

    private static string? RealDomainOf(string host)
    {
        host = host.TrimEnd('.');
        return RealDomains.FirstOrDefault(d => host.Equals(d, StringComparison.OrdinalIgnoreCase)
            || host.EndsWith("." + d, StringComparison.OrdinalIgnoreCase));
    }
}
