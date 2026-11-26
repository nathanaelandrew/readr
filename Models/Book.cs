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
    public string? CoverUrl { get; set; }

    public string FileName { get; set; } = "";
    public BookFormat Format { get; set; }
    public long FileSize { get; set; }

    public int TotalPages { get; set; } = 300;
    public int CurrentPage { get; set; }

    /// <summary>0 = not rated yet, otherwise 1–5 stars.</summary>
    public int Rating { get; set; }

    public List<string> Moods { get; set; } = new();
    public List<MarginNote> Notes { get; set; } = new();

    public DateTime AddedAt { get; set; } = DateTime.Now;
    public DateTime? LastReadAt { get; set; }

    public double Progress => TotalPages <= 0 ? 0 : Math.Clamp((double)CurrentPage / TotalPages, 0, 1);
    public int ProgressPercent => (int)Math.Round(Progress * 100);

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

public class MarginNote
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public NoteKind Kind { get; set; }
    public string Text { get; set; } = "";
    public int? Page { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>What the add/edit form hands back. FileName is null when the file wasn't replaced.</summary>
public record BookFormResult(
    string Title,
    string Author,
    string? Link,
    List<string> Moods,
    string? FileName,
    long FileSize,
    BookFormat Format);
