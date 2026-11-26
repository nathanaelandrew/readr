# Readr 🌱

A calm reading app where every book you upload is planted as a seed and grows as you read.
Built with **Blazor WebAssembly (.NET 10)** + **Tailwind CSS v4**.

> **Phase 1: UI/UX.** All screens are interactive but run on in-memory sample data
> (`Services/SampleData.cs`). Changes reset when you refresh. Storage, real file
> rendering and metadata extraction come in phase 2.

## Run it

```bash
dotnet run            # http://localhost:5180
```

The compiled stylesheet (`wwwroot/css/app.css`) is already included, so that's all you need.

### Editing styles

Tailwind compiles from `Styles/app.css`. After the first `npm install`, every `dotnet build`
rebuilds the CSS automatically. While designing, keep a watcher open in a second terminal:

```bash
npm install
npm run css:watch
dotnet watch
```

> Using .NET 8 or 9? Change `net10.0` in `Readr.csproj` to `net8.0`/`net9.0` and the two
> package versions to `8.0.*`/`9.0.*`.

## Features

| Requirement | Where |
|---|---|
| **Create**: upload PDF/EPUB, auto-fill title (and author from `Title - Author.epub`), optional link, moods | `Components/BookFormModal.razor` (opened from the sidebar / ＋ button) |
| **Read**: bookshelf, plus a built-in reader with page slider, text size and 3 page themes | `Pages/Library.razor`, `Pages/Reader.razor` |
| **Update**: edit title, author or link, replace the file, tag moods | Book page → ✏️ |
| **Delete**: with a confirmation pop-up | Book page → 🗑 |
| **Rate**: 1–5 stars (tap the same star again to clear) | Book cards, book page |
| **Reading garden**: Seed → Sprout → Growing → Bloom; rating sets how full the bloom is | `Components/Plant.razor`, `/garden` |
| **Margin notes**: quotes and thoughts per book, plus a notes wall | `NoteComposer`, `NoteCard`, `Pages/Notes.razor` |
| **Mood shelves**: tag and filter | Chips on the shelf, sidebar links (`/?mood=Cozy`) |
| **Reading streak**: consecutive days read, last 7 days | `Components/StreakCard.razor` |

Growth stages come from progress: 0% Seed, >0% Sprout, ≥50% Growing, 100% Bloom.
Opening a seed in the reader moves it to page 1, so it sprouts.

## Project layout

```
Models/       Book, MarginNote, Moods, StageInfo
Services/     LibraryService (all CRUD + rate + streak), SampleData, UiState (toasts, add sheet)
Layout/       MainLayout (sidebar / mobile tab bar), ReaderLayout (distraction-free)
Pages/        Library (shelf + garden), BookDetails, Reader, Notes
Components/   BookCard, BookCover, Plant, GardenPlot, StarRating, StreakCard,
              NoteCard, NoteComposer, BookFormModal, Modal, ConfirmDialog, ...
Styles/       app.css (theme tokens + component classes; source for Tailwind)
```

## Theme: "Sage calm"

| Token | Hex | Use |
|---|---|---|
| `sage-100` | `#EEF2EA` | page background |
| `white` | `#FFFFFF` | cards |
| `sage-200` | `#D5E0D2` | card borders |
| `sage-500` | `#7A9E7E` | primary buttons, highlights |
| `peach-500` | `#D98F6B` | stars, blooms |
| `ink` | `#2F3E30` | text |
| `muted` | `#6E806F` | secondary text |

Fonts: Fraunces (headings, reading text) and Plus Jakarta Sans (UI).

## Next (phase 2)

- Persist books, notes and the streak. Every method in `LibraryService` maps to one database call.
- Store the uploaded files and render them: **pdf.js** for PDF and **epub.js** for EPUB, in the slot marked in `Reader.razor`.
- Read real EPUB/PDF metadata and cover images on upload.
- Select text in the reader to save it as a quote.
