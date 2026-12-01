using Microsoft.AspNetCore.Components.Forms;
using Readr.Services.Auth;
using Readr.Services.Reading;

namespace Readr.Services.Storage;

/// <summary>A picked file, read into memory, with whatever we could learn from it.</summary>
public sealed record PickedBook(string FileName, string FileType, byte[] Bytes, BookInspection Details)
{
    public byte[]? CoverJpeg => Details.CoverBase64 is { } b64 ? Convert.FromBase64String(b64) : null;
    public string SizeLabel => Bytes.Length >= 1024 * 1024
        ? $"{Bytes.Length / 1024d / 1024d:0.#} MB"
        : $"{Bytes.Length / 1024d:0} KB";
}

/// <summary>Uploads, downloads and deletes the PDF/EPUB files and their covers.</summary>
public sealed class BookFileService(Supabase.Client client, AuthService auth, ReaderInterop reader)
{
    public const string Bucket = "books";
    public const long MaxFileBytes = 50L * 1024 * 1024;   // matches the bucket limit in schema.sql

    /// <summary>Guesses the type from the file name alone ("pdf", "epub" or null).</summary>
    public static string? DetectType(string fileName) => Path.GetExtension(fileName).ToLowerInvariant() switch
    {
        ".pdf"  => "pdf",
        ".epub" => "epub",
        _       => null
    };

    /// <summary>
    /// Works out the type from the file's contents, so it still works when the name is odd
    /// (e.g. "book.epub.zip" or no extension). Falls back to the name and the browser's MIME type.
    /// </summary>
    public static string? DetectType(byte[] bytes, string fileName, string? contentType)
    {
        // Every PDF has "%PDF" at (or very near) the start
        var head = System.Text.Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 1024));
        if (head.Contains("%PDF")) return "pdf";

        // Every EPUB is a zip whose first entry is a file called "mimetype" containing "application/epub+zip"
        if (bytes.Length >= 58 && bytes[0] == 'P' && bytes[1] == 'K' && bytes[2] == 3 && bytes[3] == 4)
        {
            var header = System.Text.Encoding.ASCII.GetString(bytes, 30, 28);
            if (header == "mimetypeapplication/epub+zip") return "epub";
        }

        return DetectType(fileName) ?? contentType switch
        {
            "application/pdf"      => "pdf",
            "application/epub+zip" => "epub",
            _                      => null
        };
    }

    /// <summary>
    /// Reads a file from an &lt;InputFile&gt; and pulls out title, author, pages and cover.
    /// Title/author are null when the file has no metadata (the form then guesses from the file name).
    /// Throws <see cref="BookFileException"/> with a message you can show to the user.
    /// </summary>
    public async Task<PickedBook> PickAsync(IBrowserFile file)
    {
        if (file.Size > MaxFileBytes)
            throw new BookFileException($"That file is {file.Size / 1024 / 1024} MB. The limit is 50 MB.");

        byte[] bytes;
        await using (var stream = file.OpenReadStream(MaxFileBytes))
        using (var ms = new MemoryStream((int)file.Size))
        {
            await stream.CopyToAsync(ms);
            bytes = ms.ToArray();
        }

        var type = DetectType(bytes, file.Name, file.ContentType)
            ?? throw new BookFileException($"“{file.Name}” isn't a PDF or EPUB file.");

        var details = await reader.InspectAsync(bytes, type);

        return new PickedBook(file.Name, type, bytes, details);
    }

    /// <summary>Uploads the book file. Returns its storage path.</summary>
    public async Task<string> UploadBookAsync(Guid bookId, PickedBook picked)
    {
        var path = $"{Folder(bookId)}/{Stamp()}.{picked.FileType}";
        var contentType = picked.FileType == "pdf" ? "application/pdf" : "application/epub+zip";
        await Upload(path, picked.Bytes, contentType);
        return path;
    }

    /// <summary>Uploads a cover image (JPEG). Returns its storage path.</summary>
    public async Task<string> UploadCoverAsync(Guid bookId, byte[] jpeg)
    {
        var path = $"{Folder(bookId)}/cover-{Stamp()}.jpg";
        await Upload(path, jpeg, "image/jpeg");
        return path;
    }

    /// <summary>A temporary link to a private file (default: 1 hour).</summary>
    public Task<string> GetSignedUrlAsync(string path, int seconds = 3600)
        => client.Storage.From(Bucket).CreateSignedUrl(path, seconds);

    /// <summary>Signed links for many files at once (used for cover images on the shelf).</summary>
    public async Task<Dictionary<string, string>> GetSignedUrlsAsync(IEnumerable<string?> paths, int seconds = 60 * 60 * 24)
    {
        var list = paths.Where(p => !string.IsNullOrEmpty(p)).Distinct().Cast<string>().ToList();
        if (list.Count == 0) return new();

        var res = await client.Storage.From(Bucket).CreateSignedUrls(list, seconds);
        return (res ?? new())
            .Where(r => r.Path is not null && r.SignedUrl is not null)
            .ToDictionary(r => r.Path!, r => r.SignedUrl!);
    }

    /// <summary>Deletes files. Missing files and null paths are ignored.</summary>
    public async Task RemoveAsync(params string?[] paths)
    {
        var list = paths.Where(p => !string.IsNullOrEmpty(p)).Cast<string>().ToList();
        if (list.Count == 0) return;
        try { await client.Storage.From(Bucket).Remove(list); }
        catch (Exception ex) { Console.Error.WriteLine($"Couldn't remove files: {ex.Message}"); }
    }

    public async Task RemoveAllMineAsync(IEnumerable<string?> knownPaths)
    {
        var paths = knownPaths.Where(p => !string.IsNullOrEmpty(p)).Cast<string>().ToHashSet();
        var me = auth.UserId?.ToString();

        if (me is not null)
        {
            try
            {
                var bucket = client.Storage.From(Bucket);
                var options = new Supabase.Storage.SearchOptions { Limit = 1000 };

                // <user id>/<book id>/<file>
                foreach (var item in await bucket.List(me, options) ?? new())
                {
                    if (string.IsNullOrEmpty(item.Name)) continue;
                    if (!item.IsFolder) { paths.Add($"{me}/{item.Name}"); continue; }

                    foreach (var file in await bucket.List($"{me}/{item.Name}", options) ?? new())
                        if (!string.IsNullOrEmpty(file.Name) && !file.IsFolder)
                            paths.Add($"{me}/{item.Name}/{file.Name}");
                }
            }
            catch (Exception ex) { Console.Error.WriteLine($"Couldn't list files: {ex.Message}"); }
        }

        foreach (var chunk in paths.Chunk(100))
            await RemoveAsync(chunk);
    }

    private async Task Upload(string path, byte[] bytes, string contentType)
    {
        try
        {
            await client.Storage.From(Bucket).Upload(bytes, path, new Supabase.Storage.FileOptions
            {
                ContentType = contentType,
                CacheControl = "3600",
                Upsert = false
            }, inferContentType: false);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            throw new BookFileException(ex.Message.Contains("exceeded", StringComparison.OrdinalIgnoreCase)
                ? "That file is too large for your storage plan."
                : "The upload didn't finish. Check your connection and try again.");
        }
    }

    // Files live at <user id>/<book id>/..., which is what the storage security rules check.
    private string Folder(Guid bookId)
        => $"{auth.UserId ?? throw new BookFileException("You're signed out. Sign in again.")}/{bookId}";

    private static string Stamp() => DateTime.UtcNow.ToString("yyyyMMddHHmmss");
}

public sealed class BookFileException(string message) : Exception(message);