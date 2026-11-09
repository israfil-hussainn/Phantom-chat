const sleep = (ms) => new Promise(r => setTimeout(r, ms));

// ============ OFFSCREEN DOCUMENT (holds WebSocket) ============
// WebSocket lives in offscreen.js — service workers can be suspended and
// some Chrome versions lack WS support there; offscreen docs are stable.

async function ensureOffscreen() {
  try {
    const existing = await chrome.runtime.getContexts({
      contextTypes: ['OFFSCREEN_DOCUMENT'],
      documentUrls: [chrome.runtime.getURL('offscreen.html')]
    });
    if (existing.length > 0) return;
    await chrome.offscreen.createDocument({
      url: 'offscreen.html',
      reasons: [chrome.offscreen.Reason.WORKERS || 'DOM_PARSER'],
      justification: 'Maintain WebSocket connection to the native PhantomChat app'
    });
  } catch (e) { console.error('[BG] offscreen failed', e); }
}
ensureOffscreen();

// Track the tab whose content script last talked to us (ping/insert/etc).
// WS_RECV goes there instead of blindly using the active tab — the quiz
// page may be in a background tab or another window.
let lastContentTabId = null;

function sendToContentTab(payload) {
  const deliver = (tabId) => {
    try {
      const p = chrome.tabs.sendMessage(tabId, { type: 'WS_RECV', payload });
      if (p && p.catch) p.catch(() => {});
    } catch (e) {}
  };
  if (lastContentTabId != null) {
    chrome.tabs.get(lastContentTabId, (tab) => {
      if (chrome.runtime.lastError || !tab) {
        lastContentTabId = null;
        fallbackActive();
      } else deliver(lastContentTabId);
    });
  } else fallbackActive();

  function fallbackActive() {
    chrome.tabs.query({ active: true, currentWindow: true }, (tabs) => {
      if (tabs && tabs[0] && tabs[0].id != null) deliver(tabs[0].id);
    });
  }
}

// Messages from offscreen (native app -> extension) go to the content tab
chrome.runtime.onMessage.addListener((msg) => {
  if (msg && msg.type === 'WS_FROM_SERVER') {
    sendToContentTab(msg.payload);
  }
});

chrome.runtime.onMessage.addListener((msg, sender, sendResponse) => {
  if (msg.type === 'WS_SEND') {
    if (sender.tab && sender.tab.id != null) lastContentTabId = sender.tab.id;
    try {
      const p = chrome.runtime.sendMessage({ type: 'WS_TO_SERVER', payload: msg.payload });
      if (p && p.catch) p.catch(() => {});
    } catch (e) {}
    sendResponse({ ok: true });
    return false;
  }
  if (msg.type === 'CAPTURE_ELEMENT') {
    const tabId = sender.tab.id;
    (async () => {
      try {
        await chrome.debugger.attach({ tabId }, '1.3');
        const evalRect = () => chrome.debugger.sendCommand({ tabId }, 'Runtime.evaluate', {
          expression: `(() => {
            const el = document.querySelector(${JSON.stringify(msg.selector)});
            if (!el) return null;
            el.scrollIntoView({ block: 'center', behavior: 'instant' });
            const r = el.getBoundingClientRect();
            return { x: r.x + window.scrollX, y: r.y + window.scrollY, width: r.width, height: r.height };
          })()`,
          returnByValue: true
        });
        await evalRect();
        await sleep(350);
        const res = await evalRect();
        const r = res && res.result && res.result.value;
        if (!r) { await chrome.debugger.detach({ tabId }); sendResponse({ success: false, error: 'element not found' }); return; }
        const shot = await chrome.debugger.sendCommand({ tabId }, 'Page.captureScreenshot', {
          format: 'png',
          clip: { x: r.x, y: r.y, width: r.width, height: r.height, scale: 1 }
        });
        await chrome.debugger.detach({ tabId });
        sendResponse({ success: true, data: shot.data });
      } catch (err) {
        try { await chrome.debugger.detach({ tabId }); } catch (e) {}
        sendResponse({ success: false, error: err.message });
      }
    })();
    return true;
  }
  if (msg.type !== 'TRUSTED_TYPE') return;
  const tabId = sender.tab.id;
  const { selector, text, submit } = msg;

  (async () => {
    try {
      await chrome.debugger.attach({ tabId }, '1.3');

      await chrome.debugger.sendCommand({ tabId }, 'Runtime.evaluate', {
        expression: `document.querySelector(${JSON.stringify(selector)})?.focus()`
      });
      await sleep(100);

      const isPunct = (c) => /[.,!?;:'"()\[\]{}\-–—/\\@#$%^&*+=<>|~`]/.test(c);
      const isLetter = (c) => /[a-zA-Z]/.test(c);
      let sincePause = 0;

      const sendChar = async (c) => {
        if (c === '\n') {
          await chrome.debugger.sendCommand({ tabId }, 'Input.dispatchKeyEvent',
            { type: 'keyDown', key: 'Enter', code: 'Enter', windowsVirtualKeyCode: 13 });
          await chrome.debugger.sendCommand({ tabId }, 'Input.dispatchKeyEvent',
            { type: 'keyUp', key: 'Enter', code: 'Enter', windowsVirtualKeyCode: 13 });
        } else {
          await chrome.debugger.sendCommand({ tabId }, 'Input.dispatchKeyEvent',
            { type: 'char', text: c });
        }
      };
      const sendBackspace = async () => {
        await chrome.debugger.sendCommand({ tabId }, 'Input.dispatchKeyEvent',
          { type: 'keyDown', key: 'Backspace', code: 'Backspace', windowsVirtualKeyCode: 8 });
        await chrome.debugger.sendCommand({ tabId }, 'Input.dispatchKeyEvent',
          { type: 'keyUp', key: 'Backspace', code: 'Backspace', windowsVirtualKeyCode: 8 });
      };

      for (let i = 0; i < text.length; i++) {
        const ch = text[i];

        // occasional "thinking" pause every ~12-30 chars
        sincePause++;
        if (sincePause > 12 + Math.floor(Math.random() * 18)) {
          sincePause = 0;
          await sleep(350 + Math.random() * 900);
        }

        // rare typo on letters: type wrong char, pause, backspace, retype correct
        if (isLetter(ch) && Math.random() < 0.035) {
          const wrong = String.fromCharCode(ch.charCodeAt(0) + (Math.random() < 0.5 ? -1 : 1));
          await sendChar(wrong);
          await sleep(120 + Math.random() * 250);
          await sendBackspace();
          await sleep(180 + Math.random() * 350);
        }

        await sendChar(ch);

        // human rhythm: base speed + extra pause after space/punctuation/newline
        let delay = 50 + Math.random() * 120;
        if (ch === ' ') delay += 80 + Math.random() * 140;
        else if (isPunct(ch)) delay += 200 + Math.random() * 380;
        else if (ch === '\n') delay = 550 + Math.random() * 800;
        await sleep(delay);
      }

      if (submit) {
        await sleep(150);
        await chrome.debugger.sendCommand({ tabId }, 'Input.dispatchKeyEvent',
          { type: 'keyDown', key: 'Enter', code: 'Enter', windowsVirtualKeyCode: 13 });
        await chrome.debugger.sendCommand({ tabId }, 'Input.dispatchKeyEvent',
          { type: 'keyUp', key: 'Enter', code: 'Enter', windowsVirtualKeyCode: 13 });
      }

      await chrome.debugger.detach({ tabId });
      sendResponse({ success: true });
    } catch (err) {
      try { await chrome.debugger.detach({ tabId }); } catch(e) {}
      sendResponse({ success: false, error: err.message });
    }
  })();

  return true;
});