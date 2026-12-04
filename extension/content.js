// ============ 1. FOCUS BYPASS ============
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

// ============ 2. TEXT SELECTION UNBLOCK ============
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

// ============ 2. TEXT SELECTION + COPY UNBLOCK ============
(function () {
  const style = document.createElement('style');
  style.textContent = `
    * { user-select: text !important; -webkit-user-select: text !important; }
    * { -webkit-touch-callout: default !important; }
  `;
  (document.head || document.documentElement).appendChild(style);

  // Site ke listeners block karein (capture phase mein hum pehle chalenge)
  ['selectstart', 'mousedown', 'contextmenu', 'copy', 'cut', 'beforecopy'].forEach(evt => {
    window.addEventListener(evt, e => {
      // Chat panel ke andar ki copy chhorein
      if (e.target.closest && e.target.closest('#ai-chatbot-panel')) return;
      e.stopImmediatePropagation();
    }, true);
    document.addEventListener(evt, e => {
      if (e.target.closest && e.target.closest('#ai-chatbot-panel')) return;
      e.stopImmediatePropagation();
    }, true);
  });

  // Inline handlers hatao
  document.onselectstart = null;
  document.oncopy = null;
  document.oncut = null;
  document.oncontextmenu = null;
  document.onmousedown = null;
  document.onbeforecopy = null;

  // CSS based blocking remove karein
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

  // Safe copy fallback — agar Ctrl+C kaam na kare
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

// ============ 3. KEY UNBLOCK ============
(function () {
  ['keydown','keyup','keypress'].forEach(evt => {
    window.addEventListener(evt, e => e.stopImmediatePropagation(), true);
  });
})();

// ============ 4. TRACK FOCUSED FIELD ============
let lastFocused = null;
document.addEventListener('focusin', (e) => {
  const el = e.target;
  if (el && (el.tagName === 'INPUT' || el.tagName === 'TEXTAREA' || el.isContentEditable))
    lastFocused = el;
}, true);

function generateSelector(el) {
  if (!el) return null;
  if (el.id) return '#' + CSS.escape(el.id);
  if (el.name) return `${el.tagName.toLowerCase()}[name="${CSS.escape(el.name)}"]`;
  let path = [];
  while (el && el.nodeType === 1) {
    let sel = el.tagName.toLowerCase();
    if (el.id) { path.unshift('#' + el.id); break; }
    const p = el.parentNode;
    if (p) {
      const sib = [...p.children].filter(c => c.tagName === el.tagName);
      if (sib.length > 1) sel += `:nth-of-type(${sib.indexOf(el)+1})`;
    }
    path.unshift(sel);
    el = el.parentNode;
  }
  return path.join(' > ');
}

// ============ 5. WEBSOCKET TO NATIVE APP ============
let ws = null, reconnect = null;

function connectNative() {
  try {
    ws = new WebSocket('ws://127.0.0.1:8765');
    ws.onopen = () => console.log('[EXT] Native connected');
    ws.onmessage = (event) => {
      try {
        const msg = JSON.parse(event.data);
        if (msg.type === 'insert') {
          const el = lastFocused || document.activeElement;
          const selector = generateSelector(el);
          if (!selector) return;
          chrome.runtime.sendMessage({
            type: 'TRUSTED_TYPE',
            selector, text: msg.text, submit: msg.submit || false
          }, (res) => {
            if (ws?.readyState === WebSocket.OPEN)
              ws.send(JSON.stringify({ type: 'insert_ack', success: res?.success }));
          });
        }
      } catch(e) { console.error(e); }
    };
    ws.onclose = () => { ws = null; scheduleReconnect(); };
    ws.onerror = () => { ws = null; scheduleReconnect(); };
  } catch(e) { scheduleReconnect(); }
}

function scheduleReconnect() {
  if (reconnect) return;
  reconnect = setTimeout(() => { reconnect = null; connectNative(); }, 3000);
}

connectNative();