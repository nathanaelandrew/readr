using Readr.Models;
using Readr.Services.Auth;
using Readr.Services.Data;
using Readr.Services.Reading;
using Readr.Services.Storage;

namespace Readr.Services;

/// <summary>Shown to the user as-is when something can't be saved.</summary>
public sealed class LibraryException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// The signed-in user's library. Books, notes and reading days are loaded once from Supabase
/// and kept in memory, so pages can read them instantly. Every change is saved to the database:
/// small ones (rating, moods, notes) update the screen first and undo themselves if saving fails.
/// </summary>
public class LibraryService
{
    private readonly BookRepository _repo;
    private readonly BookFileService _files;
    private readonly AuthService _auth;
    private readonly UiState _ui;

    private List<Book> _books = new();
    private HashSet<DateOnly> _readingDays = new();
    private List<Mood> _customShelves = new();
    private List<Mood> _shelves = Moods.BuiltIn.ToList();
    private Task? _loading;
    private Guid? _loadedFor;

    private readonly Dictionary<Guid, CancellationTokenSource> _pendingSaves = new();
    private readonly Dictionary<Guid, Func<Task>> _pendingSaveActions = new();

    // Books and notes that were removed but can still be brought back with "Undo"
    private readonly Dictionary<Guid, CancellationTokenSource> _pendingRemovals = new();

    /// <summary>How long the "Undo" button stays on screen.</summary>
    private const int UndoMs = 6000;

    public event Action? Changed;

    public LibraryService(BookRepository repo, BookFileService files, AuthService auth, UiState ui)
    {
        _repo = repo;
        _files = files;
        _auth = auth;
        _ui = ui;

        // Someone signed out, or a different account signed in: forget the old library.
        _auth.Changed += () =>
        {
            if (_auth.UserId != _loadedFor) Reset();
        };
    }

    // =====================================================================
    // Loading
    // =====================================================================

    public bool IsLoaded { get; private set; }
    public string? LoadError { get; private set; }

    /// <summary>Loads the library the first time it's needed. Safe to call from every page.</summary>
    public Task EnsureLoadedAsync() => IsLoaded ? Task.CompletedTask : _loading ??= LoadAsync();

    public Task ReloadAsync()
    {
        Reset();
        return EnsureLoadedAsync();
    }

    private async Task LoadAsync()
    {
        LoadError = null;
        try
        {
            var booksTask = _repo.GetBooksAsync();
            var notesTask = _repo.GetNotesAsync();
            var daysTask = _repo.GetReadingDaysAsync(60);
            var shelvesTask = LoadShelvesAsync();
            var bookmarksTask = LoadBookmarksAsync();
            await Task.WhenAll(booksTask, notesTask, daysTask, shelvesTask, bookmarksTask);

            var notesByBook = notesTask.Result
                .GroupBy(n => n.BookId)
                .ToDictionary(g => g.Key, g => g.Select(ToNote).ToList());

            _books = booksTask.Result
                .Select(r => ToBook(r, notesByBook.GetValueOrDefault(r.Id) ?? new()))
                .ToList();
            foreach (var group in bookmarksTask.Result.GroupBy(r => r.BookId))
                if (_books.FirstOrDefault(b => b.Id == group.Key) is { } owner)
                    owner.Bookmarks = group.Select(ToBookmark).ToList();
            _readingDays = daysTask.Result.ToHashSet();
            SetCustomShelves(shelvesTask.Result);
            _loadedFor = _auth.UserId;
            IsLoaded = true;
            Notify();

            _ = LoadCoversAsync(_books);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            LoadError = "We couldn't load your library. Check your connection and try again.";
            _loading = null;
            Notify();
        }
    }

    /// <summary>Covers are private files, so each one needs a signed link.</summary>
    private async Task LoadCoversAsync(IEnumerable<Book> books)
    {
        var needing = books.Where(b => b.CoverPath is not null).ToList();
        if (needing.Count == 0) return;
        try
        {
            var urls = await _files.GetSignedUrlsAsync(needing.Select(b => b.CoverPath), seconds: 60 * 60 * 24 * 7);
            foreach (var b in needing)
                if (urls.TryGetValue(b.CoverPath!, out var url)) b.CoverUrl = url;
            Notify();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Covers: {ex.Message}");   // the generated covers still show
        }
    }

    private void Reset()
    {
        foreach (var cts in _pendingSaves.Values) cts.Cancel();
        foreach (var cts in _pendingRemovals.Values) cts.Cancel();
        _pendingSaves.Clear();
        _pendingSaveActions.Clear();
        _pendingRemovals.Clear();
        _books = new();
        _readingDays = new();
        SetCustomShelves(new());
        _loading = null;
        _loadedFor = null;
        IsLoaded = false;
        LoadError = null;
        Notify();
    }

    // =====================================================================
    // Read
    // =====================================================================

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

    /// <summary>A temporary link to the book's file, for the reader.</summary>
    public async Task<string> GetFileUrlAsync(Book book)
    {
        if (book.FilePath is null) throw new LibraryException("This book has no file. Edit it to upload one.");
        try { return await _files.GetSignedUrlAsync(book.FilePath, seconds: 60 * 60 * 6); }
        catch (Exception ex) { throw new LibraryException("We couldn't fetch the file. Check your connection and try again.", ex); }
    }
    
    // =====================================================================
    // Mood shelves (the built-in ones plus the user's own)
    // =====================================================================

    /// <summary>Every shelf, built-in first, then the user's own in the order they were made.</summary>
    public IReadOnlyList<Mood> Shelves => _shelves;

    public Mood GetMood(string name) =>
        _shelves.FirstOrDefault(m => m.Name == name) ?? Moods.Fallback(name);

    /// <summary>A book's flower takes the colour of its first shelf, so the garden looks varied.</summary>
    public FlowerPalette FlowerFor(Book book) =>
        book.Moods.Count > 0 ? GetMood(book.Moods[0]).Flower : FlowerColors.Default;

    /// <summary>Why a shelf name can't be used, or null if it's fine.</summary>
    public string? CheckShelfName(string name, Mood? editing = null)
    {
        name = name.Trim();
        if (name.Length == 0) return "Give your shelf a name.";
        if (name.Length > Moods.MaxNameLength) return $"Keep it under {Moods.MaxNameLength} characters.";
        if (_shelves.Any(m => m != editing && string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase)))
            return $"You already have a shelf called {name}.";
        if (editing is null && _customShelves.Count >= Moods.MaxCustomShelves)
            return $"You can have up to {Moods.MaxCustomShelves} of your own shelves.";
        return null;
    }

    public async Task<Mood> CreateShelfAsync(string name, string color)
    {
        name = name.Trim();
        color = ColorMath.Normalize(color);
        if (CheckShelfName(name) is { } problem) throw new LibraryException(problem);

        try
        {
            var row = await _repo.InsertShelfAsync(new ShelfRow { Id = Guid.NewGuid(), Name = name, Color = color });
            var shelf = Mood.FromColor(row.Name, row.Color, row.Id);
            SetCustomShelves(_customShelves.Append(shelf).ToList());
            Notify();
            return shelf;
        }
        catch (Exception ex) { throw ShelfError(ex, name); }
    }

    /// <summary>Renames and/or recolours one of the user's shelves. Books on it move to the new name.</summary>
    public async Task<Mood> UpdateShelfAsync(Mood shelf, string name, string color)
    {
        if (shelf.Id is not Guid id) throw new LibraryException("The built-in shelves can't be changed.");
        name = name.Trim();
        color = ColorMath.Normalize(color);
        if (CheckShelfName(name, shelf) is { } problem) throw new LibraryException(problem);

        try { await _repo.UpdateShelfAsync(id, name, color); }
        catch (Exception ex) { throw ShelfError(ex, name); }

        var updated = Mood.FromColor(name, color, id);
        SetCustomShelves(_customShelves.Select(m => m.Id == id ? updated : m).ToList());
        if (shelf.Name != name)
            foreach (var book in _books)
            {
                var i = book.Moods.IndexOf(shelf.Name);
                if (i >= 0) book.Moods[i] = name;
            }
        Notify();
        return updated;
    }

    /// <summary>Deletes one of the user's shelves. The books stay; they're just taken off it.</summary>
    public async Task DeleteShelfAsync(Mood shelf)
    {
        if (shelf.Id is not Guid id) throw new LibraryException("The built-in shelves can't be deleted.");

        try { await _repo.DeleteShelfAsync(id); }
        catch (Exception ex) { throw ShelfError(ex, shelf.Name); }

        SetCustomShelves(_customShelves.Where(m => m.Id != id).ToList());
        foreach (var book in _books) book.Moods.Remove(shelf.Name);
        Notify();
    }

    private async Task<List<Mood>> LoadShelvesAsync()
    {
        try
        {
            var rows = await _repo.GetShelvesAsync();
            return rows.Select(r => Mood.FromColor(r.Name, r.Color, r.Id)).ToList();
        }
        catch (Exception ex)
        {
            // e.g. the mood_shelves table hasn't been created yet: the built-in shelves still work
            Console.Error.WriteLine($"Custom shelves: {ex.Message}");
            return new();
        }
    }

    private void SetCustomShelves(List<Mood> custom)
    {
        _customShelves = custom;
        _shelves = Moods.BuiltIn.Concat(custom).ToList();
    }

    private static LibraryException ShelfError(Exception ex, string name)
    {
        Console.Error.WriteLine(ex);
        if (ex is LibraryException le) return le;
        return ex.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase) || ex.Message.Contains("23505")
            ? new LibraryException($"You already have a shelf called {name}.", ex)
            : new LibraryException("We couldn't save your shelf. Check your connection and try again.", ex);
    }

    // =====================================================================
    // Create
    // =====================================================================

    public async Task<Book> CreateAsync(BookFormResult form)
    {
        var picked = form.File ?? throw new LibraryException("Choose a PDF or EPUB file to plant.");
        var id = Guid.NewGuid();
        string? filePath = null, coverPath = null;

        try
        {
            filePath = await _files.UploadBookAsync(id, picked);
            coverPath = await TryUploadCoverAsync(id, picked);

            var row = new BookRow
            {
                Id = id,
                Title = form.Title.Trim(),
                Author = NullIfEmpty(form.Author),
                Link = form.Link,
                Moods = form.Moods.ToList(),
                FilePath = filePath,
                FileType = picked.FileType,
                FileName = picked.FileName,
                FileSize = picked.Bytes.LongLength,
                CoverPath = coverPath,
                TotalPages = picked.Details.PageCount,
            };
            row = await _repo.InsertBookAsync(row);

            var book = ToBook(row, new());
            book.CoverUrl = DataUrl(picked);
            _books.Insert(0, book);
            Notify();
            return book;
        }
        catch (Exception ex)
        {
            await _files.RemoveAsync(filePath, coverPath);   // don't leave orphaned files behind
            throw ex is BookFileException or LibraryException
                ? ex
                : new LibraryException("We couldn't save your book. Check your connection and try again.", ex);
        }
    }

    // =====================================================================
    // Update
    // =====================================================================

    public async Task UpdateAsync(Book book, BookFormResult form)
    {
        var picked = form.File;
        string? newFile = null, newCover = null;

        try
        {
            if (picked is not null)
            {
                newFile = await _files.UploadBookAsync(book.Id, picked);
                newCover = await TryUploadCoverAsync(book.Id, picked);
            }

            var row = ToRow(book);
            row.Title = form.Title.Trim();
            row.Author = NullIfEmpty(form.Author);
            row.Link = form.Link;
            row.Moods = form.Moods.ToList();

            if (picked is not null)
            {
                row.FilePath = newFile;
                row.FileType = picked.FileType;
                row.FileName = picked.FileName;
                row.FileSize = picked.Bytes.LongLength;
                row.CoverPath = newCover;
                row.TotalPages = picked.Details.PageCount;

                // A new file: keep the page if it still exists, otherwise start over
                var samePdfPage = picked.FileType == "pdf" && book.Format == BookFormat.Pdf
                                  && book.CurrentPage <= picked.Details.PageCount;
                row.Position = samePdfPage ? book.Position : null;
                row.Progress = samePdfPage && picked.Details.PageCount > 0
                    ? (float)(book.CurrentPage * 100.0 / picked.Details.PageCount)
                    : 0;
            }

            await _repo.UpdateBookAsync(row);

            var oldFile = book.FilePath;
            var oldCover = book.CoverPath;
            Apply(book, row);
            if (picked is not null)
            {
                book.CoverUrl = DataUrl(picked);
                await _files.RemoveAsync(oldFile, oldCover);
            }
            Notify();
        }
        catch (Exception ex)
        {
            await _files.RemoveAsync(newFile, newCover);
            throw ex is BookFileException or LibraryException
                ? ex
                : new LibraryException("We couldn't save your changes. Check your connection and try again.", ex);
        }
    }

    public async Task ToggleMoodAsync(Book book, string mood)
    {
        var before = book.Moods.ToList();
        if (!book.Moods.Remove(mood)) book.Moods.Add(mood);
        Notify();

        var added = book.Moods.Contains(mood);
        var saved = await SaveOrUndo(() => _repo.SetMoodsAsync(book.Id, book.Moods.ToList()),
                                     undo: () => book.Moods = before,
                                     "Couldn't update the mood shelf");
        if (saved)
            _ui.ShowToast(added ? $"Added to your {mood} shelf" : $"Taken off your {mood} shelf", "tag");
    }

    // =====================================================================
    // Reading progress (called by the reader on every page turn)
    // =====================================================================

    /// <summary>
    /// Moves the bookmark to where the reader is now. Updates the screen at once and saves
    /// to the database a moment later (so flipping quickly doesn't send a request per page).
    /// Returns the growth stage before the change, for the "your plant grew" toasts.
    /// </summary>
    public GrowthStage ReportPosition(Book book, ReaderLocation location)
    {
        var before = book.Stage;

        book.Position = location.Position;
        if (book.Format == BookFormat.Pdf)
        {
            book.TotalPages = Math.Max(location.TotalPages, 1);
            book.CurrentPage = Math.Clamp(location.Page, 1, book.TotalPages);
        }
        else if (location.Percent is double pct)
        {
            book.PercentRead = Math.Clamp(pct, 0, 100);
        }

        // Opening a seed starts the book: it sprouts.
        if (book.Progress <= 0) book.PercentRead = Math.Max(book.PercentRead, 0.5);

        book.LastReadAt = DateTime.Now;
        MarkReadToday();
        Notify();

        QueueProgressSave(book);
        return before;
    }

    /// <summary>Saves any waiting progress right away (call when leaving the reader).</summary>
    public async Task FlushProgressAsync(Book book)
    {
        if (_pendingSaves.Remove(book.Id, out var cts)) cts.Cancel();
        if (_pendingSaveActions.Remove(book.Id, out var save)) await save();
    }

    private void QueueProgressSave(Book book)
    {
        if (_pendingSaves.Remove(book.Id, out var previous)) previous.Cancel();
        var cts = new CancellationTokenSource();
        _pendingSaves[book.Id] = cts;

        // Capture the values now; the book keeps changing while we wait
        var id = book.Id;
        var position = book.Position;
        var percent = book.Progress * 100;
        var pages = book.TotalPages;
        Func<Task> save = async () =>
        {
            try { await _repo.SaveProgressAsync(id, position, percent, pages); }
            catch (Exception ex) { Console.Error.WriteLine($"Progress not saved: {ex.Message}"); }
        };
        _pendingSaveActions[id] = save;

        _ = Task.Delay(1200, cts.Token).ContinueWith(async t =>
        {
            if (t.IsCanceled) return;
            _pendingSaves.Remove(id);
            if (_pendingSaveActions.Remove(id, out var action)) await action();
        }, TaskScheduler.Default);
    }

    // =====================================================================
    // Rate
    // =====================================================================

    /// <param name="stars">1–5, or 0 to clear the rating.</param>
    public async Task RateAsync(Book book, int stars)
    {
        var before = book.Rating;
        book.Rating = Math.Clamp(stars, 0, 5);
        Notify();

        var saved = await SaveOrUndo(() => _repo.SetRatingAsync(book.Id, book.Rating == 0 ? null : book.Rating),
                                     undo: () => book.Rating = before,
                                     "Couldn't save your rating");
        if (!saved) return;

        _ui.ShowToast(book.Rating switch
        {
            0 => "Rating cleared",
            5 when book.Stage == GrowthStage.Bloom => "A full bloom! ✿",
            _ when book.Stage == GrowthStage.Bloom => "Your bloom opened a little more",
            1 => "Rated 1 star",
            var n => $"Rated {n} stars"
        }, "star");
    }

    // =====================================================================
    // Delete
    // =====================================================================

    /// <summary>
    /// Takes the book off the shelf right away and shows an "Undo" button. The book, its notes
    /// and its files are only deleted for real once the Undo button is gone.
    /// </summary>
    public void Delete(Book book)
    {
        var index = _books.IndexOf(book);
        if (index < 0) return;

        RemoveWithUndo(book.Id,
            message: $"“{book.Title}” was removed",
            removeLocally: () => _books.Remove(book),
            restoreLocally: () => _books.Insert(Math.Min(index, _books.Count), book),
            commit: async () =>
            {
                if (_pendingSaves.Remove(book.Id, out var cts)) cts.Cancel();
                _pendingSaveActions.Remove(book.Id);
                await _repo.DeleteBookAsync(book.Id);              // notes go with it (on delete cascade)
                await _files.RemoveAsync(book.FilePath, book.CoverPath);
            },
            failMessage: $"Couldn't remove “{book.Title}”, so it's back on your shelf");
    }

    /// <summary>Deletes every file this user uploaded. Used right before deleting the account.</summary>
    public Task DeleteAllFilesAsync()
    {
        foreach (var cts in _pendingSaves.Values) cts.Cancel();
        _pendingSaves.Clear();
        _pendingSaveActions.Clear();
        return _files.RemoveAllMineAsync(_books.SelectMany(b => new[] { b.FilePath, b.CoverPath }));
    }

    // =====================================================================
    // Margin notes
    // =====================================================================

    /// <param name="page">PDF page number, if known.</param>
    /// <param name="label">Where it was saved, e.g. "37%" for EPUBs. Defaults to "p. {page}".</param>
    /// <param name="location">Exact spot (EPUB CFI). Defaults to the page number.</param>
    public async Task<bool> AddNoteAsync(Book book, NoteKind kind, string text, int? page, string? label = null, string? location = null)
    {
        var note = new MarginNote
        {
            Kind = kind,
            Text = text.Trim(),
            Page = page,
            Label = label ?? (page is int p ? $"p. {p}" : null),
            CreatedAt = DateTime.Now
        };
        if (note.Text.Length == 0) return false;

        book.Notes.Insert(0, note);
        Notify();

        return await SaveOrUndo(async () =>
            {
                await _repo.AddNoteAsync(new NoteRow
                {
                    Id = note.Id,
                    BookId = book.Id,
                    Kind = kind == NoteKind.Quote ? "quote" : "thought",
                    Body = note.Text,
                    Location = location ?? page?.ToString(),
                    PageLabel = note.Label
                });
            },
            undo: () => book.Notes.Remove(note),
            "Couldn't save your note");
    }

    /// <summary>Removes a note right away, with an "Undo" button.</summary>
    public void DeleteNote(Book book, Guid noteId)
    {
        var note = book.Notes.FirstOrDefault(n => n.Id == noteId);
        if (note is null) return;
        var index = book.Notes.IndexOf(note);

        RemoveWithUndo(noteId,
            message: note.Kind == NoteKind.Quote ? "Quote removed" : "Note removed",
            removeLocally: () => book.Notes.Remove(note),
            restoreLocally: () => book.Notes.Insert(Math.Min(index, book.Notes.Count), note),
            commit: () => _repo.DeleteNoteAsync(noteId),
            failMessage: "Couldn't delete the note, so it's back");
    }

    // =====================================================================
    // Bookmarks
    // =====================================================================

    public Bookmark? BookmarkAt(Book book, string? position) =>
        position is null ? null : book.Bookmarks.FirstOrDefault(m => m.Position == position);

    /// <summary>Bookmarks the spot, or removes the bookmark if it's already there.</summary>
    public async Task ToggleBookmarkAsync(Book book, string position, string label)
    {
        if (BookmarkAt(book, position) is { } existing)
        {
            await RemoveBookmarkAsync(book, existing);
            return;
        }

        var mark = new Bookmark { Position = position, Label = label, CreatedAt = DateTime.Now };
        book.Bookmarks.Insert(0, mark);
        Notify();

        var saved = await SaveOrUndo(() => _repo.AddBookmarkAsync(new BookmarkRow
            {
                Id = mark.Id,
                BookId = book.Id,
                Position = position,
                Label = label.Length > 100 ? label[..100] : label
            }),
            undo: () => book.Bookmarks.Remove(mark),
            "Couldn't save the bookmark");
        if (saved) _ui.ShowToast($"{label} bookmarked", "bookmark");
    }

    public async Task RemoveBookmarkAsync(Book book, Bookmark mark)
    {
        var index = book.Bookmarks.IndexOf(mark);
        if (index < 0) return;
        book.Bookmarks.RemoveAt(index);
        Notify();

        var saved = await SaveOrUndo(() => _repo.DeleteBookmarkAsync(mark.Id),
                                     undo: () => book.Bookmarks.Insert(Math.Min(index, book.Bookmarks.Count), mark),
                                     "Couldn't remove the bookmark");
        if (saved) _ui.ShowToast("Bookmark removed", "bookmark");
    }

    private async Task<List<BookmarkRow>> LoadBookmarksAsync()
    {
        try { return await _repo.GetBookmarksAsync(); }
        catch (Exception ex)
        {
            // e.g. the bookmarks table hasn't been created yet: everything else still works
            Console.Error.WriteLine($"Bookmarks: {ex.Message}");
            return new();
        }
    }

    private static Bookmark ToBookmark(BookmarkRow r) => new()
    {
        Id = r.Id,
        Position = r.Position,
        Label = string.IsNullOrWhiteSpace(r.Label) ? "Bookmark" : r.Label,
        CreatedAt = r.CreatedAt.ToLocalTime()
    };

    // =====================================================================
    // Reading streak
    // =====================================================================

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    public bool ReadToday => _readingDays.Contains(Today);

    public int Streak => BookRepository.CalculateStreak(_readingDays, Today);

    public IReadOnlyList<(DateOnly Day, bool Read)> LastSevenDays => Enumerable.Range(0, 7)
        .Select(i => Today.AddDays(i - 6))
        .Select(d => (Day: d, Read: _readingDays.Contains(d)))
        .ToList();

    private void MarkReadToday()
    {
        if (!_readingDays.Add(Today)) return;

        _ = Task.Run(async () =>
        {
            try { await _repo.LogReadingDayAsync(LocalTimeZone()); }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Reading day not saved: {ex.Message}");
                _readingDays.Remove(Today);   // try again on the next page turn
            }
        });
    }

    /// <summary>The browser's time zone (e.g. "Asia/Manila"), so "today" matches the user's day.</summary>
    private static string LocalTimeZone()
    {
        var id = TimeZoneInfo.Local.Id;
        return id.Contains('/') || id == "UTC" ? id : "UTC";
    }

    // =====================================================================
    // Helpers
    // =====================================================================

    private async Task<bool> SaveOrUndo(Func<Task> save, Action undo, string failMessage)
    {
        try
        {
            await save();
            return true;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            undo();
            Notify();
            _ui.ShowError($"{failMessage}. Check your connection.");
            return false;
        }
    }

    /// <summary>
    /// Removes something from the screen now, shows "Undo", and deletes it for real once the
    /// Undo button has gone. If that fails, it comes back and the user is told.
    /// </summary>
    private void RemoveWithUndo(Guid key, string message, Action removeLocally, Action restoreLocally,
                                Func<Task> commit, string failMessage)
    {
        removeLocally();
        Notify();

        var cts = new CancellationTokenSource();
        _pendingRemovals[key] = cts;

        _ui.ShowToast(message, "trash", actionLabel: "Undo", durationMs: UndoMs, action: () =>
        {
            if (!_pendingRemovals.Remove(key, out var pending)) return;   // too late: already deleted
            pending.Cancel();
            restoreLocally();
            Notify();
            _ui.ShowToast("Brought back", "check");
        });

        _ = CommitLaterAsync();

        async Task CommitLaterAsync()
        {
            try { await Task.Delay(UndoMs + 300, cts.Token); }
            catch (TaskCanceledException) { return; }               // undone, or signed out

            if (!_pendingRemovals.Remove(key)) return;
            try
            {
                await commit();
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                restoreLocally();
                Notify();
                _ui.ShowError($"{failMessage}. Check your connection.");
            }
        }
    }

    private async Task<string?> TryUploadCoverAsync(Guid bookId, PickedBook picked)
    {
        if (picked.CoverJpeg is not { } jpeg) return null;
        try { return await _files.UploadCoverAsync(bookId, jpeg); }
        catch { return null; }   // a cover is nice to have; the book still saves without one
    }

    private static string? DataUrl(PickedBook picked) =>
        picked.Details.CoverBase64 is { } b64 ? $"data:image/jpeg;base64,{b64}" : null;

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static Book ToBook(BookRow r, List<MarginNote> notes)
    {
        var book = new Book { Id = r.Id, Notes = notes };
        Apply(book, r);
        book.Rating = r.Rating ?? 0;
        book.AddedAt = r.CreatedAt.ToLocalTime();
        book.LastReadAt = r.LastReadAt?.ToLocalTime();
        return book;
    }

    /// <summary>Copies the editable columns of a row onto a book.</summary>
    private static void Apply(Book book, BookRow r)
    {
        book.Title = r.Title;
        book.Author = r.Author ?? "";
        book.Link = r.Link;
        book.Moods = r.Moods?.ToList() ?? new();
        book.Format = r.FileType == "epub" ? BookFormat.Epub : BookFormat.Pdf;
        book.FilePath = r.FilePath;
        book.FileName = r.FileName ?? "";
        book.FileSize = r.FileSize;
        book.CoverPath = r.CoverPath;
        book.Position = r.Position;
        book.TotalPages = r.TotalPages;

        if (book.Format == BookFormat.Pdf)
        {
            book.CurrentPage = int.TryParse(r.Position, out var page) ? page : 0;
            book.PercentRead = 0;
        }
        else
        {
            book.CurrentPage = 0;
            book.PercentRead = r.Progress;
        }
    }

    private static BookRow ToRow(Book b) => new()
    {
        Id = b.Id,
        Title = b.Title,
        Author = NullIfEmpty(b.Author),
        Link = b.Link,
        Moods = b.Moods.ToList(),
        FilePath = b.FilePath,
        FileType = b.Format == BookFormat.Epub ? "epub" : "pdf",
        FileName = b.FileName,
        FileSize = b.FileSize,
        CoverPath = b.CoverPath,
        TotalPages = b.TotalPages,
        Position = b.Position,
        Progress = (float)(b.Progress * 100),
        Rating = b.Rating == 0 ? null : (short)b.Rating,
    };

    private static MarginNote ToNote(NoteRow r) => new()
    {
        Id = r.Id,
        Kind = r.Kind == "quote" ? NoteKind.Quote : NoteKind.Thought,
        Text = r.Body,
        Page = int.TryParse(r.Location, out var p) ? p : null,
        Label = r.PageLabel,
        CreatedAt = r.CreatedAt.ToLocalTime()
    };

    private void Notify() => Changed?.Invoke();
}