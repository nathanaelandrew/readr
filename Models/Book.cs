using Readr.Services.Storage;

namespace Readr.Models;

public enum BookFormat { Pdf, Epub }

/// <summary>Reading-garden stages: Seed (just added) → Sprout (started) → Growing (halfway) → Bloom (finished).</summary>
public enum GrowthStage { Seed, Sprout, Growing, Bloom }

public enum NoteKind { Quote, Thought }

public class Book
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string Author { get; set; } = "";
    public string? Link { get; set; }
    /// <summary>Image to show: a signed link to the stored cover, or a data: URL right after upload.</summary>
    public string? CoverUrl { get; set; }

    public string FileName { get; set; } = "";
    public BookFormat Format { get; set; }
    public long FileSize { get; set; }

    /// <summary>Where the files live in Supabase Storage.</summary>
    public string? FilePath { get; set; }
    public string? CoverPath { get; set; }

    /// <summary>Where you stopped: the page number for PDFs, an EPUB CFI for EPUBs.</summary>
    public string? Position { get; set; }

    /// <summary>PDF only. EPUBs reflow, so they have no fixed pages (TotalPages = 0).</summary>
    public int TotalPages { get; set; }
    public int CurrentPage { get; set; }

    /// <summary>EPUB progress, 0–100. (PDF progress comes from the page numbers.)</summary>
    public double PercentRead { get; set; }

    /// <summary>0 = not rated yet, otherwise 1–5 stars.</summary>
    public int Rating { get; set; }

    public List<string> Moods { get; set; } = new();
    public List<MarginNote> Notes { get; set; } = new();
    public List<Bookmark> Bookmarks { get; set; } = new();

    public DateTime AddedAt { get; set; } = DateTime.Now;
    public DateTime? LastReadAt { get; set; }

    public bool HasPages => Format == BookFormat.Pdf && TotalPages > 0;

    public double Progress => HasPages
        ? Math.Clamp((double)CurrentPage / TotalPages, 0, 1)
        : Math.Clamp(PercentRead / 100, 0, 1);

    // Floor, so "100%" only shows when the book is really finished
    public int ProgressPercent => Progress >= 1 ? 100 : (int)Math.Floor(Progress * 100);

    /// <summary>"Page 12 of 240" for PDFs, "37% read" for EPUBs.</summary>
    public string PositionLabel => HasPages
        ? $"Page {Math.Max(CurrentPage, 0)} of {TotalPages}"
        : Progress <= 0 ? "Not started" : $"{ProgressPercent}% read";

    public GrowthStage Stage => Progress switch
    {
        <= 0.0 => GrowthStage.Seed,
        >= 1.0 => GrowthStage.Bloom,
        >= 0.5 => GrowthStage.Growing,
        _ => GrowthStage.Sprout
    };

    public string Status => Stage switch
    {
        GrowthStage.Seed => "To read",
        GrowthStage.Bloom => "Finished",
        _ => "Reading"
    };
}

/// <summary>A page saved with the bookmark button in the reader.</summary>
public class Bookmark
{
    public Guid Id { get; set; } = Guid.NewGuid();
    /// <summary>PDF: the page number. EPUB: the exact spot (CFI).</summary>
    public string Position { get; set; } = "";
    /// <summary>What to show, e.g. "Page 42" or "37% through".</summary>
    public string Label { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class MarginNote
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public NoteKind Kind { get; set; }
    public string Text { get; set; } = "";
    public int? Page { get; set; }
    /// <summary>Where it was saved, e.g. "p. 42" or "37%". Falls back to the page number.</summary>
    public string? Label { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public string? Where => Label ?? (Page is int p ? $"p. {p}" : null);
}

/// <summary>What the add/edit form hands back. File is null when the file wasn't replaced.</summary>
public record BookFormResult(
    string Title,
    string Author,
    string? Link,
    List<string> Moods,
    PickedBook? File);