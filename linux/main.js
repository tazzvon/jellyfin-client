// Linux host for the FrogFin web UI. Replaces the Windows WinForms + WebView2 shell.
const { app, BrowserWindow, ipcMain, protocol, safeStorage, shell, dialog, net, session } = require('electron');
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const { pathToFileURL } = require('url');

const ORIGIN = 'app://frogfin';
const WEB = path.join(__dirname, 'web');
const VERSION = require('./package.json').version;

app.setName('FrogFin');
app.commandLine.appendSwitch('autoplay-policy', 'no-user-gesture-required');
// Deliberately not "secure": a secure origin would block plain-HTTP Jellyfin servers.
// The UI itself requires confirmation before using HTTP.
protocol.registerSchemesAsPrivileged([
  { scheme: 'app', privileges: { standard: true, supportFetchAPI: true, stream: true } },
]);

let storeFile;
let store = {};
let win;

const load = () => { try { store = JSON.parse(fs.readFileSync(storeFile, 'utf8')); } catch { store = {}; } };
const save = () => fs.writeFileSync(storeFile, JSON.stringify(store), { mode: 0o600 });

// basic_text means no keyring: the "encryption" key is hardcoded, so do not persist the token.
const keyringOk = () =>
  safeStorage.isEncryptionAvailable() && safeStorage.getSelectedStorageBackend() !== 'basic_text';

function readAuth() {
  if (!store.auth || !keyringOk()) return {};
  try { return JSON.parse(safeStorage.decryptString(Buffer.from(store.auth, 'base64'))); }
  catch { return {}; }
}

function hostConfig() {
  const auth = readAuth();
  return { auth, deviceId: store.deviceId, server: auth.server || store.server || '', version: VERSION };
}

let warned = false;
function onMessage(event, msg) {
  if (!msg || !event.senderFrame || !event.senderFrame.url.startsWith(ORIGIN + '/')) return;
  const reply = (data) => event.sender.send('host-message', data);
  switch (msg.type) {
    case 'saveAuth':
      if (keyringOk()) {
        store.auth = safeStorage.encryptString(JSON.stringify(msg.auth)).toString('base64');
        save();
      } else if (!warned) {
        warned = true;
        dialog.showMessageBox(win, {
          type: 'warning',
          message: 'No system keyring found',
          detail: 'Your sign-in will not be saved. Install and unlock gnome-keyring or KWallet to stay signed in.',
        });
      }
      break;
    case 'clearAuth':
      delete store.auth;
      save();
      break;
    case 'saveServer':
      store.server = String(msg.server);
      save();
      break;
    // Updates belong to pacman, so the in-app updater stays off.
    case 'updateCheck':
      reply({ type: 'updateInfo', ok: true, configured: false, current: VERSION });
      break;
    case 'updateInstall':
      reply({ type: 'updateError', error: 'Update FrogFin by rebuilding the Arch package.' });
      break;
  }
}

function serve(request) {
  const url = new URL(request.url);
  if (url.host !== 'frogfin') return new Response('Not found', { status: 404 });
  const name = url.pathname === '/' ? '/index.html' : decodeURIComponent(url.pathname);
  if (name === '/host-config.js') {
    const body = `window.__frogfinConfig=${JSON.stringify(hostConfig())};`;
    return new Response(body, { headers: { 'content-type': 'text/javascript', 'cache-control': 'no-store' } });
  }
  if (name === '/host.js') return net.fetch(pathToFileURL(path.join(__dirname, 'host.js')).href);
  const file = path.join(WEB, name);
  if (!file.startsWith(WEB + path.sep) || !fs.existsSync(file)) return new Response('Not found', { status: 404 });
  if (name === '/index.html') {
    const html = fs.readFileSync(file, 'utf8').replace(
      '<script src="/hls.min.js">',
      '<script src="/host-config.js"></script><script src="/host.js"></script><script src="/hls.min.js">');
    return new Response(html, { headers: { 'content-type': 'text/html; charset=utf-8' } });
  }
  return net.fetch(pathToFileURL(file).href);
}

const openExternal = (url) => { if (/^https?:/i.test(url)) shell.openExternal(url); };

function createWindow() {
  win = new BrowserWindow({
    width: 1280,
    height: 800,
    backgroundColor: '#000000',
    autoHideMenuBar: true,
    icon: path.join(WEB, 'icon-512.png'),
    webPreferences: { preload: path.join(__dirname, 'preload.js'), contextIsolation: true, sandbox: true },
  });
  win.setMenu(null);
  win.webContents.setWindowOpenHandler(({ url }) => { openExternal(url); return { action: 'deny' }; });
  win.webContents.on('will-navigate', (e, url) => {
    if (!url.startsWith(ORIGIN + '/')) { e.preventDefault(); openExternal(url); }
  });
  win.webContents.on('before-input-event', (e, input) => {
    if (input.type === 'keyDown' && input.key === 'F11') { win.setFullScreen(!win.isFullScreen()); e.preventDefault(); }
  });
  win.loadURL(ORIGIN + '/index.html');
}

if (!app.requestSingleInstanceLock()) {
  app.quit();
} else {
  app.on('second-instance', () => { if (win) { win.restore(); win.focus(); } });
  app.whenReady().then(async () => {
    storeFile = path.join(app.getPath('userData'), 'frogfin.json');
    load();
    if (process.argv.includes('--reset')) {
      store = {};
      await session.defaultSession.clearStorageData();
    }
    store.deviceId ||= 'frogfin-linux-' + crypto.randomUUID();
    save();
    protocol.handle('app', serve);
    ipcMain.on('host-message', onMessage);
    createWindow();
  });
  app.on('window-all-closed', () => app.quit());
}
