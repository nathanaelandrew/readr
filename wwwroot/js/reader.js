// Readr: PDF + EPUB rendering, metadata and cover extraction.
// Loaded from C# with:  await JS.InvokeAsync<IJSObjectReference>("import", "./js/reader.js")
//
// Libraries load from jsDelivr on first use. Versions are pinned so updates can't break the app.

const PDFJS_URL   = "https://cdn.jsdelivr.net/npm/pdfjs-dist@6.5.438/build/pdf.min.mjs";
const PDFJS_WORKER = "https://cdn.jsdelivr.net/npm/pdfjs-dist@6.5.438/build/pdf.worker.min.mjs";
const JSZIP_URL   = "https://cdn.jsdelivr.net/npm/jszip@3.10.2/dist/jszip.min.js";
const EPUBJS_URL  = "https://cdn.jsdelivr.net/npm/epubjs@0.3.93/dist/epub.min.js";

// Page themes. Keys match the reader settings in Pages/Reader.razor ("paper" | "sage" | "night").
//   bg  = colour behind the page / EPUB background, fg = EPUB text colour,
//   pdfFilter = how a PDF page (always rendered white) is tinted to match.
const THEMES = {
  paper: { bg: "#FBFAF6", fg: "#2F3E30", pdfFilter: "none" },
  sage:  { bg: "#EEF2EA", fg: "#2F3E30", pdfFilter: "sepia(0.12) hue-rotate(45deg) saturate(0.85) brightness(0.98)" },
  night: { bg: "#1C241D", fg: "#DCE5D8", pdfFilter: "invert(0.88) hue-rotate(180deg) brightness(0.95) contrast(0.92)" },
};

// ------------------------------------------------------------------ loaders

let pdfjsPromise;
function loadPdfJs() {
  pdfjsPromise ??= import(PDFJS_URL).then((pdfjs) => {
    pdfjs.GlobalWorkerOptions.workerSrc = PDFJS_WORKER;
    return pdfjs;
  });
  return pdfjsPromise;
}

const scriptPromises = {};
function loadScript(src) {
  scriptPromises[src] ??= new Promise((resolve, reject) => {
    const s = document.createElement("script");
    s.src = src;
    s.async = true;
    s.onload = resolve;
    s.onerror = () => reject(new Error(`Couldn't load ${src}`));
    document.head.appendChild(s);
  });
  return scriptPromises[src];
}

async function loadEpubJs() {
  await loadScript(JSZIP_URL);   // epub.js needs JSZip on window
  await loadScript(EPUBJS_URL);
  return window.ePub;
}

async function fetchBytes(url) {
  const res = await fetch(url);
  if (!res.ok) throw new Error(`Download failed (${res.status})`);
  return await res.arrayBuffer();
}

// ------------------------------------------------------------------ helpers

function blobToBase64(blob) {
  return new Promise((resolve, reject) => {
    const r = new FileReader();
    r.onload = () => resolve(String(r.result).split(",")[1] ?? null);
    r.onerror = () => reject(r.error);
    r.readAsDataURL(blob);
  });
}

function canvasToJpegBase64(canvas, quality = 0.85) {
  return new Promise((resolve) =>
    canvas.toBlob(async (blob) => resolve(blob ? await blobToBase64(blob) : null), "image/jpeg", quality));
}

/** Shrinks any image blob to a cover-sized JPEG (max 600px wide). */
async function imageBlobToCover(blob) {
  const bmp = await createImageBitmap(blob);
  const scale = Math.min(1, 600 / bmp.width);
  const canvas = document.createElement("canvas");
  canvas.width = Math.round(bmp.width * scale);
  canvas.height = Math.round(bmp.height * scale);
  canvas.getContext("2d").drawImage(bmp, 0, 0, canvas.width, canvas.height);
  bmp.close?.();
  return canvasToJpegBase64(canvas);
}

function clean(s) {
  const t = (s ?? "").toString().replace(/\s+/g, " ").trim();
  return t.length ? t : null;
}

// Free-ebook sites often stamp their name into the title ("OceanofPDF.com Gentle and Lowly").
const SITE = String.raw`(?:www\.)?[\w-]+\.(?:com|net|org|io|info|to|me|ru|cc)`;
function cleanTitle(s) {
  let t = clean(s);
  if (!t) return null;
  t = t.replace(new RegExp(`^\\s*${SITE}[\\s_\\-–—|:]*`, "i"), "")
       .replace(new RegExp(`[\\s_\\-–—|:]*${SITE}\\s*$`, "i"), "");
  return clean(t);
}

// ------------------------------------------------------------------ inspect (on upload)

/**
 * Reads title, author, page count and a cover image from a file before it's uploaded.
 * @param streamRef DotNetStreamReference with the file bytes
 * @param type "pdf" | "epub"
 * @returns {{ title: string|null, author: string|null, pageCount: number, coverBase64: string|null }}
 */
export async function inspectBook(streamRef, type) {
  const buffer = await streamRef.arrayBuffer();
  try {
    return type === "pdf" ? await inspectPdf(buffer) : await inspectEpub(buffer);
  } catch (err) {
    console.warn("Readr: couldn't read book details", err);
    return { title: null, author: null, pageCount: 0, coverBase64: null };
  }
}

async function inspectPdf(buffer) {
  const pdfjs = await loadPdfJs();
  const task = pdfjs.getDocument({ data: new Uint8Array(buffer) });   // pdf.js v6: destroy() lives on the task
  const doc = await task.promise;
  try {
    let title = null, author = null;
    try {
      const meta = await doc.getMetadata();
      title = cleanTitle(meta?.info?.Title);
      author = clean(meta?.info?.Author);
    } catch { /* no metadata */ }

    // Cover = first page, rendered ~600px wide
    const page = await doc.getPage(1);
    const base = page.getViewport({ scale: 1 });
    const viewport = page.getViewport({ scale: 600 / base.width });
    const canvas = document.createElement("canvas");
    canvas.width = Math.round(viewport.width);
    canvas.height = Math.round(viewport.height);
    await page.render({ canvas, viewport }).promise;
    const coverBase64 = await canvasToJpegBase64(canvas);

    return { title, author, pageCount: doc.numPages, coverBase64 };
  } finally {
    await task.destroy();
  }
}

async function inspectEpub(buffer) {
  const ePub = await loadEpubJs();
  const book = ePub(buffer);
  try {
    await book.ready;
    const meta = await book.loaded.metadata;
    let coverBase64 = null;
    try {
      const coverUrl = await book.coverUrl();
      if (coverUrl) coverBase64 = await imageBlobToCover(await (await fetch(coverUrl)).blob());
    } catch { /* no cover listed */ }
    if (!coverBase64) {
      try { coverBase64 = await firstImageCover(book); } catch { /* no usable image */ }
    }
    return { title: cleanTitle(meta?.title), author: clean(meta?.creator), pageCount: 0, coverBase64 };
  } finally {
    book.destroy();
  }
}

/**
 * Many EPUBs (often ones converted by Calibre) don't list a cover, but their first page is the
 * cover picture. Look at the first few pages for a large enough image and use that.
 */
async function firstImageCover(book) {
  const pages = Math.min(3, book.spine.length ?? 0);
  for (let i = 0; i < pages; i++) {
    const section = book.spine.get(i);
    if (!section) continue;
    const root = await section.load(book.load.bind(book));
    const img = root?.querySelector?.("img[src], image");
    const src = img?.getAttribute("src") ?? img?.getAttribute("xlink:href") ?? img?.getAttribute("href");
    section.unload?.();
    if (!src) continue;

    // Image paths are relative to the page they appear on
    const pagePath = book.resolve(section.href);
    const imagePath = decodeURIComponent(new URL(src, `https://epub.local${pagePath}`).pathname);
    const blob = await book.archive.getBlob(imagePath);
    if (!blob) continue;

    const bmp = await createImageBitmap(blob);
    const bigEnough = bmp.width >= 200 && bmp.height >= 250;   // skip small ornaments and logos
    bmp.close?.();
    if (bigEnough) return await imageBlobToCover(blob);
  }
  return null;
}

// ------------------------------------------------------------------ reader

/**
 * Opens a book inside `host`.
 * Calls back into .NET:
 *   OnReady({ totalPages })                                   once loaded (EPUB: totalPages = 0)
 *   OnRelocated({ position, percent, page, totalPages, label })  whenever the page changes
 *   OnTextSelected({ text, position, label })                 when the reader selects text
 *   OnLocationsReady()                                         EPUB only: % positions are available
 *   OnShortcut(key)                                            b, n, t or Escape pressed (also inside an EPUB page)
 *
 * @param options { type, url, position, theme, fontScale }
 * @returns an object with next(), prev(), goTo(value), goToPosition(position), setAppearance(theme, fontScale), destroy()
 */
export async function openReader(host, dotnet, options) {
  host.innerHTML = "";
  host.classList.add("readr-reader");
  const buffer = await fetchBytes(options.url);
  return options.type === "pdf"
    ? await openPdf(host, dotnet, buffer, options)
    : await openEpub(host, dotnet, buffer, options);
}

// ---------- PDF: one page at a time, fit to width, selectable text layer

async function openPdf(host, dotnet, buffer, options) {
  const pdfjs = await loadPdfJs();
  const task = pdfjs.getDocument({ data: new Uint8Array(buffer) });
  const doc = await task.promise;
  const total = doc.numPages;

  const scroller = document.createElement("div");
  scroller.className = "readr-pdf-scroller";
  const pageEl = document.createElement("div");
  pageEl.className = "readr-pdf-page";
  const canvas = document.createElement("canvas");
  const textLayer = document.createElement("div");
  textLayer.className = "textLayer";
  pageEl.append(canvas, textLayer);
  scroller.append(pageEl);
  host.append(scroller);

  let current = clampPage(parseInt(options.position, 10) || 1);
  let theme = options.theme ?? "paper";
  let zoom = (options.fontScale ?? 100) / 100;
  let renderTask = null;
  let textTask = null;
  let destroyed = false;

  function clampPage(n) { return Math.min(Math.max(1, n), total); }

  async function render() {
    if (destroyed) return;
    renderTask?.cancel();
    textTask?.cancel?.();

    const page = await doc.getPage(current);
    const base = page.getViewport({ scale: 1 });
    const available = Math.max(280, scroller.clientWidth - 32);
    const fitWidth = Math.min(available, 900) / base.width;   // never wider than a comfortable column
    const viewport = page.getViewport({ scale: fitWidth * zoom });
    const ratio = window.devicePixelRatio || 1;

    canvas.width = Math.floor(viewport.width * ratio);
    canvas.height = Math.floor(viewport.height * ratio);
    canvas.style.width = `${Math.floor(viewport.width)}px`;
    canvas.style.height = `${Math.floor(viewport.height)}px`;
    pageEl.style.width = canvas.style.width;
    pageEl.style.height = canvas.style.height;
    pageEl.style.setProperty("--total-scale-factor", viewport.scale);

    renderTask = page.render({
      canvas,
      viewport,
      transform: ratio !== 1 ? [ratio, 0, 0, ratio, 0, 0] : undefined,
    });
    try { await renderTask.promise; }
    catch (e) { if (e?.name === "RenderingCancelledException") return; throw e; }

    textLayer.replaceChildren();
    textTask = new pdfjs.TextLayer({
      textContentSource: page.streamTextContent(),
      container: textLayer,
      viewport,
    });
    try { await textTask.render(); } catch { /* cancelled */ }
  }

  function applyTheme() {
    const t = THEMES[theme] ?? THEMES.paper;
    host.style.background = t.bg;
    canvas.style.filter = t.pdfFilter;
  }

  function report() {
    dotnet.invokeMethodAsync("OnRelocated", {
      position: String(current),
      percent: total > 1 ? ((current - 1) / (total - 1)) * 100 : 100,
      page: current,
      totalPages: total,
      label: `p. ${current} of ${total}`,
    });
  }

  async function show(n) {
    const next = clampPage(n);
    if (next === current && canvas.width) return;
    current = next;
    await render();
    scroller.scrollTop = 0;
    report();
  }

  // Selected text -> quote
  const onPointerUp = () => setTimeout(() => {
    const text = window.getSelection()?.toString().trim();
    if (text) dotnet.invokeMethodAsync("OnTextSelected", { text, position: String(current), label: `p. ${current}` });
  }, 10);
  textLayer.addEventListener("pointerup", onPointerUp);

  const onKey = (e) => keyNav(e, () => show(current + 1), () => show(current - 1), dotnet);
  document.addEventListener("keydown", onKey);

  let resizeTimer;
  const ro = new ResizeObserver(() => { clearTimeout(resizeTimer); resizeTimer = setTimeout(render, 150); });
  ro.observe(scroller);

  applyTheme();
  await render();
  dotnet.invokeMethodAsync("OnReady", { totalPages: total });
  report();

  return {
    next: () => show(current + 1),
    prev: () => show(current - 1),
    goTo: (value) => show(Math.round(value)),             // PDF: page number
    goToPosition: (position) => show(parseInt(position, 10) || 1),
    setAppearance: async (newTheme, fontScale) => {
      theme = newTheme ?? theme;
      zoom = (fontScale ?? zoom * 100) / 100;
      applyTheme();
      await render();
    },
    destroy: async () => {
      destroyed = true;
      ro.disconnect();
      document.removeEventListener("keydown", onKey);
      renderTask?.cancel();
      await task.destroy();
      host.innerHTML = "";
    },
  };
}

// ---------- EPUB: paginated, reflowable text, themes + font size

async function openEpub(host, dotnet, buffer, options) {
  const ePub = await loadEpubJs();
  const book = ePub(buffer);
  await book.ready;

  const view = document.createElement("div");
  view.className = "readr-epub-view";
  host.append(view);

  const rendition = book.renderTo(view, {
    width: "100%",
    height: "100%",
    flow: "paginated",
    spread: "auto",
    minSpreadWidth: 900,
    allowScriptedContent: false,
  });

  for (const [name, t] of Object.entries(THEMES)) {
    rendition.themes.register(name, {
      body: { background: `${t.bg} !important`, color: `${t.fg} !important`, "line-height": "1.65" },
      "a, a:visited": { color: `${t.fg} !important` },
      "p": { "font-family": "Fraunces, Georgia, serif !important" },
      "::selection": { background: "rgba(122, 158, 126, 0.35)" },
    });
  }

  let theme = options.theme ?? "paper";
  let fontScale = options.fontScale ?? 100;
  let locationsReady = false;
  let last = null;

  function applyTheme() {
    const t = THEMES[theme] ?? THEMES.paper;
    host.style.background = t.bg;
    // epub.js can throw here while a page is still being laid out; the theme applies on the next page anyway
    try { rendition.themes.select(theme); } catch { }
    try { rendition.themes.fontSize(`${fontScale}%`); } catch { }
  }

  function report(loc) {
    if (!loc?.start) return;
    last = loc;
    const cfi = loc.start.cfi;
    const percent = locationsReady ? book.locations.percentageFromCfi(cfi) * 100 : null;
    dotnet.invokeMethodAsync("OnRelocated", {
      position: cfi,
      percent: loc.atEnd ? 100 : percent,
      page: loc.start.displayed?.page ?? 0,
      totalPages: 0,
      label: percent != null ? `${Math.round(loc.atEnd ? 100 : percent)}%` : (loc.start.href ?? ""),
    });
  }

  rendition.on("relocated", report);

  rendition.on("selected", (cfiRange, contents) => {
    const text = contents?.window?.getSelection()?.toString().trim();
    const pct = locationsReady ? Math.round(book.locations.percentageFromCfi(cfiRange) * 100) : null;
    if (text) dotnet.invokeMethodAsync("OnTextSelected", { text, position: cfiRange, label: pct != null ? `${pct}%` : "" });
  });

  const onKey = (e) => keyNav(e, () => rendition.next(), () => rendition.prev(), dotnet);
  document.addEventListener("keydown", onKey);
  rendition.on("keydown", onKey);             // key presses inside the book's iframe

  applyTheme();
  try { await rendition.display(options.position || undefined); }
  catch { await rendition.display(); }        // saved position no longer valid

  dotnet.invokeMethodAsync("OnReady", { totalPages: 0 });

  // Percentages need a one-time scan of the book. Do it in the background.
  book.locations.generate(1200).then(() => {
    locationsReady = true;
    dotnet.invokeMethodAsync("OnLocationsReady");
    report(last ?? rendition.currentLocation());
  }).catch(() => {});

  let resizeTimer;
  const ro = new ResizeObserver(() => {
    clearTimeout(resizeTimer);
    resizeTimer = setTimeout(() => rendition.resize(), 150);
  });
  ro.observe(host);

  return {
    next: () => rendition.next(),
    prev: () => rendition.prev(),
    goTo: async (value) => {                    // EPUB: percent 0-100
      if (!locationsReady) return;
      const cfi = book.locations.cfiFromPercentage(Math.min(Math.max(value, 0), 100) / 100);
      await rendition.display(cfi);
    },
    goToPosition: async (cfi) => {              // EPUB: an exact spot, e.g. a bookmark
      try { await rendition.display(cfi); } catch { }
    },
    setAppearance: (newTheme, newFontScale) => {
      theme = newTheme ?? theme;
      fontScale = newFontScale ?? fontScale;
      applyTheme();
    },
    destroy: () => {
      ro.disconnect();
      document.removeEventListener("keydown", onKey);
      rendition.destroy();
      book.destroy();
      host.innerHTML = "";
    },
  };
}

// ← → and PageUp/PageDown turn pages; b, n, t and Esc are passed to the reader page.
// Ignored while typing in a field or when Ctrl/Cmd/Alt is held (so browser shortcuts still work).
const READER_SHORTCUTS = ["b", "n", "t", "Escape"];

function keyNav(e, next, prev, dotnet) {
  const tag = (e.target?.tagName ?? "").toLowerCase();
  if (tag === "input" || tag === "textarea" || tag === "select" || e.target?.isContentEditable) return;
  if (e.ctrlKey || e.metaKey || e.altKey) return;

  if (e.key === "ArrowRight" || e.key === "PageDown") { e.preventDefault?.(); next(); }
  else if (e.key === "ArrowLeft" || e.key === "PageUp") { e.preventDefault?.(); prev(); }
  else if (READER_SHORTCUTS.includes(e.key)) {
    e.preventDefault?.();
    dotnet.invokeMethodAsync("OnShortcut", e.key).catch(() => {});
  }
}