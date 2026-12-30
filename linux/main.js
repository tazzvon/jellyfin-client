// Linux host for the FroggyFin web UI. Replaces the Windows WinForms + WebView2 shell.
const { app, BrowserWindow, ipcMain, protocol, safeStorage, shell, dialog, net, session, clipboard } = require('electron');
const { spawn } = require('child_process');
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const { pathToFileURL } = require('url');

const ORIGIN = 'app://frogfin';
const WEB = path.join(__dirname, 'web');
const VERSION = require('./package.json').version;
// GitHub release repo for in-app updates (same as the Windows build).
const REPO = 'tazzvon/jellyfin-client';
// Written by the packagers: "deb" or "arch". Absent in a source checkout.
const FLAVOR = (() => {
  try { return fs.readFileSync(path.join(__dirname, 'flavor'), 'utf8').trim(); } catch { return ''; }
})();

app.setName('FroggyFin');
try {
  const cfgRoot = app.getPath('appData');
  const oldData = path.join(cfgRoot, 'FrogFin');
  const newData = path.join(cfgRoot, 'FroggyFin');
  if (!fs.existsSync(newData) && fs.existsSync(oldData)) {
    fs.cpSync(oldData, newData, { recursive: true });
  }
} catch (e) {}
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
const keyringOk = async () =>
  (safeStorage.isEncryptionAvailableAsync ? await safeStorage.isEncryptionAvailableAsync() : safeStorage.isEncryptionAvailable()) && safeStorage.getSelectedStorageBackend() !== 'basic_text';

async function readAuth() {
  try {
    if (!store.auth || !(await keyringOk())) return {};
    const dec = safeStorage.decryptStringAsync ? await safeStorage.decryptStringAsync(Buffer.from(store.auth, 'base64')) : safeStorage.decryptString(Buffer.from(store.auth, 'base64'));
    return JSON.parse(dec);
  } catch { return {}; }
}

async function hostConfig() {
  const auth = await readAuth();
  return { auth, deviceId: store.deviceId, server: auth.server || store.server || '', version: VERSION };
}

// ---------------------------------------------------------------- in-app updates (GitHub Releases)
const sendMsg = (data) => { if (win && !win.isDestroyed()) win.webContents.send('host-message', data); };
const { NativePlayer } = require('./native');
const nativePlayer = new NativePlayer((ev) => sendMsg(Object.assign({ type: 'nativeEvent' }, ev)), VERSION, () => win);
let updateInfo = null;

function verCmp(a, b) {
  const pa = String(a).split(/[.+-]/).map((x) => parseInt(x, 10) || 0);
  const pb = String(b).split(/[.+-]/).map((x) => parseInt(x, 10) || 0);
  for (let i = 0; i < Math.max(pa.length, pb.length); i++) {
    const d = (pa[i] || 0) - (pb[i] || 0);
    if (d) return d > 0 ? 1 : -1;
  }
  return 0;
}

async function ghLatest() {
  const res = await net.fetch(`https://api.github.com/repos/${REPO}/releases/latest`, {
    headers: { Accept: 'application/vnd.github+json', 'User-Agent': 'FroggyFin/' + VERSION },
  });
  if (!res.ok) throw new Error('GitHub HTTP ' + res.status);
  return res.json();
}

function pickAsset(rel) {
  const assets = Array.isArray(rel.assets) ? rel.assets : [];
  const find = (re) => assets.find((a) => re.test(String(a.name || ''))) || null;
  if (FLAVOR === 'arch') {
    return find(/^froggyfin-.+-any\.pkg\.tar\.zst$/i)
      || find(/^frogfin-.+-any\.pkg\.tar\.zst$/i)
      || find(/^froggyfin-.+-source\.tar\.gz$/i)
      || find(/^frogfin-.+-source\.tar\.gz$/i)
      || null;
  }
  return find(/^froggyfin_.+_amd64\.deb$/i) || find(/^frogfin_.+_amd64\.deb$/i) || null;
}

async function doUpdateCheck() {
  try {
    const rel = await ghLatest();
    const latest = String(rel.tag_name || '').replace(/^v/, '');
    const available = !!latest && verCmp(latest, VERSION) > 0;
    const asset = available ? pickAsset(rel) : null;
    if (available && !asset) {
      updateInfo = null;
      sendMsg({ type: 'updateInfo', ok: false, configured: true, current: VERSION, latest, error: 'No Linux download for this build on the latest release.' });
      return;
    }
    updateInfo = available ? { latest, notes: rel.body || '', asset } : null;
    sendMsg({ type: 'updateInfo', ok: true, configured: true, current: VERSION, latest, available, notes: rel.body || '' });
  } catch (e) {
    sendMsg({ type: 'updateInfo', ok: false, configured: true, current: VERSION, error: e.message || String(e) });
  }
}

function runCmd(cmd, args, opts) {
  return new Promise((resolve, reject) => {
    const p = spawn(cmd, args, opts);
    let err = '';
    p.stderr.on('data', (d) => { err += d; });
    p.on('error', (e) => reject(new Error(cmd + ': ' + e.message)));
    p.on('close', (code) => {
      if (code === 0) resolve();
      else reject(new Error((err || '').trim().split('\n').filter(Boolean).slice(-2).join(' ') || `${cmd} exited ${code}`));
    });
  });
}

async function downloadAsset(asset, dest) {
  const res = await net.fetch(asset.browser_download_url, { headers: { 'User-Agent': 'FroggyFin/' + VERSION } });
  if (!res.ok || !res.body) throw new Error('Download HTTP ' + res.status);
  const total = Number(res.headers.get('content-length')) || Number(asset.size) || 0;
  const out = fs.createWriteStream(dest);
  const hash = crypto.createHash('sha256');
  let got = 0, lastPct = -1;
  for await (const chunk of res.body) {
    out.write(chunk);
    hash.update(chunk);
    got += chunk.length;
    const pct = total ? Math.min(100, Math.round((got * 100) / total)) : 0;
    if (pct >= lastPct + 2 || pct === 100) {
      lastPct = pct;
      sendMsg({ type: 'updateProgress', phase: 'download', pct });
    }
  }
  await new Promise((resolve, reject) => { out.end(resolve); out.on('error', reject); });
  return hash.digest('hex');
}

function binOnPath(name) {
  const dirs = (process.env.PATH || '').split(':').concat(['/usr/bin', '/bin', '/usr/local/bin']);
  for (const d of dirs) {
    if (!d) continue;
    try { const p = path.join(d, name); fs.accessSync(p, fs.constants.X_OK); return p; } catch (e) {}
  }
  return null;
}

function findSetuidPkexec() {
  for (const p of ['/usr/bin/pkexec', '/bin/pkexec']) {
    try {
      const st = fs.statSync(p);
      if (st.uid === 0 && (st.mode & 0o4000) !== 0) return p;
    } catch (e) {}
  }
  return null;
}

function updLog(line) {
  try { fs.appendFileSync(path.join(app.getPath('userData'), 'update.log'), new Date().toISOString() + ' ' + line + '\n'); } catch (e) {}
}

function makeAskpass(dir) {
  const out = [];
  const add = (bin, args) => {
    const b = binOnPath(bin);
    if (!b) return;
    const f = path.join(dir, 'askpass-' + bin + '.sh');
    fs.writeFileSync(f, '#!/bin/sh\nexec ' + shQuote(b) + ' ' + args + '\n', { mode: 0o700 });
    out.push(f);
  };
  add('zenity', '--password --title="FroggyFin update"');
  add('yad', '--password --title="FroggyFin update"');
  add('kdialog', '--password "Enter your password to install the FroggyFin update:" --title "FroggyFin update"');
  add('ksshaskpass', '"Password to install the FroggyFin update:"');
  add('lxqt-openssh-askpass', '"Password to install the FroggyFin update:"');
  add('ssh-askpass', '"Password to install the FroggyFin update:"');
  add('x11-ssh-askpass', '"Password to install the FroggyFin update:"');
  return out;
}
function shQuote(a) {
  return /^[A-Za-z0-9@%_+=:.,\/-]+$/.test(a) ? a : "'" + String(a).replace(/'/g, "'\\''") + "'";
}
function absProg(name) {
  if (/^\//.test(name)) return name;
  return binOnPath(name) || name;
}
async function waitForFile(p, ms) {
  const t0 = Date.now();
  while (Date.now() - t0 < ms) {
    if (fs.existsSync(p)) return true;
    await new Promise((r) => setTimeout(r, 300));
  }
  return false;
}

// argv: the full command line to run as root (argv[0] may be an absolute path).
async function elevate(argv) {
  const errs = [];
  // 1) passwordless sudo
  try { await runCmd('sudo', ['-n', 'true']); await runCmd('sudo', ['-n', ...argv]); return; } catch (e) { errs.push('sudo -n: ' + e.message); }
  // 2) pkexec when it is actually setuid root (polkit password dialog); pkexec wants the full program path
  const pk = findSetuidPkexec();
  if (pk) {
    try { await runCmd(pk, [absProg(argv[0]), ...argv.slice(1)]); return; } catch (e) { errs.push('pkexec: ' + e.message); }
  } else errs.push('pkexec unavailable');
  const tmp = fs.mkdtempSync(path.join(app.getPath('temp'), 'frogfin-elev-'));
  // 3) graphical password prompt through sudo -A with an askpass helper
  if (process.env.DISPLAY || process.env.WAYLAND_DISPLAY) {
    for (const ask of makeAskpass(tmp)) {
      try {
        await runCmd('sudo', ['-A', ...argv], { env: Object.assign({}, process.env, { SUDO_ASKPASS: ask }) });
        return;
      } catch (e) { errs.push(path.basename(ask) + ': ' + e.message); }
    }
  } else errs.push('no graphical session for askpass');
  // 4) open a real terminal window running sudo; wait until the script has actually run the command
  const term = ['gnome-terminal', 'kgx', 'x-terminal-emulator', 'mate-terminal', 'xfce4-terminal', 'konsole', 'qterminal', 'tilix'].map(binOnPath).find(Boolean);
  if (term) {
    const status = path.join(tmp, 'status');
    const outlog = path.join(tmp, 'out.log');
    const inner = argv.map(shQuote).join(' ') + ' > ' + shQuote(outlog) + ' 2>&1; echo $? > ' + shQuote(status);
    const script = path.join(tmp, 'install.sh');
    fs.writeFileSync(script,
      '#!/bin/sh\n' +
      'sudo /bin/sh -c ' + shQuote(inner) + '\n' +
      'rc=$?\n' +
      '[ -f ' + shQuote(status) + ' ] || echo "$rc" > ' + shQuote(status) + '\n' +
      'echo\ncat ' + shQuote(outlog) + ' 2>/dev/null\necho\n' +
      'printf "Press Enter to close..."\nread _x\n', { mode: 0o700 });
    const base = path.basename(term);
    const targs = /gnome-terminal|kgx/.test(base) ? ['--', '/bin/sh', script] : ['-e', '/bin/sh ' + shQuote(script)];
    try { await runCmd(term, targs); } catch (e) { errs.push('terminal: ' + e.message); }
    if (await waitForFile(status, 5 * 60 * 1000)) {
      let code = '', tail = '';
      try { code = fs.readFileSync(status, 'utf8').trim(); } catch (e) {}
      if (code === '0') return;
      try { tail = fs.readFileSync(outlog, 'utf8').trim().split('\n').filter(Boolean).slice(-3).join(' '); } catch (e) {}
      errs.push('terminal command failed (exit ' + (code || '?') + ') ' + tail);
    } else errs.push('terminal: waited for the password/install to finish and gave up');
  } else errs.push('no terminal emulator found');
  updLog('elevation failed: ' + errs.join(' | '));
  throw new Error('Could not install the update. ' + errs.slice(-2).join(' | '));
}

async function doUpdateInstall() {
  try {
    if (!updateInfo || !updateInfo.asset) throw new Error('Check for updates first.');
    if (FLAVOR !== 'deb' && FLAVOR !== 'arch') throw new Error('In-app install is only available in the packaged Linux builds.');
    const asset = updateInfo.asset;
    const tmp = fs.mkdtempSync(path.join(app.getPath('temp'), 'frogfin-update-'));
    const file = path.join(tmp, path.basename(asset.name));
    const sha = await downloadAsset(asset, file);

    sendMsg({ type: 'updateProgress', phase: 'verify' });
    const digest = String(asset.digest || '');
    if (!digest.toLowerCase().startsWith('sha256:')) throw new Error('Release asset has no SHA-256 digest.');
    if (digest.slice(7).toLowerCase() !== sha.toLowerCase()) throw new Error('SHA-256 check failed.');

    sendMsg({ type: 'updateProgress', phase: 'stage' });
    const legacyRemove = /^froggyfin[_-]/i.test(asset.name || '') ? ' ; (apt-get remove -y frogfin >/dev/null 2>&1 || pacman -R --noconfirm frogfin >/dev/null 2>&1 || true)' : '';
    if (FLAVOR === 'deb') {
      const hasApt = fs.existsSync('/usr/bin/apt-get');
      sendMsg({ type: 'updateProgress', phase: 'install' });
      const cmd = (hasApt ? 'apt-get install -y ' : 'dpkg -i ') + shQuote(file) + legacyRemove;
      await elevate(['/bin/sh', '-c', cmd]);
    } else if (/\.pkg\.tar\.zst$/i.test(asset.name || '')) {
      sendMsg({ type: 'updateProgress', phase: 'install' });
      await elevate(['/bin/sh', '-c', 'pacman -U --noconfirm ' + shQuote(file) + legacyRemove]);
    } else {
      const dir = path.join(tmp, 'src');
      fs.mkdirSync(dir, { recursive: true });
      await runCmd('tar', ['-xzf', file, '-C', dir]);
      const top = fs.readdirSync(dir).map((n) => path.join(dir, n)).find((d) => fs.statSync(d).isDirectory());
      if (!top) throw new Error('Source archive was empty.');
      const archDir = path.join(top, 'packaging', 'arch');
      await runCmd('makepkg', ['-s', '--noconfirm', '--needed'], { cwd: archDir });
      const pkg = fs.readdirSync(archDir).find((n) => n.endsWith('.pkg.tar.zst'));
      if (!pkg) throw new Error('makepkg did not produce a package.');
      sendMsg({ type: 'updateProgress', phase: 'install' });
      await elevate(['/bin/sh', '-c', 'pacman -U --noconfirm ' + shQuote(path.join(archDir, pkg))]);
    }
    sendMsg({ type: 'updateRestart' });
    setTimeout(() => { app.relaunch(); app.exit(0); }, 1200);
  } catch (e) {
    let msg = e.message || String(e);
    sendMsg({ type: 'updateError', error: msg });
  }
}

let warned = false;
async function onMessage(event, msg) {
  if (!msg || !event.senderFrame || !event.senderFrame.url.startsWith(ORIGIN + '/')) return;
  const reply = (data) => event.sender.send('host-message', data);
  switch (msg.type) {
    case 'saveAuth':
      if (await keyringOk()) {
        const enc = safeStorage.encryptStringAsync ? await safeStorage.encryptStringAsync(JSON.stringify(msg.auth)) : safeStorage.encryptString(JSON.stringify(msg.auth));
        store.auth = enc.toString('base64');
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
    case 'copyText':
      try { clipboard.writeText(String(msg.text || '')); } catch (e) {}
      break;
    case 'diagAppend':
      try {
        const f = path.join(app.getPath('userData'), 'playback.log');
        fs.mkdirSync(path.dirname(f), { recursive: true });
        fs.appendFileSync(f, String(msg.line || '') + '\n');
      } catch (e) {}
      break;
    case 'diagClear':
      try { fs.writeFileSync(path.join(app.getPath('userData'), 'playback.log'), ''); } catch (e) {}
      break;
    case 'diagExport':
      try {
        const fp = path.join(app.getPath('downloads'), 'froggyfin-playback.log');
        fs.writeFileSync(fp, String(msg.text || ''));
        reply({ type: 'diagSaved', path: fp });
      } catch (e) {}
      break;
    case 'clearAuth':
      delete store.auth;
      save();
      break;
    case 'saveServer':
      store.server = String(msg.server);
      save();
      break;
    case 'updateCheck':
      doUpdateCheck();
      break;
    case 'updateInstall':
      doUpdateInstall();
      break;
    case 'nativeProbe':
      reply({ type: 'nativeInfo', available: nativePlayer.available(), error: nativePlayer.available() ? null : 'mpv is not installed. Install the mpv package to enable native HEVC playback.' });
      break;
    case 'nativePlay':
      nativePlayer.start({ url: msg.url, title: msg.title, start: msg.start, live: !!msg.live, ord: msg.ord, subUrl: msg.subUrl, headers: msg.headers });
      break;
    case 'nativeCmd':
      nativePlayer.handle(msg.cmd, msg);
      break;
  }
}

async function serve(request) {
  const url = new URL(request.url);
  if (url.host !== 'frogfin') return new Response('Not found', { status: 404 });
  const name = url.pathname === '/' ? '/index.html' : decodeURIComponent(url.pathname);
  if (name === '/host-config.js') {
    const body = `window.__frogfinConfig=${JSON.stringify(await hostConfig())};`;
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
  win.on('closed', () => { nativePlayer.stop(true); });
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
