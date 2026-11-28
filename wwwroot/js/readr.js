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