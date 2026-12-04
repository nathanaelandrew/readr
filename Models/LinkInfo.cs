namespace Readr.Models;

/// <summary>
/// A friendly description of a book link: which site it is, what kind of page, and its icon.
/// Worked out from the address alone (a browser app can't read other sites' pages).
/// </summary>
public sealed record LinkInfo(string Url, string Host, string SiteName, string Kind, string IconUrl)
{
    private static readonly (string Host, string Name, string Kind)[] KnownSites =
    {
        ("goodreads.com", "Goodreads", "Reviews"),
        ("thestorygraph.com", "The StoryGraph", "Reviews"),
        ("librarything.com", "LibraryThing", "Reviews"),
        ("books.google.", "Google Books", "Book info"),
        ("play.google.com", "Google Play Books", "Store"),
        ("openlibrary.org", "Open Library", "Library"),
        ("archive.org", "Internet Archive", "Library"),
        ("gutenberg.org", "Project Gutenberg", "Free ebook"),
        ("wikipedia.org", "Wikipedia", "Article"),
        ("amazon.", "Amazon", "Store"),
        ("audible.", "Audible", "Audiobook"),
        ("kobo.com", "Kobo", "Store"),
        ("books.apple.com", "Apple Books", "Store"),
        ("barnesandnoble.com", "Barnes & Noble", "Store"),
        ("bookshop.org", "Bookshop.org", "Store"),
        ("bookdepository.com", "Book Depository", "Store"),
        ("fullybookedonline.com", "Fully Booked", "Store"),
        ("nationalbookstore.com", "National Book Store", "Store"),
        ("shopee.", "Shopee", "Store"),
        ("lazada.", "Lazada", "Store"),
        ("wattpad.com", "Wattpad", "Story"),
        ("scribd.com", "Scribd", "Library"),
    };

    /// <summary>Null if the text isn't a web address. "goodreads.com/book/123" works too.</summary>
    public static LinkInfo? From(string? text)
    {
        var candidate = text?.Trim();
        if (string.IsNullOrEmpty(candidate)) return null;
        if (!candidate.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !candidate.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            candidate = "https://" + candidate;

        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri) || !uri.Host.Contains('.')) return null;

        var host = uri.Host.ToLowerInvariant();
        if (host.StartsWith("www.")) host = host[4..];

        var known = KnownSites.FirstOrDefault(s => host == s.Host || host.EndsWith("." + s.Host) || (s.Host.EndsWith('.') && (host.StartsWith(s.Host) || host.Contains("." + s.Host))));
        var name = known.Name ?? NiceName(host);
        var kind = known.Kind ?? "Website";

        return new LinkInfo(uri.ToString(), host, name, kind, $"https://icons.duckduckgo.com/ip3/{host}.ico");
    }

    /// <summary>"my-book-blog.com" → "My Book Blog".</summary>
    private static string NiceName(string host)
    {
        var parts = host.Split('.');
        var main = parts.Length >= 2 ? parts[^2] : parts[0];
        if (main.Length <= 3 && parts.Length >= 3) main = parts[^3];     // e.g. "something.co.uk"
        var words = main.Split('-', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => char.ToUpperInvariant(w[0]) + w[1..]);
        return string.Join(' ', words);
    }
}