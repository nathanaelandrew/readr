using System.Text;
using Readr.Services.Storage;

namespace Readr.Tests;

/// <summary>Uploads are recognised by their contents, not just their names.</summary>
public class FileTypeTests
{
    private static readonly byte[] Nothing = new byte[64];

    [Fact]
    public void Pdf_is_recognised_by_its_contents_even_with_a_wrong_name()
    {
        var bytes = Encoding.ASCII.GetBytes("%PDF-1.7\n%âãÏÓ\n1 0 obj");
        Assert.Equal("pdf", BookFileService.DetectType(bytes, "download.bin", null));
    }

    [Fact]
    public void Epub_is_recognised_by_its_zip_header()
    {
        // A zip "local file header" is 30 bytes, then the first file name ("mimetype") and its contents
        var bytes = new byte[30]
            .Concat(Encoding.ASCII.GetBytes("mimetypeapplication/epub+zip"))
            .ToArray();
        bytes[0] = (byte)'P'; bytes[1] = (byte)'K'; bytes[2] = 3; bytes[3] = 4;

        Assert.Equal("epub", BookFileService.DetectType(bytes, "book.zip", null));
    }

    [Theory]
    [InlineData("The Hobbit.PDF", "pdf")]
    [InlineData("the-hobbit.epub", "epub")]
    [InlineData("notes.docx", null)]
    public void Falls_back_to_the_file_name(string name, string? expected)
    {
        Assert.Equal(expected, BookFileService.DetectType(Nothing, name, null));
    }

    [Fact]
    public void Falls_back_to_the_browser_file_type()
    {
        Assert.Equal("epub", BookFileService.DetectType(Nothing, "book", "application/epub+zip"));
    }

    [Fact]
    public void Anything_else_is_rejected()
    {
        Assert.Null(BookFileService.DetectType(Nothing, "photo.jpg", "image/jpeg"));
    }
}