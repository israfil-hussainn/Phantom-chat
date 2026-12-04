const sleep = (ms) => new Promise(r => setTimeout(r, ms));

chrome.runtime.onMessage.addListener((msg, sender, sendResponse) => {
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

      for (let i = 0; i < text.length; i++) {
        const ch = text[i];
        if (ch === '\n') {
          await chrome.debugger.sendCommand({ tabId }, 'Input.dispatchKeyEvent',
            { type: 'keyDown', key: 'Enter', code: 'Enter', windowsVirtualKeyCode: 13 });
          await chrome.debugger.sendCommand({ tabId }, 'Input.dispatchKeyEvent',
            { type: 'keyUp', key: 'Enter', code: 'Enter', windowsVirtualKeyCode: 13 });
        } else {
          await chrome.debugger.sendCommand({ tabId }, 'Input.dispatchKeyEvent',
            { type: 'char', text: ch });
        }
        await sleep(40 + Math.random() * 90);
        if (i > 0 && i % 10 === 0) await sleep(200 + Math.random() * 200);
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