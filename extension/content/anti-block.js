// ============ ANTI-BLOCK: focus/visibility bypass ============
(function () {
  const ov = (o, p, v) => { try { Object.defineProperty(o, p, { get: () => v, configurable: true }); } catch(e){} };
  ov(document, 'hidden', false);
  ov(document, 'visibilityState', 'visible');
  ov(document, 'webkitHidden', false);
  ov(document, 'webkitVisibilityState', 'visible');
  ov(document, 'hasFocus', () => true);
  ov(window, 'hasFocus', () => true);

  ['visibilitychange','webkitvisibilitychange','blur','pagehide','freeze'].forEach(evt => {
    document.addEventListener(evt, e => e.stopImmediatePropagation(), true);
    window.addEventListener(evt, e => e.stopImmediatePropagation(), true);
  });

  setInterval(() => {
    ov(document, 'hidden', false);
    ov(document, 'visibilityState', 'visible');
    ov(document, 'hasFocus', () => true);
    ov(window, 'hasFocus', () => true);
  }, 500);
})();

// ============ ANTI-BLOCK: text selection unblock ============
(function () {
  const s = document.createElement('style');
  s.textContent = `* { user-select: text !important; -webkit-user-select: text !important; }`;
  (document.head || document.documentElement).appendChild(s);
  ['selectstart','mousedown','contextmenu'].forEach(evt => {
    window.addEventListener(evt, e => e.stopImmediatePropagation(), true);
    document.addEventListener(evt, e => e.stopImmediatePropagation(), true);
  });
  document.onselectstart = null;
  document.oncopy = null;
  document.oncontextmenu = null;
})();

// ============ ANTI-BLOCK: selection + copy unblock ============
(function () {
  const style = document.createElement('style');
  style.textContent = `
    * { user-select: text !important; -webkit-user-select: text !important; }
    * { -webkit-touch-callout: default !important; }
  `;
  (document.head || document.documentElement).appendChild(style);

  ['selectstart', 'mousedown', 'contextmenu', 'copy', 'cut', 'beforecopy'].forEach(evt => {
    window.addEventListener(evt, e => {
      if (e.target.closest && e.target.closest('#ai-chatbot-panel')) return;
      e.stopImmediatePropagation();
    }, true);
    document.addEventListener(evt, e => {
      if (e.target.closest && e.target.closest('#ai-chatbot-panel')) return;
      e.stopImmediatePropagation();
    }, true);
  });

  document.onselectstart = null;
  document.oncopy = null;
  document.oncut = null;
  document.oncontextmenu = null;
  document.onmousedown = null;
  document.onbeforecopy = null;

  const obsTarget = document.body || document.documentElement;
  if (obsTarget) {
    new MutationObserver(() => {
      document.querySelectorAll('[style*="user-select"], [unselectable]').forEach(el => {
        el.style.userSelect = 'text';
        el.style.webkitUserSelect = 'text';
        el.removeAttribute('unselectable');
        el.removeAttribute('onselectstart');
        el.removeAttribute('onmousedown');
      });
    }).observe(obsTarget, { attributes: true, subtree: true, childList: true });
  }

  window.__safeCopy = function () {
    const sel = window.getSelection();
    if (!sel || sel.rangeCount === 0) return false;
    const text = sel.toString();
    if (!text) return false;
    const ta = document.createElement('textarea');
    ta.value = text;
    ta.style.position = 'fixed';
    ta.style.opacity = '0';
    document.body.appendChild(ta);
    ta.select();
    let ok = false;
    try { ok = document.execCommand('copy'); } catch (e) { ok = false; }
    document.body.removeChild(ta);
    return ok;
  };
})();

// ============ ANTI-BLOCK: key unblock ============
(function () {
  ['keydown','keyup','keypress'].forEach(evt => {
    window.addEventListener(evt, e => e.stopImmediatePropagation(), true);
  });
})();
