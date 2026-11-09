// ============ PAGE TOOLS: scan / read / fill / click ============

function scanPage() {
  const fields = [];
  const seen = new Set();
  const fieldSelector = 'input, textarea, select, [contenteditable="true"], [role="radio"], [role="checkbox"], [role="option"], [role="switch"]';
  document.querySelectorAll(fieldSelector).forEach(el => {
    try {
      if (seen.has(el)) return;
      seen.add(el);
      if (!isVisible(el)) return;
      const rawType = el.type;
      let type = String(rawType || (el.isContentEditable ? 'contenteditable' : '')).toLowerCase();
      const role = el.getAttribute('role');
      if (!type || type === 'div' || type === '') {
        if (role === 'radio') type = 'radio';
        else if (role === 'checkbox' || role === 'switch') type = 'checkbox';
        else if (role === 'option') type = 'option';
        else if (el.isContentEditable) type = 'contenteditable';
        else type = el.tagName.toLowerCase();
      }
      if (type === 'hidden' || type === 'submit' || type === 'button' || type === 'reset' || type === 'image') return;
      const f = {
        selector: generateSelector(el),
        tag: el.tagName.toLowerCase(),
        type: type,
        label: getFieldLabel(el),
        name: String(el.name || ''),
        id: String(el.id || ''),
        placeholder: String(el.placeholder || ''),
        required: !!el.required,
        currentValue: String(el.value || el.innerText || '').slice(0, 80)
      };
      if (el.tagName === 'SELECT' && el.options) {
        f.options = [...el.options].map(o => ({ value: o.value, text: o.textContent.trim() })).slice(0, 50);
      }
      fields.push(f);
    } catch (e) { /* skip broken element */ }
  });
  // hidden radio/checkbox inputs — quiz UIs often hide the input and style the label
  document.querySelectorAll('input[type="radio"], input[type="checkbox"]').forEach(el => {
    try {
      if (seen.has(el) || isVisible(el)) return;
      let lbl = el.id ? document.querySelector('label[for="' + cssEsc(el.id) + '"]') : null;
      if (!lbl) lbl = el.closest('label');
      const target = lbl || el.parentElement || el;
      if (!isVisible(target)) return;
      seen.add(el);
      fields.push({
        selector: generateSelector(el),
        tag: 'input',
        type: el.type,
        label: (getFieldLabel(el) || (lbl ? lbl.innerText.trim() : '') || '').slice(0, 120),
        name: String(el.name || ''),
        id: String(el.id || ''),
        placeholder: '',
        required: !!el.required,
        currentValue: String(el.checked ? 'checked' : ''),
        hiddenInput: true
      });
    } catch (e) { /* skip */ }
  });

  // option-like containers (custom quiz UIs: div/li with option/answer/choice class)
  let optCount = 0;
  document.querySelectorAll('[class*="option" i], [class*="answer" i], [class*="choice" i], [class*="alternative" i]').forEach(el => {
    try {
      if (optCount >= 150) return;
      if (seen.has(el) || !isVisible(el)) return;
      if (el.querySelector('input, select, textarea, button, a, [role="radio"], [role="checkbox"], [role="option"]')) return;
      const t = (el.innerText || '').replace(/\s+/g, ' ').trim();
      if (!t || t.length > 200) return;
      seen.add(el);
      optCount++;
      fields.push({
        selector: generateSelector(el),
        tag: el.tagName.toLowerCase(),
        type: 'option',
        label: t.slice(0, 120),
        name: '', id: '', placeholder: '', required: false, currentValue: ''
      });
    } catch (e) { /* skip */ }
  });

  const buttons = [];
  document.querySelectorAll('button, input[type="submit"], input[type="button"], input[type="reset"], [role="button"]').forEach(el => {
    try {
      if (!isVisible(el)) return;
      buttons.push({
        selector: generateSelector(el),
        text: String(el.innerText || el.value || el.getAttribute('aria-label') || '').trim().slice(0, 80),
        type: String(el.type || '').toLowerCase()
      });
    } catch (e) { /* skip broken element */ }
  });
  // generic clickable elements — catches custom quiz options regardless of class names
  const clickables = [];
  const skipTags = new Set(['SCRIPT', 'STYLE', 'SVG', 'PATH', 'IMG', 'INPUT', 'SELECT', 'TEXTAREA', 'BUTTON', 'A', 'LABEL', 'HTML', 'BODY', 'HEAD']);
  const all = document.querySelectorAll('body *');
  for (let idx = 0; idx < all.length && clickables.length < 120; idx++) {
    const el = all[idx];
    try {
      if (seen.has(el) || !isVisible(el)) continue;
      if (skipTags.has(el.tagName)) continue;
      let anc = el.parentElement, dup = false;
      while (anc && anc !== document.body) { if (seen.has(anc)) { dup = true; break; } anc = anc.parentElement; }
      if (dup) continue;
      const cs = getComputedStyle(el);
      if (cs.cursor !== 'pointer') continue;
      const t = (el.innerText || '').replace(/\s+/g, ' ').trim();
      if (!t || t.length > 150) continue;
      if (el.querySelector('input, select, textarea, button, a, [role="radio"], [role="checkbox"], [role="option"], [role="button"]')) continue;
      seen.add(el);
      clickables.push({
        selector: generateSelector(el),
        tag: el.tagName.toLowerCase(),
        text: t.slice(0, 120),
        type: 'clickable'
      });
    } catch (e) { /* skip */ }
  }

  const images = [];
  document.querySelectorAll('img').forEach(el => {
    try {
      if (!isVisible(el)) return;
      const r = el.getBoundingClientRect();
      if (r.width < 60 || r.height < 60) return;
      const src = String(el.currentSrc || el.src || '');
      if (!src || src.startsWith('data:image/gif') || src.startsWith('data:image/svg')) return;
      let nearText = '';
      let n = el.previousElementSibling;
      while (n && !nearText) {
        if (n.innerText && n.innerText.trim()) nearText = n.innerText.trim();
        n = n.previousElementSibling;
      }
      if (!nearText) {
        const p = el.closest('div,td,li,section,fieldset,form') || el.parentElement;
        if (p) {
          const t = (p.innerText || '').replace(/\s+/g, ' ').trim();
          if (t && t.length < 200) nearText = t.slice(0, 120);
        }
      }
      images.push({
        selector: generateSelector(el),
        alt: String(el.alt || '').slice(0, 120),
        width: Math.round(r.width),
        height: Math.round(r.height),
        nearText: nearText.slice(0, 120)
      });
    } catch (e) { /* skip broken element */ }
  });
  images.sort((a, b) => (b.width * b.height) - (a.width * a.height));
  return { url: location.href, title: document.title, fields, buttons, clickables, images: images.slice(0, 15) };
}

function readPage() {
  const text = ((document.body && document.body.innerText) || '').replace(/\s+/g, ' ').trim().slice(0, 8000);
  const links = [...document.querySelectorAll('a[href]')].filter(isVisible).slice(0, 60)
    .map(a => ({ text: (a.innerText || '').trim().slice(0, 80), href: a.href }));
  return { url: location.href, title: document.title, text, links };
}

async function fillField(selector, value) {
  const el = document.querySelector(selector);
  if (!el) return { success: false, error: 'element not found: ' + selector };
  const tag = el.tagName.toLowerCase();
  const type = (el.type || '').toLowerCase();
  try {
    if (tag === 'select') {
      const opts = [...el.options];
      const v = String(value).toLowerCase();
      const opt = opts.find(o => o.value === value)
        || opts.find(o => o.textContent.trim().toLowerCase() === v)
        || opts.find(o => o.textContent.trim().toLowerCase().includes(v));
      if (!opt) return { success: false, error: 'no matching option for "' + value + '"' };
      el.value = opt.value;
      el.dispatchEvent(new Event('input', { bubbles: true }));
      el.dispatchEvent(new Event('change', { bubbles: true }));
      return { success: true };
    }
    const role = el.getAttribute('role');
    if (type === 'checkbox' || type === 'radio' || role === 'checkbox' || role === 'radio' || role === 'option' || role === 'switch') {
      const v = String(value).trim();
      const vl = v.toLowerCase();
      const truthy = /^(true|yes|1|check|on|x|correct|select|tick)$/i.test(v);
      let want = truthy;
      if (!truthy && v) {
        const lbl = getFieldLabel(el).toLowerCase();
        const ownText = String(el.innerText || '').toLowerCase();
        const ev = String(el.value || '').toLowerCase();
        const eid = String(el.id || '').toLowerCase();
        want = vl === ev || vl === eid
          || (lbl.length > 0 && (lbl === vl || lbl.includes(vl) || vl.includes(lbl)))
          || (ownText.length > 0 && ownText.length < 200 && (ownText === vl || ownText.includes(vl)));
      }
      const isChecked = el.checked !== undefined ? el.checked
        : (el.getAttribute('aria-checked') === 'true');
      if (isChecked !== want) {
        let clickTarget = el;
        if (!isVisible(el)) {
          const lbl = (el.id && document.querySelector('label[for="' + cssEsc(el.id) + '"]')) || el.closest('label');
          if (lbl) clickTarget = lbl;
        }
        clickTarget.click();
      }
      return { success: true };
    }
    if (el.isContentEditable) {
      el.focus();
      el.innerText = value;
      el.dispatchEvent(new Event('input', { bubbles: true }));
      return { success: true };
    }
    if (tag !== 'input' && tag !== 'textarea' && tag !== 'select') {
      // custom clickable option container (div/li/span quiz options)
      const v = String(value).trim();
      const truthy = /^(true|yes|1|check|on|x|correct|select|tick)$/i.test(v);
      if (truthy) {
        el.scrollIntoView({ block: 'center', behavior: 'smooth' });
        await new Promise(r => setTimeout(r, 250));
        el.click();
        return { success: true };
      }
      return { success: false, error: 'not a fillable element' };
    }
    setNativeValue(el, value);
    return { success: true };
  } catch (e) { return { success: false, error: e.message }; }
}

async function clickElement(selector, textHint) {
  let el = null;
  try { el = document.querySelector(selector); } catch (e) { el = null; }
  // Fallback: selector stale (SPA re-render) — find element by visible text hint
  if (!el && textHint) {
    const hint = String(textHint).toLowerCase().trim();
    if (hint) {
      let best = null, bestLen = Infinity;
      const cands = document.querySelectorAll('button, a, [role="button"], [role="radio"], [role="checkbox"], [role="option"], [role="tab"], [class*="option" i], [class*="answer" i], [class*="choice" i], li, div, span');
      for (const c of cands) {
        try {
          if (!isVisible(c)) continue;
          const t = (c.innerText || '').replace(/\s+/g, ' ').trim().toLowerCase();
          if (!t || t.length > 150) continue;
          if (t === hint || t.includes(hint) || hint.includes(t)) {
            if (t.length < bestLen) { best = c; bestLen = t.length; }
          }
        } catch (e) { /* skip */ }
      }
      el = best;
    }
  }
  if (!el) return { success: false, error: 'element not found: ' + selector };
  el.scrollIntoView({ block: 'center', behavior: 'smooth' });
  await new Promise(r => setTimeout(r, 400));
  try {
    el.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }));
    el.dispatchEvent(new MouseEvent('mousedown', { bubbles: true }));
    el.click();
    el.dispatchEvent(new MouseEvent('mouseup', { bubbles: true }));
    el.dispatchEvent(new PointerEvent('pointerup', { bubbles: true }));
  } catch (e) { /* click anyway */ }
  return { success: true };
}
