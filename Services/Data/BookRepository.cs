using Supabase.Postgrest;
using Supabase.Postgrest.Interfaces;
using static Supabase.Postgrest.Constants;

namespace Readr.Services.Data;

/// <summary>
/// Every database call the app makes. Row Level Security on the server makes sure
/// each query only ever touches the signed-in user's rows, so no user filter is needed here.
/// </summary>
public sealed class BookRepository(Supabase.Client client)
{
    // ---------- Books ----------

    public async Task<List<BookRow>> GetBooksAsync()
    {
        var res = await client.From<BookRow>()
            .Order("created_at", Ordering.Descending)
            .Get();
        return res.Models;
    }

    public async Task<BookRow?> GetBookAsync(Guid id)
    {
        var res = await client.From<BookRow>()
            .Filter("id", Operator.Equals, id.ToString())
            .Get();
        return res.Models.FirstOrDefault();
    }

    public async Task<BookRow> InsertBookAsync(BookRow row)
    {
        if (row.Id == Guid.Empty) row.Id = Guid.NewGuid();
        var res = await client.From<BookRow>()
            .Insert(row, new QueryOptions { Returning = QueryOptions.ReturnType.Representation });
        return res.Model ?? row;
    }

    /// <summary>Saves everything you can edit: details, moods, file, cover and (when the file changes) the position.</summary>
    public async Task UpdateBookAsync(BookRow row)
    {
        await client.From<BookRow>()
            .Filter("id", Operator.Equals, row.Id.ToString())
            .Set(b => b.Title, row.Title)
            .Set(b => b.Author!, row.Author)
            .Set(b => b.Link!, row.Link)
            .Set(b => b.Moods, row.Moods)
            .Set(b => b.FilePath!, row.FilePath)
            .Set(b => b.FileType!, row.FileType)
            .Set(b => b.FileName!, row.FileName)
            .Set(b => b.FileSize, row.FileSize)
            .Set(b => b.CoverPath!, row.CoverPath)
            .Set(b => b.TotalPages, row.TotalPages)
            .Set(b => b.Position!, row.Position)
            .Set(b => b.Progress, row.Progress)
            .Update();
    }

    /// <summary>Just the mood tags.</summary>
    public async Task SetMoodsAsync(Guid id, List<string> moods)
    {
        await client.From<BookRow>()
            .Filter("id", Operator.Equals, id.ToString())
            .Set(b => b.Moods, moods)
            .Update();
    }

    /// <summary>rating: 1-5, or null to clear.</summary>
    public async Task SetRatingAsync(Guid id, int? rating)
    {
        if (rating is < 1 or > 5) throw new ArgumentOutOfRangeException(nameof(rating));
        await client.From<BookRow>()
            .Filter("id", Operator.Equals, id.ToString())
            .Set(b => b.Rating!, rating is null ? null : (short)rating.Value)
            .Update();
    }

    public async Task SaveProgressAsync(Guid id, string? position, double progress, int totalPages)
    {
        await client.From<BookRow>()
            .Filter("id", Operator.Equals, id.ToString())
            .Set(b => b.Position!, position)
            .Set(b => b.Progress, (float)Math.Clamp(progress, 0, 100))
            .Set(b => b.TotalPages, totalPages)
            .Set(b => b.LastReadAt!, DateTime.UtcNow)
            .Update();
    }

    public async Task DeleteBookAsync(Guid id)
    {
        // margin_notes are removed by the database (on delete cascade)
        await client.From<BookRow>()
            .Filter("id", Operator.Equals, id.ToString())
            .Delete();
    }

    // ---------- Margin notes ----------

    public async Task<List<NoteRow>> GetNotesAsync(Guid? bookId = null)
    {
        IPostgrestTable<NoteRow> query = client.From<NoteRow>().Order("created_at", Ordering.Descending);
        if (bookId is not null)
            query = query.Filter("book_id", Operator.Equals, bookId.Value.ToString());
        var res = await query.Get();
        return res.Models;
    }

    public async Task<NoteRow> AddNoteAsync(NoteRow row)
    {
        if (row.Id == Guid.Empty) row.Id = Guid.NewGuid();
        var res = await client.From<NoteRow>()
            .Insert(row, new QueryOptions { Returning = QueryOptions.ReturnType.Representation });
        return res.Model ?? row;
    }

    public async Task UpdateNoteAsync(Guid id, string body)
    {
        await client.From<NoteRow>()
            .Filter("id", Operator.Equals, id.ToString())
            .Set(n => n.Body, body)
            .Update();
    }

    public async Task DeleteNoteAsync(Guid id)
    {
        await client.From<NoteRow>()
            .Filter("id", Operator.Equals, id.ToString())
            .Delete();
    }

    // ---------- Custom mood shelves ----------

    public async Task<List<ShelfRow>> GetShelvesAsync()
    {
        var res = await client.From<ShelfRow>()
            .Order("created_at", Ordering.Ascending)
            .Get();
        return res.Models;
    }

    public async Task<ShelfRow> InsertShelfAsync(ShelfRow row)
    {
        if (row.Id == Guid.Empty) row.Id = Guid.NewGuid();
        var res = await client.From<ShelfRow>()
            .Insert(row, new QueryOptions { Returning = QueryOptions.ReturnType.Representation });
        return res.Model ?? row;
    }

    /// <summary>Renames/recolours the shelf and moves every book on it to the new name (one database step).</summary>
    public Task UpdateShelfAsync(Guid id, string name, string color)
        => client.Rpc("update_mood_shelf", new Dictionary<string, object>
        {
            ["shelf_id"] = id.ToString(),
            ["new_name"] = name,
            ["new_color"] = color
        });

    /// <summary>Deletes the shelf and takes it off every book (the books stay).</summary>
    public Task DeleteShelfAsync(Guid id)
        => client.Rpc("delete_mood_shelf", new Dictionary<string, object> { ["shelf_id"] = id.ToString() });
        
    // ---------- Bookmarks ----------

    public async Task<List<BookmarkRow>> GetBookmarksAsync()
    {
        var res = await client.From<BookmarkRow>()
            .Order("created_at", Ordering.Descending)
            .Get();
        return res.Models;
    }

    public async Task AddBookmarkAsync(BookmarkRow row)
    {
        if (row.Id == Guid.Empty) row.Id = Guid.NewGuid();
        await client.From<BookmarkRow>().Insert(row);
    }

    public async Task DeleteBookmarkAsync(Guid id)
    {
        await client.From<BookmarkRow>()
            .Filter("id", Operator.Equals, id.ToString())
            .Delete();
    }

    // ---------- Reading streak ----------

    /// <summary>Marks today as a reading day. Safe to call many times a day.</summary>
    public Task LogReadingDayAsync(string timeZone = "Asia/Manila")
        => client.Rpc("log_reading_day", new Dictionary<string, object> { ["tz"] = timeZone });

    public async Task<List<DateOnly>> GetReadingDaysAsync(int lastDays = 120)
    {
        var since = DateOnly.FromDateTime(DateTime.Today.AddDays(-lastDays)).ToString("yyyy-MM-dd");
        var res = await client.From<ReadingDayRow>()
            .Filter("day", Operator.GreaterThanOrEqual, since)
            .Order("day", Ordering.Descending)
            .Get();
        return res.Models.Select(r => r.Day).ToList();
    }

    /// <summary>Consecutive days read, counting back from today (or yesterday, so the streak survives until you read today).</summary>
    public static int CalculateStreak(IEnumerable<DateOnly> days, DateOnly today)
    {
        var set = days.ToHashSet();
        var cursor = set.Contains(today) ? today : today.AddDays(-1);
        var streak = 0;
        while (set.Contains(cursor)) { streak++; cursor = cursor.AddDays(-1); }
        return streak;
    }
}