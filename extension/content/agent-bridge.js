// ============ AGENT BRIDGE: native app <-> page ============

// WebSocket lives in background.js (service worker) because real sites'
// CSP blocks content-script WebSockets. Content script only relays messages.

function wsSend(obj) {
  extSend({ type: 'WS_SEND', payload: JSON.stringify(obj) });
}

function handleNativeMessage(msg) {
  try {
    if (msg.type === 'insert') {
      const el = findInsertTarget();
      if (!el) { wsSend({ type: 'insert_ack', success: false }); return; }
      const selector = generateSelector(el);
      if (!selector) return;
      extSend({
        type: 'TRUSTED_TYPE',
        selector: selector,
        text: msg.text,
        submit: msg.submit || false
      }, (res) => {
        wsSend({ type: 'insert_ack', success: !!(res && res.success) });
      });
    } else if (msg.type === 'scan_page') {
      let data;
      try { data = scanPage(); }
      catch (e) { data = { url: location.href, title: document.title, fields: [], buttons: [], images: [], error: String(e && e.message || e) }; }
      wsSend({ type: 'page_scan', requestId: msg.requestId, data: data });
    } else if (msg.type === 'read_page') {
      wsSend({ type: 'page_content', requestId: msg.requestId, data: readPage() });
    } else if (msg.type === 'fill_field') {
      const el = document.querySelector(msg.selector);
      if (el && isTextLike(el)) {
        try { setNativeValue(el, ''); } catch (e) {}
        extSend({
          type: 'TRUSTED_TYPE',
          selector: msg.selector,
          text: String(msg.value == null ? '' : msg.value),
          submit: false
        }, (res) => {
          wsSend({
            type: 'action_result', requestId: msg.requestId, action: 'fill',
            success: !!(res && res.success), error: (res && res.error) || null
          });
        });
      } else {
        fillField(msg.selector, msg.value).then(r => {
          wsSend({ type: 'action_result', requestId: msg.requestId, action: 'fill', success: r.success, error: r.error || null });
        });
      }
    } else if (msg.type === 'click_element') {
      clickElement(msg.selector, msg.textHint).then(r => {
        wsSend({ type: 'action_result', requestId: msg.requestId, action: 'click', success: r.success, error: r.error || null });
      });
    } else if (msg.type === 'capture_element') {
      extSend({ type: 'CAPTURE_ELEMENT', selector: msg.selector }, (res) => {
        wsSend({
          type: 'element_capture', requestId: msg.requestId,
          success: !!(res && res.success), data: (res && res.data) || null,
          error: (res && res.error) || null
        });
      });
    } else if (msg.type === 'navigate') {
      wsSend({ type: 'action_result', requestId: msg.requestId, action: 'navigate', success: true });
      location.href = msg.url;
    }
  } catch(e) { console.error(e); }
}

chrome.runtime.onMessage.addListener((m) => {
  if (m && m.type === 'WS_RECV') {
    try { handleNativeMessage(JSON.parse(m.payload)); } catch(e) { console.error(e); }
  }
});

// keep-alive ping so the MV3 service worker stays alive
setInterval(() => wsSend({ type: 'ping' }), 25000);
