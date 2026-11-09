// ============ DOM UTILITIES ============

// Track last focused editable field (for insert target)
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

function extSend(msg, cb) {
  try {
    if (!chrome.runtime || !chrome.runtime.id) { if (cb) cb(null); return; }
    chrome.runtime.sendMessage(msg, (res) => {
      if (chrome.runtime.lastError) { if (cb) cb(null); return; }
      if (cb) cb(res);
    });
  } catch (e) { if (cb) cb(null); }
}

function findInsertTarget() {
  const isEditable = (el) => el && (el.tagName === 'INPUT' || el.tagName === 'TEXTAREA' || el.isContentEditable);
  if (lastFocused && document.contains(lastFocused) && isEditable(lastFocused)) return lastFocused;
  const ae = document.activeElement;
  if (isEditable(ae)) return ae;
  const candidates = document.querySelectorAll(
    'textarea, input[type="text"], input[type="search"], input[type="email"], input[type="url"], input[type="tel"], input:not([type]), [contenteditable="true"]');
  for (const el of candidates) {
    if (isVisible(el)) return el;
  }
  return null;
}

function cssEsc(s) { return window.CSS && CSS.escape ? CSS.escape(s) : String(s); }

function isVisible(el) {
  const r = el.getBoundingClientRect();
  const cs = getComputedStyle(el);
  return r.width > 0 && r.height > 0 && cs.visibility !== 'hidden' && cs.display !== 'none';
}

function getFieldLabel(el) {
  let label = el.getAttribute('aria-label') || el.getAttribute('placeholder') || '';
  if (el.id) {
    const lbl = document.querySelector('label[for="' + cssEsc(el.id) + '"]');
    if (lbl && lbl.innerText.trim()) label = lbl.innerText.trim();
  }
  if (!label && el.closest('label')) label = el.closest('label').innerText.trim();
  if (!label) {
    let n = el.previousElementSibling;
    while (n && !label) {
      if (n.innerText && n.innerText.trim()) label = n.innerText.trim();
      n = n.previousElementSibling;
    }
  }
  if (!label) {
    const p = el.closest('div,td,li,section,fieldset,form') || el.parentElement;
    if (p) {
      const t = (p.innerText || '').trim();
      if (t && t.length < 150) label = t.split('\n')[0].trim();
    }
  }
  if (!label) label = el.name || el.id || '';
  return String(label).slice(0, 120);
}

function setNativeValue(el, value) {
  const proto = el.tagName === 'TEXTAREA' ? HTMLTextAreaElement.prototype : HTMLInputElement.prototype;
  const setter = Object.getOwnPropertyDescriptor(proto, 'value');
  if (setter && setter.set) setter.set.call(el, value); else el.value = value;
  el.dispatchEvent(new Event('input', { bubbles: true }));
  el.dispatchEvent(new Event('change', { bubbles: true }));
}

function isTextLike(el) {
  const tag = el.tagName.toLowerCase();
  if (tag === 'textarea') return true;
  if (el.isContentEditable) return true;
  if (tag !== 'input') return false;
  const t = String(el.type || 'text').toLowerCase();
  return ['text', 'search', 'email', 'url', 'tel', 'number', 'password', ''].includes(t);
}
