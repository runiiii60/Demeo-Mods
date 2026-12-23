// Gives the page the file services it expects (window.claude), served by the Windows app.
// Only files and downloads exist here: no AI, no shared database, no network.
(() => {
  const waiting = new Map();
  let lastId = 0;
  chrome.webview.addEventListener('message', e => {
    const m = e.data, p = waiting.get(m.id);
    if (!p) return;
    waiting.delete(m.id);
    m.error ? p.reject(new Error(m.error)) : p.resolve(m.value);
  });
  const call = (op, ...args) => new Promise((resolve, reject) => {
    const id = ++lastId;
    waiting.set(id, { resolve, reject });
    chrome.webview.postMessage(JSON.stringify({ id, op, args }));
  });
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
  window.claude = { use: async name => services[name] || null };
})();
