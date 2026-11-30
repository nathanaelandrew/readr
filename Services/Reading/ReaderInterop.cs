using Microsoft.JSInterop;

namespace Readr.Services.Reading;

public sealed record BookInspection(string? Title, string? Author, int PageCount, string? CoverBase64);

public sealed record ReaderReady(int TotalPages);

/// <param name="Position">PDF: page number as text. EPUB: CFI string. Save this to resume later.</param>
/// <param name="Percent">0-100. EPUB: null until the book has been scanned (a second or two).</param>
/// <param name="Label">Ready-to-show text, e.g. "p. 12 of 240" or "37%".</param>
public sealed record ReaderLocation(string Position, double? Percent, int Page, int TotalPages, string Label);

public sealed record ReaderSelection(string Text, string Position, string Label);

/// <summary>Loads wwwroot/js/reader.js once and exposes it to C#.</summary>
public sealed class ReaderInterop(IJSRuntime js) : IAsyncDisposable
{
    private Task<IJSObjectReference>? _module;

    private Task<IJSObjectReference> Module =>
        _module ??= js.InvokeAsync<IJSObjectReference>("import", "./js/reader.js").AsTask();

    /// <summary>Reads title, author, page count and a cover (JPEG, base64) from a PDF or EPUB.</summary>
    public async Task<BookInspection> InspectAsync(byte[] bytes, string fileType)
    {
        var module = await Module;
        using var stream = new MemoryStream(bytes, writable: false);
        using var streamRef = new DotNetStreamReference(stream, leaveOpen: false);
        return await module.InvokeAsync<BookInspection>("inspectBook", streamRef, fileType);
    }

    internal async Task<IJSObjectReference> OpenAsync(
        Microsoft.AspNetCore.Components.ElementReference host,
        object callbacks,
        string fileType, string url, string? position, string theme, int fontScale)
    {
        var module = await Module;
        return await module.InvokeAsync<IJSObjectReference>("openReader", host, callbacks,
            new { type = fileType, url, position, theme, fontScale });
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is { IsCompletedSuccessfully: true })
        {
            try { await (await _module).DisposeAsync(); } catch (JSDisconnectedException) { }
        }
    }
}