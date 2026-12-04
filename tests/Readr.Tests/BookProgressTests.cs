namespace Readr.Tests;

/// <summary>How far through a book you are, and which garden stage that makes it.</summary>
public class BookProgressTests
{
    private static Book Pdf(int page, int total) =>
        new() { Format = BookFormat.Pdf, CurrentPage = page, TotalPages = total };

    private static Book Epub(double percent) =>
        new() { Format = BookFormat.Epub, PercentRead = percent };

    [Theory]
    [InlineData(0, GrowthStage.Seed)]
    [InlineData(1, GrowthStage.Sprout)]
    [InlineData(99, GrowthStage.Sprout)]
    [InlineData(100, GrowthStage.Growing)]
    [InlineData(199, GrowthStage.Growing)]
    [InlineData(200, GrowthStage.Bloom)]
    public void Pdf_stage_follows_the_page(int page, GrowthStage expected)
    {
        Assert.Equal(expected, Pdf(page, 200).Stage);
    }

    [Fact]
    public void Percent_is_rounded_down_so_100_only_shows_when_finished()
    {
        Assert.Equal(99, Pdf(199, 200).ProgressPercent);    // 99.5% read
        Assert.Equal(100, Pdf(200, 200).ProgressPercent);
    }

    [Fact]
    public void Pdf_label_shows_the_page()
    {
        Assert.Equal("Page 12 of 240", Pdf(12, 240).PositionLabel);
    }

    [Fact]
    public void Epub_uses_the_percentage()
    {
        var book = Epub(37.6);
        Assert.Equal(37, book.ProgressPercent);
        Assert.Equal("37% read", book.PositionLabel);
        Assert.Equal(GrowthStage.Sprout, book.Stage);
    }

    [Fact]
    public void Unopened_epub_is_a_seed()
    {
        var book = Epub(0);
        Assert.Equal(GrowthStage.Seed, book.Stage);
        Assert.Equal("Not started", book.PositionLabel);
    }

    [Fact]
    public void Finished_epub_blooms()
    {
        Assert.Equal(GrowthStage.Bloom, Epub(100).Stage);
    }
}