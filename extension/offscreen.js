// Offscreen document: holds the WebSocket to the native app.
// Service workers can be suspended and some Chrome versions lack WS support there;
// offscreen documents are stable pages with full WebSocket support and no page CSP.

let ws = null;

function connectWS() {
  try {
    ws = new WebSocket('ws://127.0.0.1:8765');
    ws.onopen = () => console.log('[OFFSCREEN] Native connected');
    ws.onmessage = (event) => {
      try {
        const p = chrome.runtime.sendMessage({ type: 'WS_FROM_SERVER', payload: event.data });
        if (p && p.catch) p.catch(() => {});
      } catch (e) {}
    };
    ws.onclose = () => { ws = null; setTimeout(connectWS, 3000); };
    ws.onerror = () => { try { ws.close(); } catch (e) {} };
  } catch (e) { setTimeout(connectWS, 3000); }
}
connectWS();

chrome.runtime.onMessage.addListener((msg) => {
  if (msg && msg.type === 'WS_TO_SERVER') {
    if (ws && ws.readyState === WebSocket.OPEN) {
      try { ws.send(typeof msg.payload === 'string' ? msg.payload : JSON.stringify(msg.payload)); } catch (e) {}
    }
  }
});