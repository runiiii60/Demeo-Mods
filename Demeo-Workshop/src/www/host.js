// Gives the page the file services it expects (window.claude), served by the Windows app or the macOS app.
// Only files and downloads exist here: no AI, no shared database, no network.
(() => {
  const mac = window.webkit && window.webkit.messageHandlers && window.webkit.messageHandlers.host;
  const waiting = new Map();
  let lastId = 0;
  const answer = m => {
    const p = waiting.get(m.id);
    if (!p) return;
    waiting.delete(m.id);
    m.error ? p.reject(new Error(m.error)) : p.resolve(m.value);
  };
  if (mac) window.hostAnswer = answer;
  else chrome.webview.addEventListener('message', e => answer(e.data));
  const call = (op, ...args) => new Promise((resolve, reject) => {
    const id = ++lastId;
    waiting.set(id, { resolve, reject });
    (mac || chrome.webview).postMessage(JSON.stringify({ id, op, args }));
  });
  // WebKit gives no clipboard to a page served by an app
  if (mac) Object.defineProperty(navigator, 'clipboard', { value: { writeText: text => call('copy', text) } });
  const services = {
    desktop: { fs: {
      exists: p => call('exists', p),
      stat: p => call('stat', p),
      readdir: p => call('readdir', p),
      readFile: p => call('readFile', p),
      writeFile: (p, text) => call('writeFile', p, text),
      copyFile: (from, to) => call('copyFile', from, to),
      mkdir: p => call('mkdir', p)
    } },
    downloads: { save: async ({ filename, data }) => {
      if (!await call('save', filename, data)) throw Object.assign(new Error('declined'), { code: 'declined' });
    } }
  };
  window.claude = { mac: !!mac, use: async name => services[name] || null };
})();
