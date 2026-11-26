using Readr.Models;

namespace Readr.Services;

/// <summary>
/// In-memory library for the design phase. Every method here maps 1:1 to a
/// future database call (Create / Read / Update / Delete / Rate), so wiring a
/// backend later only touches this class.
/// </summary>
public class LibraryService
{
    private readonly List<Book> _books;
    private readonly HashSet<DateOnly> _readingDays = new();

    public event Action? Changed;

    public LibraryService()
    {
        _books = SampleData.Books();

        // Pretend we've read the last 6 days (but not yet today).
        for (var i = 1; i <= 6; i++) _readingDays.Add(Today.AddDays(-i));
        _readingDays.Add(Today.AddDays(-9));
    }

    // ---------- Read ----------
    public IReadOnlyList<Book> Books => _books;

    public Book? Get(Guid id) => _books.FirstOrDefault(b => b.Id == id);

    public Book? ContinueReading => _books
        .Where(b => b.Stage is GrowthStage.Sprout or GrowthStage.Growing)
        .OrderByDescending(b => b.LastReadAt ?? DateTime.MinValue)
        .FirstOrDefault();

    public int CountStage(GrowthStage stage) => _books.Count(b => b.Stage == stage);

    public int CountMood(string mood) => _books.Count(b => b.Moods.Contains(mood));

    public IEnumerable<(Book Book, MarginNote Note)> AllNotes => _books
        .SelectMany(b => b.Notes.Select(n => (Book: b, Note: n)))
        .OrderByDescending(x => x.Note.CreatedAt);

    // ---------- Create ----------
    public Book Create(BookFormResult form)
    {
        var book = new Book
        {
            Title = form.Title.Trim(),
            Author = form.Author.Trim(),
            Link = form.Link,
            Moods = form.Moods.ToList(),
            FileName = form.FileName ?? "",
            FileSize = form.FileSize,
            Format = form.Format,
            TotalPages = EstimatePages(form.FileSize, form.Format),
            AddedAt = DateTime.Now
        };
        _books.Insert(0, book);
        Notify();
        return book;
    }

    // ---------- Update ----------
    public void Update(Book book, BookFormResult form)
    {
        book.Title = form.Title.Trim();
        book.Author = form.Author.Trim();
        book.Link = form.Link;
        book.Moods = form.Moods.ToList();

        if (form.FileName is not null) // file was replaced
        {
            book.FileName = form.FileName;
            book.FileSize = form.FileSize;
            book.Format = form.Format;
            book.TotalPages = EstimatePages(form.FileSize, form.Format);
            book.CurrentPage = Math.Min(book.CurrentPage, book.TotalPages);
        }
        Notify();
    }

    public void ToggleMood(Book book, string mood)
    {
        if (!book.Moods.Remove(mood)) book.Moods.Add(mood);
        Notify();
    }

    /// <summary>Moves the bookmark and records today as a reading day. Returns the stage before the change.</summary>
    public GrowthStage SetPage(Book book, int page)
    {
        var before = book.Stage;
        book.CurrentPage = Math.Clamp(page, 0, book.TotalPages);
        book.LastReadAt = DateTime.Now;
        _readingDays.Add(Today);
        Notify();
        return before;
    }

    // ---------- Rate ----------
    public void Rate(Book book, int stars)
    {
        book.Rating = Math.Clamp(stars, 0, 5);
        Notify();
    }

    // ---------- Delete ----------
    public void Delete(Guid id)
    {
        _books.RemoveAll(b => b.Id == id);
        Notify();
    }

    // ---------- Margin notes ----------
    public void AddNote(Book book, NoteKind kind, string text, int? page)
    {
        book.Notes.Insert(0, new MarginNote { Kind = kind, Text = text.Trim(), Page = page });
        Notify();
    }

    public void DeleteNote(Book book, Guid noteId)
    {
        book.Notes.RemoveAll(n => n.Id == noteId);
        Notify();
    }

    // ---------- Reading streak ----------
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    public bool ReadToday => _readingDays.Contains(Today);

    public int Streak
    {
        get
        {
            var day = ReadToday ? Today : Today.AddDays(-1);
            var count = 0;
            while (_readingDays.Contains(day)) { count++; day = day.AddDays(-1); }
            return count;
        }
    }

    public IReadOnlyList<(DateOnly Day, bool Read)> LastSevenDays => Enumerable.Range(0, 7)
        .Select(i => Today.AddDays(i - 6))
        .Select(d => (Day: d, Read: _readingDays.Contains(d)))
        .ToList();

    // Placeholder until pdf.js / epub.js report the real page count.
    private static int EstimatePages(long bytes, BookFormat format)
    {
        var perPage = format == BookFormat.Pdf ? 40_000 : 3_000;
        return (int)Math.Clamp(bytes / perPage, 60, 900);
    }

    private void Notify() => Changed?.Invoke();
}
