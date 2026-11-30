# Readr 🌱

A calm reading app where every book you upload is planted as a seed and grows as you read.
Built with **Blazor WebAssembly (.NET 10)**, **Tailwind CSS v4** and **Supabase**
(database, sign-in and file storage).

## First-time setup

### 1. Supabase

1. **Run the schema.** Supabase dashboard → **SQL Editor** → New query → paste all of
   [`supabase/schema.sql`](supabase/schema.sql) → **Run**. The script is safe to run again.
2. **Copy your keys.** Put the **Project URL** and the **Publishable key** (`sb_publishable_…`)
   into [`wwwroot/appsettings.json`](wwwroot/appsettings.json).
   Never put the **secret** / `service_role` key there: everything in `wwwroot` is public.
3. **Email sign-up.** **Authentication → Sign In / Providers → Email**: turn **Confirm email** off
   for a demo so new accounts can sign in straight away.
4. **URLs.** **Authentication → URL Configuration**: set the **Site URL** to your deployed address and add
   `http://localhost:5180/**` to **Redirect URLs**.

### 2. Run it

```bash
npm install
dotnet run            # http://localhost:5180
```

## Features

| Requirement | Where |
|---|---|
| **Create**: upload a PDF/EPUB; title, author and cover are read from the file; optional link, moods | `Components/BookFormModal.razor` → `LibraryService.CreateAsync` |
| **Read**: shelf + garden views, search, sort, mood filters, and a real PDF/EPUB reader | `Pages/Home.razor`, `Pages/Reader.razor` |
| **Update**: edit title, author or link, replace the file, tag moods | Book page → ✏️ → `LibraryService.UpdateAsync` |
| **Delete**: with a confirmation pop-up; removes notes and files too | Book page → 🗑 → `LibraryService.DeleteAsync` |
| **Rate**: 1–5 stars (tap the same star again to clear) | Book cards, book page → `LibraryService.RateAsync` |
| **Accounts**: email + password; each user only sees their own books | `Pages/Login.razor`, Row Level Security in `supabase/schema.sql` |
| **Reading garden**: Seed → Sprout → Growing → Bloom; rating sets how full the bloom is | `Components/Plant.razor`, `/garden` |
| **Margin notes**: quotes and thoughts; select text in the reader to save a quote | `NoteComposer`, `NoteCard`, `Pages/Notes.razor` |
| **Reading streak**: consecutive days read, last 7 days | `Components/StreakCard.razor` |

## How data flows

```
Pages / Components
      │  read Library.Books (in memory) · call Library.*Async to change things
      ▼
LibraryService ── loads once after sign-in, keeps everything in memory, saves each change
      ├── BookRepository  → Supabase database (books, margin_notes, reading_days)
      └── BookFileService → Supabase Storage  (books/<user id>/<book id>/…)
Reader.razor → ReaderView.razor → wwwroot/js/reader.js (pdf.js + epub.js)
```

## Project layout

```
Models/            Book, MarginNote, Moods, StageInfo
Services/          LibraryService (all CRUD + rate + progress + streak), UiState (toasts)
Services/Auth/     AuthService (sign up / in / out), BrowserSessionHandler (stay signed in)
Services/Data/     BookRepository (every database call), Rows (table classes)
Services/Storage/  BookFileService (read, upload, sign, delete files)
Services/Reading/  ReaderInterop (C# ↔ reader.js)
Layout/            MainLayout, ReaderLayout, AuthLayout
Pages/             Home (shelf + garden), BookDetails, Reader, Notes, Login
Components/        AuthGate, LibraryGate, AccountMenu, ReaderView, BookCard, Plant, ...
supabase/          schema.sql (tables, security rules, storage bucket)
wwwroot/js/        reader.js (pdf.js + epub.js), readr.js (motion effects)
```

## Limits

- 50 MB per file and 1 GB total storage on Supabase's free plan.
- Supabase pauses free projects after a week with no activity. Open the app before you present.
- pdf.js and epub.js load from jsDelivr the first time a book is opened, so that needs internet.