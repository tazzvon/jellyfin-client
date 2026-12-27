const { contextBridge, ipcRenderer } = require('electron');

contextBridge.exposeInMainWorld('frogfinNative', {
  post: (msg) => ipcRenderer.send('host-message', msg),
  listen: (fn) => ipcRenderer.on('host-message', (_e, data) => fn(data)),
});
