using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace Readr.Services.Data;

// These classes mirror the database tables 1:1 (see supabase/schema.sql).
// LibraryService maps them to and from the app's own Models.
//
// user_id, created_at and updated_at are filled in by the database,
// so they are never sent on insert/update.

[Table("books")]
public class BookRow : BaseModel
{
    [PrimaryKey("id", true)]               // we create the id in the app so files can be uploaded first
    public Guid Id { get; set; }

    [Column("user_id", ignoreOnInsert: true, ignoreOnUpdate: true)]
    public Guid UserId { get; set; }

    [Column("title")]
    public string Title { get; set; } = "";

    [Column("author")]
    public string? Author { get; set; }

    [Column("link")]
    public string? Link { get; set; }

    [Column("rating")]
    public short? Rating { get; set; }

    [Column("moods")]
    public List<string> Moods { get; set; } = new();

    [Column("file_path")]
    public string? FilePath { get; set; }

    [Column("file_type")]
    public string? FileType { get; set; }            // "pdf" | "epub"

    [Column("file_name")]
    public string? FileName { get; set; }

    [Column("file_size")]
    public long FileSize { get; set; }

    [Column("cover_path")]
    public string? CoverPath { get; set; }

    [Column("position")]
    public string? Position { get; set; }            // PDF page number or EPUB CFI

    [Column("progress")]
    public float Progress { get; set; }              // 0..100

    [Column("total_pages")]
    public int TotalPages { get; set; }

    [Column("last_read_at")]
    public DateTime? LastReadAt { get; set; }

    [Column("created_at", ignoreOnInsert: true, ignoreOnUpdate: true)]
    public DateTime CreatedAt { get; set; }

    [Column("updated_at", ignoreOnInsert: true, ignoreOnUpdate: true)]
    public DateTime UpdatedAt { get; set; }
}

[Table("margin_notes")]
public class NoteRow : BaseModel
{
    [PrimaryKey("id", true)]
    public Guid Id { get; set; }

    [Column("user_id", ignoreOnInsert: true, ignoreOnUpdate: true)]
    public Guid UserId { get; set; }

    [Column("book_id")]
    public Guid BookId { get; set; }

    [Column("kind")]
    public string Kind { get; set; } = "thought";    // "quote" | "thought"

    [Column("body")]
    public string Body { get; set; } = "";

    [Column("location")]
    public string? Location { get; set; }

    [Column("page_label")]
    public string? PageLabel { get; set; }

    [Column("created_at", ignoreOnInsert: true, ignoreOnUpdate: true)]
    public DateTime CreatedAt { get; set; }

    [Column("updated_at", ignoreOnInsert: true, ignoreOnUpdate: true)]
    public DateTime UpdatedAt { get; set; }
}

[Table("reading_days")]
public class ReadingDayRow : BaseModel
{
    [PrimaryKey("user_id", false)]
    public Guid UserId { get; set; }

    [Column("day")]
    public DateOnly Day { get; set; }          // Postgres "date" ↔ "2026-11-29"
}

[Table("mood_shelves")]
public class ShelfRow : BaseModel
{
    [PrimaryKey("id", true)]
    public Guid Id { get; set; }

    [Column("user_id", ignoreOnInsert: true, ignoreOnUpdate: true)]
    public Guid UserId { get; set; }

    [Column("name")]
    public string Name { get; set; } = "";

    [Column("color")]
    public string Color { get; set; } = "#7A9E7E";     // "#RRGGBB"

    [Column("created_at", ignoreOnInsert: true, ignoreOnUpdate: true)]
    public DateTime CreatedAt { get; set; }
}
[Table("bookmarks")]
public class BookmarkRow : BaseModel
{
    [PrimaryKey("id", true)]
    public Guid Id { get; set; }

    [Column("user_id", ignoreOnInsert: true, ignoreOnUpdate: true)]
    public Guid UserId { get; set; }

    [Column("book_id")]
    public Guid BookId { get; set; }

    [Column("position")]
    public string Position { get; set; } = "";       // PDF page number or EPUB CFI

    [Column("label")]
    public string? Label { get; set; }

    [Column("created_at", ignoreOnInsert: true, ignoreOnUpdate: true)]
    public DateTime CreatedAt { get; set; }
}