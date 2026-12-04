// Readr motion helpers: 3D tilt for [data-tilt] and cursor spotlight for [data-spotlight].
// Uses event delegation on the document, so it keeps working as Blazor re-renders.
(() => {
  const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)");
  const finePointer = window.matchMedia("(hover: hover) and (pointer: fine)");
  let activeTilt = null;

  const resetTilt = (el) => {
    el.style.setProperty("--rx", "0deg");
    el.style.setProperty("--ry", "0deg");
    el.classList.remove("is-tilting");
  };

  document.addEventListener("pointermove", (e) => {
    if (!finePointer.matches || !(e.target instanceof Element)) return;

    const spot = e.target.closest("[data-spotlight]");
    if (spot) {
      const r = spot.getBoundingClientRect();
      spot.style.setProperty("--mx", `${e.clientX - r.left}px`);
      spot.style.setProperty("--my", `${e.clientY - r.top}px`);
    }

    const tilt = reduceMotion.matches ? null : e.target.closest("[data-tilt]");
    if (activeTilt && activeTilt !== tilt) resetTilt(activeTilt);
    activeTilt = tilt;
    if (!tilt) return;

    const r = tilt.getBoundingClientRect();
    const px = (e.clientX - r.left) / r.width;
    const py = (e.clientY - r.top) / r.height;
    const max = parseFloat(tilt.dataset.tilt) || 10;
    tilt.style.setProperty("--ry", `${((px - 0.5) * max * 2).toFixed(2)}deg`);
    tilt.style.setProperty("--rx", `${((0.5 - py) * max * 2).toFixed(2)}deg`);
    tilt.style.setProperty("--gx", `${(px * 100).toFixed(1)}%`);
    tilt.style.setProperty("--gy", `${(py * 100).toFixed(1)}%`);
    tilt.classList.add("is-tilting");
  }, { passive: true });

  document.documentElement.addEventListener("pointerleave", () => {
    if (activeTilt) { resetTilt(activeTilt); activeTilt = null; }
  });
})();

// Online / offline status for Blazor (Components/ConnectionStatus.razor).
window.readrNetwork = (() => {
const watchers = new Map();
let nextId = 0;

return {
  // Calls dotnet.SetOnline(true/false) now and whenever the connection changes. Returns an id for unwatch.
  watch(dotnet) {
    const id = ++nextId;
    const send = () => dotnet.invokeMethodAsync("SetOnline", navigator.onLine).catch(() => {});
    window.addEventListener("online", send);
    window.addEventListener("offline", send);
    watchers.set(id, send);
    send();
    return id;
  },
  unwatch(id) {
    const send = watchers.get(id);
    if (!send) return;
    window.removeEventListener("online", send);
    window.removeEventListener("offline", send);
    watchers.delete(id);
  }
};
})();

// Tells Blazor when the tab is hidden or closed, so the reader can save your place right away
// (Pages/Reader.razor). Returns an id for stop().
window.readrPage = (() => {
const handlers = new Map();
let nextId = 0;

return {
  onHidden(dotnet) {
    const id = ++nextId;
    const send = () => dotnet.invokeMethodAsync("OnPageHidden").catch(() => {});
    const onVisibility = () => { if (document.visibilityState === "hidden") send(); };
    document.addEventListener("visibilitychange", onVisibility);
    window.addEventListener("pagehide", send);
    handlers.set(id, { onVisibility, send });
    return id;
  },
  isWide: () => window.matchMedia("(min-width: 1024px)").matches,
  stop(id) {
    const h = handlers.get(id);
    if (!h) return;
    document.removeEventListener("visibilitychange", h.onVisibility);
    window.removeEventListener("pagehide", h.send);
    handlers.delete(id);
  }
};
})();


// App-wide keyboard shortcuts (Components/ShortcutHost.razor). The reader has its own (wwwroot/js/reader.js).
//   /  focuses the search box on the page (an element with data-search)
//   n l g m a ?  are passed to Blazor
// Ignored while typing, while a dialog is open, or when Ctrl/Cmd/Alt is held.
window.readrShortcuts = (() => {
const KEYS = ["n", "l", "g", "m", "a", "?"];
let dotnet = null;

document.addEventListener("keydown", (e) => {
  if (!dotnet || e.ctrlKey || e.metaKey || e.altKey || e.repeat) return;

  const t = e.target;
  const tag = (t?.tagName ?? "").toLowerCase();
  if (tag === "input" || tag === "textarea" || tag === "select" || t?.isContentEditable) {
    if (e.key === "Escape") t.blur();
    return;
  }
  if (document.querySelector('[role="dialog"]')) return;

  if (e.key === "/") {
    const search = document.querySelector("[data-search]");
    if (search) { e.preventDefault(); search.focus(); search.select?.(); }
    return;
  }
  if (!KEYS.includes(e.key)) return;

  e.preventDefault();
  dotnet.invokeMethodAsync("OnShortcut", e.key).catch(() => {});
});

return {
  register(ref) { dotnet = ref; },
  unregister() { dotnet = null; }
};
})();