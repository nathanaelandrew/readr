<div align="center">

<img src="wwwroot/og-image.jpg" alt="Readr: plant a book, watch it bloom" width="720" />

# Readr 🌱

**A calm reading app where every book you upload is planted as a seed and grows as you read.**

[![CI](https://github.com/nathanaelandrew/readr/actions/workflows/ci.yml/badge.svg)](https://github.com/nathanaelandrew/readr/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![Blazor WebAssembly](https://img.shields.io/badge/Blazor-WebAssembly-7A9E7E)
![Tailwind CSS v4](https://img.shields.io/badge/Tailwind_CSS-v4-38BDF8)
![Supabase](https://img.shields.io/badge/Supabase-Postgres_·_Auth_·_Storage-3ECF8E)

<!-- After deploying: [**Open the live app →**](https://readr.pages.dev) -->

</div>

---

## Screenshots

| Library | Reading garden |
|---|---|
| ![Library](docs/screenshots/library.png) | ![Reading garden](docs/screenshots/garden.png) |

| Reader | Book page |
|---|---|
| ![Reader](docs/screenshots/reader.png) | ![Book page](docs/screenshots/book.png) |

## Features

### The five requirements

| | What you can do | Where it lives |
|---|---|---|
| **Create** | Upload a PDF or EPUB. Title, author, page count and cover are read from the file. Add a link (Goodreads, Google Books, a store) and mood shelves. | `Components/BookFormModal.razor` → `LibraryService.CreateAsync` |
| **Read** | Shelf and garden views with search, sort and mood filters, plus a real in-browser reader for PDF and EPUB. | `Pages/Home.razor`, `Pages/Reader.razor` |
| **Update** | Edit the title, author or link, replace the file, change shelves. | Book page → ✏️ → `LibraryService.UpdateAsync` |
| **Delete** | Remove a book with its notes and files. An **Undo** button stays up for 6 seconds. | Book page → 🗑 → `LibraryService.Delete` |
| **Rate** | 1 to 5 stars (tap the same star again to clear). The rating decides how full the bloom is. | Book cards and book page → `LibraryService.RateAsync` |

### Extras

- **Reading garden**: an isometric island where every book is a plant: Seed → Sprout → Growing → Bloom.
- **Mood shelves**: six built-in shelves plus your own, with any name and colour. Flowers bloom in the shelf's colour.
- **Reader**: remembers your exact page, bookmarks, text size and page colour (Paper, Sage, Night).
- **Margin notes**: save quotes by selecting text, or jot down thoughts.
- **Reading streak**: days in a row you've read, with the last 7 days.
- **Accounts**: sign up, forgot password, change name or password, sign out everywhere, delete account.
- **Polish**: skeleton loading, toasts with Undo, offline banner, keyboard shortcuts (press `?`), link previews, a friendly 404.

## Tech stack

| Part | Used for |
|---|---|
| **Blazor WebAssembly (.NET 10)** | The whole app runs in the browser, written in C# |
| **Tailwind CSS v4** | Styling (`Styles/app.css` → `wwwroot/css/app.css`) |
| **Supabase** | Postgres database, email sign-in and private file storage |
| **pdf.js** and **epub.js** | Rendering books in the reader (`wwwroot/js/reader.js`) |
| **xUnit** + **GitHub Actions** | Unit tests, run on every push |

## Run it yourself

### 1. Supabase

1. Create a free project at [supabase.com](https://supabase.com).
2. **SQL Editor → New query** → paste all of [`supabase/schema.sql`](supabase/schema.sql) → **Run**. It is safe to run again.
3. **Project Settings → API**: copy the **Project URL** and the **Publishable key** (`sb_publishable_…`)
   into [`wwwroot/appsettings.json`](wwwroot/appsettings.json).
   Never put the **secret** / `service_role` key there: everything in `wwwroot` is public.
4. **Authentication → URL Configuration**: set the **Site URL** to `http://localhost:5180` (or your deployed address)
   and add `http://localhost:5180/**` to **Redirect URLs** (needed for confirmation and password reset emails).

### 2. Start the app

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and [Node.js](https://nodejs.org) (for Tailwind).

```bash
npm install
dotnet run            # opens on http://localhost:5180
```

`dotnet build` also rebuilds the CSS. While changing styles, `npm run css:watch` rebuilds it on every save.

### 3. Run the tests

```bash
dotnet test tests/Readr.Tests
```

The tests cover reading progress and growth stages, the reading streak, PDF/EPUB detection,
shelf colours (readable text for every colour) and link previews.

## Keyboard shortcuts

| Anywhere | | While reading | |
|---|---|---|---|
| `/` | Search | `←` `→` | Turn the page |
| `N` | Plant a book | `B` | Bookmark this page |
| `L` `G` `M` `A` | Library, Garden, Notes, Account | `N` | Notes and bookmarks |
| `?` | All shortcuts | `T` / `Esc` | Text settings / close |

## How it works

```
Pages / Components
      │  read Library.Books (in memory) · call Library methods to change things
      ▼
LibraryService ── loads once after sign-in, keeps everything in memory, saves each change
      ├── BookRepository  → Supabase database (books, margin_notes, bookmarks, mood_shelves, reading_days)
      └── BookFileService → Supabase Storage  (books/<user id>/<book id>/…)
Reader.razor → ReaderView.razor → wwwroot/js/reader.js (pdf.js + epub.js)
```

Every table has **Row Level Security**, so each user can only ever read or change their own rows and files.

## Project layout

```
Models/            Book, Bookmark, MarginNote, Moods (shelves + colours), LinkInfo
Services/          LibraryService (all CRUD, rating, progress, shelves, bookmarks), UiState (toasts, dialogs)
Services/Auth/     AuthService (sign in/up/out, password reset, account), BrowserSessionHandler
Services/Data/     BookRepository (every database call), Rows (table classes)
Services/Storage/  BookFileService (read, upload, sign, delete files)
Services/Reading/  ReaderInterop (C# ↔ reader.js)
Layout/            MainLayout, ReaderLayout, AuthLayout
Pages/             Home (shelf + garden), BookDetails, Reader, Notes, Account, Login, ResetPassword
Components/        GardenScene, ShelfEditor, ToastHost, ShortcutHost, LinkPreview, ReaderView, …
supabase/          schema.sql (tables, security rules, storage bucket, functions)
tests/Readr.Tests/ xUnit tests
wwwroot/js/        reader.js (pdf.js + epub.js), readr.js (effects, network, shortcuts)
```

## Limits

- 50 MB per file and 1 GB of storage in total on Supabase's free plan.
- Supabase pauses free projects after a week with no activity. Open the app the day before you present.
- pdf.js and epub.js load from jsDelivr the first time a book is opened, so that needs internet.
- Supabase's built-in email sender only sends a few emails an hour (sign-up confirmations and password resets).
