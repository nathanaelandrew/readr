-- =====================================================================
-- Readr: database schema for Supabase
-- Run this once: Supabase Dashboard -> SQL Editor -> New query -> paste -> Run
-- Safe to re-run (it skips anything that already exists).
-- =====================================================================

-- ---------------------------------------------------------------------
-- 1. Tables
-- ---------------------------------------------------------------------

create table if not exists public.books (
  id            uuid primary key default gen_random_uuid(),
  user_id       uuid not null default auth.uid() references auth.users (id) on delete cascade,
  title         text not null check (char_length(title) between 1 and 300),
  author        text check (char_length(author) <= 200),
  link          text check (char_length(link) <= 2000),
  rating        smallint check (rating between 1 and 5),        -- null = not rated
  moods         text[] not null default '{}',
  file_path     text,                                            -- storage path of the PDF/EPUB
  file_type     text check (file_type in ('pdf', 'epub')),
  file_name     text check (char_length(file_name) <= 300),     -- original name, shown on the book page
  file_size     bigint not null default 0 check (file_size >= 0),
  cover_path    text,                                            -- storage path of the cover image
  position      text,                                            -- PDF: page number, EPUB: CFI
  progress      real not null default 0 check (progress between 0 and 100),
  total_pages   integer not null default 0 check (total_pages >= 0),
  last_read_at  timestamptz,
  created_at    timestamptz not null default now(),
  updated_at    timestamptz not null default now()
);

-- Added after the first version of this script: safe if the columns already exist
alter table public.books add column if not exists file_name text check (char_length(file_name) <= 300);
alter table public.books add column if not exists file_size bigint not null default 0 check (file_size >= 0);

create table if not exists public.margin_notes (
  id          uuid primary key default gen_random_uuid(),
  user_id     uuid not null default auth.uid() references auth.users (id) on delete cascade,
  book_id     uuid not null references public.books (id) on delete cascade,
  kind        text not null default 'thought' check (kind in ('quote', 'thought')),
  body        text not null check (char_length(body) between 1 and 5000),
  location    text,                                              -- page number or EPUB CFI
  page_label  text,                                              -- what to show, e.g. "p. 42" or "37%"
  created_at  timestamptz not null default now(),
  updated_at  timestamptz not null default now()
);

create table if not exists public.reading_days (
  user_id  uuid not null default auth.uid() references auth.users (id) on delete cascade,
  day      date not null,
  primary key (user_id, day)
);

create index if not exists books_user_idx        on public.books (user_id, created_at desc);
create index if not exists margin_notes_book_idx on public.margin_notes (book_id, created_at desc);
create index if not exists margin_notes_user_idx on public.margin_notes (user_id, created_at desc);

-- Keep updated_at fresh
create or replace function public.touch_updated_at()
returns trigger language plpgsql set search_path = '' as $$
begin
  new.updated_at := now();
  return new;
end $$;

drop trigger if exists books_touch on public.books;
create trigger books_touch before update on public.books
  for each row execute function public.touch_updated_at();

drop trigger if exists margin_notes_touch on public.margin_notes;
create trigger margin_notes_touch before update on public.margin_notes
  for each row execute function public.touch_updated_at();

-- ---------------------------------------------------------------------
-- 2. Row Level Security: every user only sees and changes their own rows
-- ---------------------------------------------------------------------

alter table public.books        enable row level security;
alter table public.margin_notes enable row level security;
alter table public.reading_days enable row level security;

drop policy if exists "own books" on public.books;
create policy "own books" on public.books
  for all to authenticated
  using      (user_id = (select auth.uid()))
  with check (user_id = (select auth.uid()));

drop policy if exists "own notes" on public.margin_notes;
create policy "own notes" on public.margin_notes
  for all to authenticated
  using      (user_id = (select auth.uid()))
  with check (
    user_id = (select auth.uid())
    -- a note can only be attached to one of your own books
    and exists (select 1 from public.books b where b.id = book_id and b.user_id = (select auth.uid()))
  );

drop policy if exists "own reading days" on public.reading_days;
create policy "own reading days" on public.reading_days
  for all to authenticated
  using      (user_id = (select auth.uid()))
  with check (user_id = (select auth.uid()));

-- Signed-in users can use the tables (RLS above still limits them to their rows).
-- Signed-out visitors get nothing.
grant select, insert, update, delete on public.books, public.margin_notes, public.reading_days to authenticated;
revoke all on public.books, public.margin_notes, public.reading_days from anon;

-- ---------------------------------------------------------------------
-- 3. Reading streak helper: marks "today" as a reading day (idempotent)
-- ---------------------------------------------------------------------

create or replace function public.log_reading_day(tz text default 'UTC')
returns void
language sql
security invoker
set search_path = ''
as $$
  insert into public.reading_days (user_id, day)
  values (auth.uid(), (now() at time zone tz)::date)
  on conflict do nothing;
$$;

revoke execute on function public.log_reading_day(text) from public, anon;
grant  execute on function public.log_reading_day(text) to authenticated;

-- ---------------------------------------------------------------------
-- 4. File storage: private bucket "books"
--    Files live at  <user id>/<book id>/<file name>
--    so a user can only reach files inside their own folder.
-- ---------------------------------------------------------------------

insert into storage.buckets (id, name, public, file_size_limit, allowed_mime_types)
values (
  'books', 'books', false,
  52428800,  -- 50 MB per file (the Supabase free plan maximum)
  array['application/pdf', 'application/epub+zip', 'image/jpeg', 'image/png', 'image/webp']
)
on conflict (id) do update
  set public = excluded.public,
      file_size_limit = excluded.file_size_limit,
      allowed_mime_types = excluded.allowed_mime_types;

drop policy if exists "books: read own files"   on storage.objects;
drop policy if exists "books: upload own files" on storage.objects;
drop policy if exists "books: update own files" on storage.objects;
drop policy if exists "books: delete own files" on storage.objects;

create policy "books: read own files" on storage.objects
  for select to authenticated
  using (bucket_id = 'books' and (storage.foldername(name))[1] = (select auth.uid())::text);

create policy "books: upload own files" on storage.objects
  for insert to authenticated
  with check (bucket_id = 'books' and (storage.foldername(name))[1] = (select auth.uid())::text);

create policy "books: update own files" on storage.objects
  for update to authenticated
  using      (bucket_id = 'books' and (storage.foldername(name))[1] = (select auth.uid())::text)
  with check (bucket_id = 'books' and (storage.foldername(name))[1] = (select auth.uid())::text);

create policy "books: delete own files" on storage.objects
  for delete to authenticated
  using (bucket_id = 'books' and (storage.foldername(name))[1] = (select auth.uid())::text);

  -- ---------------------------------------------------------------------
-- 5. Delete my account
--    Deletes the signed-in user. Their books, notes and reading days go
--    with it (on delete cascade). The app removes their files first.
-- ---------------------------------------------------------------------

create or replace function public.delete_my_account()
returns void
language sql
security definer
set search_path = ''
as $$
  delete from auth.users where id = auth.uid();
$$;

revoke execute on function public.delete_my_account() from public, anon;
grant  execute on function public.delete_my_account() to authenticated;

-- ---------------------------------------------------------------------
-- 6. Custom mood shelves
--    Each user can add their own shelves (name + colour) next to the
--    built-in ones. Books keep shelf names in books.moods, so renaming or
--    deleting a shelf also updates every book on it (in one step).
-- ---------------------------------------------------------------------

create table if not exists public.mood_shelves (
  id          uuid primary key default gen_random_uuid(),
  user_id     uuid not null default auth.uid() references auth.users (id) on delete cascade,
  name        text not null check (char_length(btrim(name)) between 1 and 24),
  color       text not null check (color ~ '^#[0-9A-Fa-f]{6}$'),
  created_at  timestamptz not null default now()
);

-- no two shelves with the same name (ignoring upper/lower case) for one user
create unique index if not exists mood_shelves_user_name_idx
  on public.mood_shelves (user_id, lower(btrim(name)));

alter table public.mood_shelves enable row level security;

drop policy if exists "own mood shelves" on public.mood_shelves;
create policy "own mood shelves" on public.mood_shelves
  for all to authenticated
  using      (user_id = (select auth.uid()))
  with check (user_id = (select auth.uid()));

grant select, insert, update, delete on public.mood_shelves to authenticated;
revoke all on public.mood_shelves from anon;

-- Rename and/or recolour a shelf, and move every book on it to the new name.
create or replace function public.update_mood_shelf(shelf_id uuid, new_name text, new_color text)
returns void
language plpgsql
security invoker
set search_path = ''
as $$
declare
  old_name text;
begin
  new_name := btrim(new_name);

  select s.name into old_name
  from public.mood_shelves s
  where s.id = shelf_id and s.user_id = auth.uid();

  if old_name is null then
    raise exception 'Shelf not found';
  end if;

  update public.mood_shelves
  set name = new_name, color = new_color
  where id = shelf_id;

  if old_name <> new_name then
    update public.books
    set moods = array_replace(moods, old_name, new_name)
    where user_id = auth.uid() and old_name = any (moods);
  end if;
end $$;

-- Delete a shelf and take it off every book (the books themselves stay).
create or replace function public.delete_mood_shelf(shelf_id uuid)
returns void
language plpgsql
security invoker
set search_path = ''
as $$
declare
  old_name text;
begin
  delete from public.mood_shelves s
  where s.id = shelf_id and s.user_id = auth.uid()
  returning s.name into old_name;

  if old_name is not null then
    update public.books
    set moods = array_remove(moods, old_name)
    where user_id = auth.uid() and old_name = any (moods);
  end if;
end $$;

revoke execute on function public.update_mood_shelf(uuid, text, text) from public, anon;
revoke execute on function public.delete_mood_shelf(uuid) from public, anon;
grant  execute on function public.update_mood_shelf(uuid, text, text) to authenticated;
grant  execute on function public.delete_mood_shelf(uuid) to authenticated;
-- ---------------------------------------------------------------------
-- 7. Bookmarks
--    Pages you bookmark in the reader. PDF: the page number,
--    EPUB: the exact spot (CFI). Removed with their book.
-- ---------------------------------------------------------------------

create table if not exists public.bookmarks (
  id          uuid primary key default gen_random_uuid(),
  user_id     uuid not null default auth.uid() references auth.users (id) on delete cascade,
  book_id     uuid not null references public.books (id) on delete cascade,
  position    text not null check (char_length(position) between 1 and 2000),
  label       text check (char_length(label) <= 100),       -- what to show, e.g. "Page 42" or "37% through"
  created_at  timestamptz not null default now(),
  unique (book_id, position)
);

create index if not exists bookmarks_book_idx on public.bookmarks (book_id, created_at desc);
create index if not exists bookmarks_user_idx on public.bookmarks (user_id);

alter table public.bookmarks enable row level security;

drop policy if exists "own bookmarks" on public.bookmarks;
create policy "own bookmarks" on public.bookmarks
  for all to authenticated
  using      (user_id = (select auth.uid()))
  with check (
    user_id = (select auth.uid())
    -- only on one of your own books
    and exists (select 1 from public.books b where b.id = book_id and b.user_id = (select auth.uid()))
  );

grant select, insert, update, delete on public.bookmarks to authenticated;
revoke all on public.bookmarks from anon;