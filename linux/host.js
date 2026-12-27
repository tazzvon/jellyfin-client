// Presents the WebView2 interface that app.js expects, so the UI stays unmodified.
(() => {
  const c = window.__frogfinConfig;
  window.__tzHostMode = true;
  window.__tzHostAuth = c.auth;
  window.__tzHostDeviceId = c.deviceId;
  window.__tzHostServer = c.server;
  window.__tzHostVersion = c.version;
  window.chrome = window.chrome || {};
  window.chrome.webview = {
    postMessage: (m) => window.frogfinNative.post(m),
    addEventListener: (type, fn) => { if (type === 'message') window.frogfinNative.listen((data) => fn({ data })); },
  };
})();
