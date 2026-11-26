using Readr.Models;

namespace Readr.Services;

/// <summary>Sample books so every screen has something to show during the design phase.</summary>
public static class SampleData
{
    private static string Goodreads(string title) =>
        $"https://www.goodreads.com/search?q={Uri.EscapeDataString(title)}";

    public static List<Book> Books()
    {
        var now = DateTime.Now;

        return new List<Book>
        {
            new()
            {
                Title = "Klara and the Sun", Author = "Kazuo Ishiguro",
                Format = BookFormat.Epub, FileName = "klara-and-the-sun.epub", FileSize = 1_240_000,
                TotalPages = 320, CurrentPage = 214, Moods = { "Sad", "Inspiring" },
                Link = Goodreads("Klara and the Sun"),
                AddedAt = now.AddDays(-12), LastReadAt = now.AddDays(-1),
                Notes =
                {
                    new() { Kind = NoteKind.Thought, Page = 188, CreatedAt = now.AddDays(-1),
                            Text = "Klara noticing every tiny shift in people's faces feels like how I read rooms when I'm nervous." }
                }
            },
            new()
            {
                Title = "Atomic Habits", Author = "James Clear",
                Format = BookFormat.Pdf, FileName = "Atomic_Habits.pdf", FileSize = 6_800_000,
                TotalPages = 320, CurrentPage = 64, Moods = { "Study", "Inspiring" },
                Link = Goodreads("Atomic Habits"),
                AddedAt = now.AddDays(-20), LastReadAt = now.AddDays(-2),
                Notes =
                {
                    new() { Kind = NoteKind.Thought, Page = 41, CreatedAt = now.AddDays(-3),
                            Text = "Try: stack 10 minutes of reading right after my morning coffee. Tiny, but daily." }
                }
            },
            new()
            {
                Title = "Pride and Prejudice", Author = "Jane Austen",
                Format = BookFormat.Epub, FileName = "pride-and-prejudice.epub", FileSize = 820_000,
                TotalPages = 432, CurrentPage = 432, Rating = 5, Moods = { "Comfort read", "Cozy" },
                Link = Goodreads("Pride and Prejudice"),
                AddedAt = now.AddDays(-60), LastReadAt = now.AddDays(-5),
                Notes =
                {
                    new() { Kind = NoteKind.Quote, Page = 1, CreatedAt = now.AddDays(-40),
                            Text = "It is a truth universally acknowledged, that a single man in possession of a good fortune, must be in want of a wife." },
                    new() { Kind = NoteKind.Thought, Page = 214, CreatedAt = now.AddDays(-30),
                            Text = "Elizabeth rereading the letter and realising she was wrong — the best chapter. Growth, not romance, is the point." }
                }
            },
            new()
            {
                Title = "Meditations", Author = "Marcus Aurelius",
                Format = BookFormat.Pdf, FileName = "Meditations.pdf", FileSize = 2_100_000,
                TotalPages = 254, CurrentPage = 140, Moods = { "Study", "Inspiring" },
                Link = Goodreads("Meditations Marcus Aurelius"),
                AddedAt = now.AddDays(-34), LastReadAt = now.AddDays(-4),
                Notes =
                {
                    new() { Kind = NoteKind.Quote, Page = 97, CreatedAt = now.AddDays(-6),
                            Text = "Very little is needed to make a happy life." }
                }
            },
            new()
            {
                Title = "The House in the Cerulean Sea", Author = "TJ Klune",
                Format = BookFormat.Epub, FileName = "the-house-in-the-cerulean-sea.epub", FileSize = 1_560_000,
                TotalPages = 398, Moods = { "Cozy", "Comfort read" },
                Link = Goodreads("The House in the Cerulean Sea"),
                AddedAt = now.AddHours(-20)
            },
            new()
            {
                Title = "The Little Prince", Author = "Antoine de Saint-Exupéry",
                Format = BookFormat.Pdf, FileName = "The Little Prince.pdf", FileSize = 3_400_000,
                TotalPages = 96, CurrentPage = 96, Rating = 4, Moods = { "Comfort read", "Sad" },
                Link = Goodreads("The Little Prince"),
                AddedAt = now.AddDays(-90), LastReadAt = now.AddDays(-70)
            },
            new()
            {
                Title = "Clean Code", Author = "Robert C. Martin",
                Format = BookFormat.Pdf, FileName = "clean-code.pdf", FileSize = 9_200_000,
                TotalPages = 464, CurrentPage = 118, Moods = { "Study" },
                Link = Goodreads("Clean Code"),
                AddedAt = now.AddDays(-45), LastReadAt = now.AddDays(-8),
                Notes =
                {
                    new() { Kind = NoteKind.Thought, Page = 52, CreatedAt = now.AddDays(-9),
                            Text = "Rename the variables in my data structures project before the professor sees 'temp2'." }
                }
            },
            new()
            {
                Title = "Norwegian Wood", Author = "Haruki Murakami",
                Format = BookFormat.Epub, FileName = "norwegian-wood.epub", FileSize = 1_050_000,
                TotalPages = 296, CurrentPage = 296, Rating = 3, Moods = { "Sad" },
                Link = Goodreads("Norwegian Wood"),
                AddedAt = now.AddDays(-120), LastReadAt = now.AddDays(-100)
            },
            new()
            {
                Title = "Little Women", Author = "Louisa May Alcott",
                Format = BookFormat.Epub, FileName = "little-women.epub", FileSize = 1_380_000,
                TotalPages = 449, Moods = { "Cozy", "Comfort read" },
                Link = Goodreads("Little Women"),
                AddedAt = now.AddDays(-2),
                Notes =
                {
                    new() { Kind = NoteKind.Quote, CreatedAt = now.AddDays(-2),
                            Text = "I'm not afraid of storms, for I'm learning how to sail my ship." }
                }
            },
        };
    }
}
