namespace Readr.Tests;

/// <summary>Book links are shown with the site's name and the kind of page.</summary>
public class LinkInfoTests
{
    [Theory]
    [InlineData("https://www.goodreads.com/book/show/5907.The_Hobbit", "Goodreads", "Reviews")]
    [InlineData("https://books.google.com.ph/books?id=abc", "Google Books", "Book info")]
    [InlineData("https://www.amazon.co.uk/dp/0261103342", "Amazon", "Store")]
    [InlineData("https://shopee.ph/some-book-i.1.2", "Shopee", "Store")]
    [InlineData("https://www.gutenberg.org/ebooks/1342", "Project Gutenberg", "Free ebook")]
    public void Known_sites_get_their_real_name(string url, string site, string kind)
    {
        var info = LinkInfo.From(url);
        Assert.NotNull(info);
        Assert.Equal(site, info.SiteName);
        Assert.Equal(kind, info.Kind);
    }

    [Fact]
    public void Www_is_dropped_from_the_host()
    {
        Assert.Equal("goodreads.com", LinkInfo.From("https://www.goodreads.com/")!.Host);
    }

    [Fact]
    public void Links_typed_without_https_still_work()
    {
        var info = LinkInfo.From("goodreads.com/book/show/1");
        Assert.NotNull(info);
        Assert.StartsWith("https://goodreads.com/", info.Url);
    }

    [Fact]
    public void Other_sites_get_a_tidy_name_from_the_address()
    {
        var info = LinkInfo.From("https://my-book-blog.com/review");
        Assert.Equal("My Book Blog", info!.SiteName);
        Assert.Equal("Website", info.Kind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("hello")]
    public void Text_that_isnt_a_link_gives_nothing(string? text)
    {
        Assert.Null(LinkInfo.From(text));
    }

    [Fact]
    public void Icon_comes_from_the_site_host()
    {
        Assert.Contains("goodreads.com", LinkInfo.From("goodreads.com")!.IconUrl);
    }
}