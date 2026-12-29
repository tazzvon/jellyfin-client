// Native mpv playback for the FroggyFin Linux host (Electron). mpv is installed by the
// distribution (Depends: mpv / depends=('mpv')); FroggyFin spawns it with a JSON IPC socket,
// runs it fullscreen with mpv's own OSC, and reports position/pause/eof back to the web UI.
const { spawn } = require('child_process');
const net = require('net');
const fs = require('fs');
const os = require('os');
const path = require('path');

function binOnPath(name) {
  const dirs = (process.env.PATH || '').split(':').concat(['/usr/bin', '/bin', '/usr/local/bin']);
  for (const d of dirs) {
    if (!d) continue;
    try { const p = path.join(d, name); fs.accessSync(p, fs.constants.X_OK); return p; } catch (e) {}
  }
  return null;
}

class NativePlayer {
  constructor(sendEvent, version, getWin) {
    this.sendEvent = sendEvent;
    this.version = version || '0';
    this.getWin = getWin || null;
    this.mpv = binOnPath('mpv');
    this.proc = null;
    this.sock = null;
    this.conn = null;
    this.buf = '';
    this.lastPos = 0;
    this.stopping = false;
    this.ended = false;
  }

  available() { return !!this.mpv; }

  async start(p) {
    this.stop(true);
    if (!this.mpv) { this.sendEvent({ ev: 'error', error: 'mpv is not installed (install the mpv package)' }); return; }
    const sock = path.join(os.tmpdir(), `frogfin-mpv-${process.pid}.sock`);
    try { fs.unlinkSync(sock); } catch (e) {}
    let xid = 0;
    try {
      const w = this.getWin && this.getWin();
      if (w && !w.isDestroyed() && process.env.DISPLAY && !process.env.WAYLAND_DISPLAY) {
        const h = w.getNativeWindowHandle();
        if (h && h.length >= 4) xid = h.readUInt32LE(0);
      }
    } catch (e) { xid = 0; }
    const args = ['--no-terminal', '--force-window=yes', '--osc=yes', '--keep-open=no',
      '--input-ipc-server=' + sock, '--title=' + (p.title || 'FroggyFin'), '--user-agent=FroggyFin/' + this.version];
    if (xid) args.push('--wid=' + xid); else args.push('--fullscreen');
    if (p.start && p.start > 1) args.push('--start=' + Number(p.start));
    if (p.live) args.push('--cache=yes');
    if (p.ord && p.ord > 0) args.push('--aid=' + Number(p.ord));
    if (p.subUrl) args.push('--sub-file=' + p.subUrl);
    if (p.headers && typeof p.headers === 'object') {
      const h = Object.keys(p.headers).map(k => `${k}: ${p.headers[k]}`).join(',');
      if (h) args.push('--http-header-fields=' + h);
    }
    args.push('--', p.url);
    this.sock = sock; this.stopping = false; this.ended = false; this.lastPos = 0; this.buf = '';
    try {
      this.proc = spawn(this.mpv, args, { stdio: 'ignore' });
    } catch (e) { this.sendEvent({ ev: 'error', error: e.message }); return; }
    this.proc.on('error', (e) => this.sendEvent({ ev: 'error', error: e.message }));
    this.proc.on('exit', (code) => {
      this.closeConn();
      this.proc = null;
      try { fs.unlinkSync(sock); } catch (e) {}
      if (this.stopping) { this.sendEvent({ ev: 'stopped' }); return; }
      if (!this.ended) { this.ended = true; this.sendEvent({ ev: code === 0 ? 'eof' : 'error', error: code !== 0 ? `mpv exited ${code}` : undefined }); }
    });
    this.connectIpc(sock, 0);
  }

  connectIpc(sock, tries) {
    const c = net.createConnection(sock);
    c.on('error', () => {
      this.closeConn(c);
      if (tries < 30 && this.proc) setTimeout(() => this.connectIpc(sock, tries + 1), 150);
    });
    c.on('connect', () => {
      this.conn = c;
      this.cmd(['observe_property', 1, 'time-pos']);
      this.cmd(['observe_property', 2, 'duration']);
      this.cmd(['observe_property', 3, 'pause']);
      this.cmd(['observe_property', 4, 'eof-reached']);
      // Esc / Backspace in the mpv window end playback so the app returns to where the user came from
      this.cmd(['keybind', 'ESC', 'quit']);
      this.cmd(['keybind', 'BS', 'quit']);
      this.cmd(['keybind', 'q', 'quit']);
      this.sendEvent({ ev: 'started' });
    });
    c.on('data', (d) => {
      this.buf += d.toString('utf8');
      let i;
      while ((i = this.buf.indexOf('\n')) >= 0) {
        const line = this.buf.slice(0, i).trim(); this.buf = this.buf.slice(i + 1);
        if (!line) continue;
        let m; try { m = JSON.parse(line); } catch (e) { continue; }
        this.onIpc(m);
      }
    });
  }

  onIpc(m) {
    if (m.event === 'property-change') {
      if (m.name === 'pause') this.sendEvent({ ev: m.data ? 'paused' : 'resumed' });
      else if (m.name === 'time-pos' && typeof m.data === 'number') {
        if (Math.abs(m.data - this.lastPos) >= 0.4) { this.lastPos = m.data; this.sendEvent({ ev: 'pos', pos: m.data, paused: false }); }
      } else if (m.name === 'eof-reached' && m.data === true) {
        if (!this.ended) { this.ended = true; this.sendEvent({ ev: 'eof' }); }
      }
    } else if (m.event === 'end-file' && m.reason === 'eof') {
      if (!this.ended) { this.ended = true; this.sendEvent({ ev: 'eof' }); }
    }
  }

  cmd(command) {
    if (!this.conn || this.conn.destroyed) return;
    try { this.conn.write(JSON.stringify({ command }) + '\n'); } catch (e) {}
  }

  handle(cmd, msg) {
    if (cmd === 'pause') this.cmd(['set_property', 'pause', true]);
    else if (cmd === 'resume') this.cmd(['set_property', 'pause', false]);
    else if (cmd === 'toggle') this.cmd(['cycle', 'pause']);
    else if (cmd === 'seek') this.cmd(['seek', Number(msg.value) || 0, 'absolute']);
    else if (cmd === 'audioNext') this.cmd(['cycle', 'audio']);
    else if (cmd === 'subNext') this.cmd(['cycle', 'sub']);
    else if (cmd === 'volume') this.cmd(['set_property', 'volume', Number(msg.value) || 100]);
    else if (cmd === 'stop') this.stop(false);
  }

  closeConn(c) {
    try { (c || this.conn)?.destroy(); } catch (e) {}
    if (!c || c === this.conn) this.conn = null;
  }

  stop(silent) {
    this.stopping = true;
    this.closeConn();
    if (this.proc) {
      try { this.proc.kill('SIGTERM'); } catch (e) {}
      const p = this.proc;
      setTimeout(() => { try { if (p && !p.killed) p.kill('SIGKILL'); } catch (e) {} }, 1500);
      this.proc = null;
    }
    if (!silent) this.sendEvent({ ev: 'stopped' });
  }
}

module.exports = { NativePlayer };
