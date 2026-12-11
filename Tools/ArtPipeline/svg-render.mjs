// Renders SVG files to transparent PNGs with headless Chrome (or Edge) over the
// DevTools protocol. Node 22+ is required (built-in WebSocket).
//
// Usage: node svg-render.mjs jobs.json
//   jobs.json = [{ "svg": "abs/path.svg", "out": "abs/path.png", "width": 256, "height": 256, "scale": 1 }, ...]
// Each SVG is inlined as a data URI inside an <img>, so it cannot load external
// files: a source that depends on external resources renders without them, and
// that is reported as a warning.

import { spawn } from 'node:child_process';
import { readFileSync, writeFileSync, mkdirSync, existsSync, mkdtempSync, rmSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { tmpdir } from 'node:os';

const BROWSERS = [
  'C:/Program Files/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
  'C:/Program Files/Microsoft/Edge/Application/msedge.exe',
];

function findBrowser() {
  if (process.env.ART_BROWSER && existsSync(process.env.ART_BROWSER)) return process.env.ART_BROWSER;
  const found = BROWSERS.find(p => existsSync(p));
  if (!found) throw new Error('No Chrome or Edge installation found; set ART_BROWSER to a Chromium executable.');
  return found;
}

function launch(browserPath, profileDir) {
  const args = [
    '--headless=new', '--disable-gpu', '--no-first-run', '--no-default-browser-check',
    '--disable-extensions', '--disable-background-networking', '--disable-sync',
    '--disable-component-update', '--hide-scrollbars', '--mute-audio',
    '--force-color-profile=srgb', '--remote-debugging-port=0', `--user-data-dir=${profileDir}`,
    'about:blank',
  ];
  const proc = spawn(browserPath, args, { stdio: ['ignore', 'ignore', 'pipe'] });
  return new Promise((resolve, reject) => {
    let buf = '';
    const timer = setTimeout(() => reject(new Error('Browser did not report a DevTools endpoint in time')), 20000);
    proc.stderr.on('data', chunk => {
      buf += chunk.toString();
      const m = buf.match(/DevTools listening on (ws:\/\/\S+)/);
      if (m) { clearTimeout(timer); resolve({ proc, wsUrl: m[1] }); }
    });
    proc.on('exit', code => { clearTimeout(timer); reject(new Error(`Browser exited early (code ${code}): ${buf.slice(-500)}`)); });
  });
}

class Cdp {
  constructor(ws) {
    this.ws = ws; this.nextId = 1; this.pending = new Map(); this.waiters = [];
    ws.addEventListener('message', ev => {
      const msg = JSON.parse(typeof ev.data === 'string' ? ev.data : ev.data.toString());
      if (msg.id && this.pending.has(msg.id)) {
        const { resolve, reject } = this.pending.get(msg.id);
        this.pending.delete(msg.id);
        msg.error ? reject(new Error(`${msg.error.message} ${msg.error.data || ''}`)) : resolve(msg.result);
      } else if (msg.method) {
        this.waiters = this.waiters.filter(w => !(w.method === msg.method && w.sessionId === msg.sessionId && (w.resolve(msg.params), true)));
      }
    });
  }
  send(method, params = {}, sessionId) {
    const id = this.nextId++;
    const payload = { id, method, params };
    if (sessionId) payload.sessionId = sessionId;
    this.ws.send(JSON.stringify(payload));
    return new Promise((resolve, reject) => this.pending.set(id, { resolve, reject }));
  }
}

function connect(wsUrl) {
  return new Promise((resolve, reject) => {
    const ws = new WebSocket(wsUrl);
    ws.addEventListener('open', () => resolve(new Cdp(ws)));
    ws.addEventListener('error', e => reject(new Error(`WebSocket error: ${e.message || e.type}`)));
  });
}

function externalRefs(svgText) {
  const refs = [];
  const re = /(?:xlink:)?href\s*=\s*["']([^"'#][^"']*)["']/g;
  let m;
  while ((m = re.exec(svgText))) refs.push(m[1]);
  return refs;
}

async function main() {
  const jobsPath = process.argv[2];
  if (!jobsPath) throw new Error('Usage: node svg-render.mjs jobs.json');
  const jobs = JSON.parse(readFileSync(jobsPath, 'utf8'));
  const profileDir = mkdtempSync(join(tmpdir(), 'ashen-art-'));
  const { proc, wsUrl } = await launch(findBrowser(), profileDir);
  const results = [];
  let cdp;
  try {
    cdp = await connect(wsUrl);
    const { targetId } = await cdp.send('Target.createTarget', { url: 'about:blank' });
    const { sessionId } = await cdp.send('Target.attachToTarget', { targetId, flatten: true });
    await cdp.send('Page.enable', {}, sessionId);
    await cdp.send('Runtime.enable', {}, sessionId);
    await cdp.send('Emulation.setDefaultBackgroundColorOverride', { color: { r: 0, g: 0, b: 0, a: 0 } }, sessionId);

    for (const job of jobs) {
      const started = Date.now();
      const svgText = readFileSync(job.svg, 'utf8');
      const warnings = externalRefs(svgText).map(r => `external reference not allowed: ${r}`);
      const scale = job.scale || 1;
      await cdp.send('Emulation.setDeviceMetricsOverride', { width: job.width, height: job.height, deviceScaleFactor: scale, mobile: false }, sessionId);
      const dataUri = 'data:image/svg+xml;base64,' + Buffer.from(svgText, 'utf8').toString('base64');
      const html = `<!doctype html><html><head><style>html,body{margin:0;padding:0;background:transparent;overflow:hidden}img{display:block;width:${job.width}px;height:${job.height}px}</style></head><body><img id="a" src="${dataUri}"></body></html>`;
      const { frameTree } = await cdp.send('Page.getFrameTree', {}, sessionId);
      await cdp.send('Page.setDocumentContent', { frameId: frameTree.frame.id, html }, sessionId);
      const decoded = await cdp.send('Runtime.evaluate', {
        expression: `(async () => { const i = document.getElementById('a'); try { await i.decode(); return i.naturalWidth > 0; } catch (e) { return false; } })()`,
        awaitPromise: true, returnByValue: true,
      }, sessionId);
      if (!decoded.result.value) {
        results.push({ svg: job.svg, out: job.out, ok: false, error: 'SVG failed to decode (invalid markup?)', warnings });
        continue;
      }
      const shot = await cdp.send('Page.captureScreenshot', {
        format: 'png', fromSurface: true, captureBeyondViewport: false,
        clip: { x: 0, y: 0, width: job.width, height: job.height, scale: 1 },
      }, sessionId);
      mkdirSync(dirname(job.out), { recursive: true });
      writeFileSync(job.out, Buffer.from(shot.data, 'base64'));
      results.push({ svg: job.svg, out: job.out, ok: true, pixelWidth: job.width * scale, pixelHeight: job.height * scale, ms: Date.now() - started, warnings });
    }
  } finally {
    // An open DevTools socket keeps Node's event loop alive, so close it before killing the browser.
    try { cdp?.ws.close(); } catch { /* already closed */ }
    proc.kill();
    try { rmSync(profileDir, { recursive: true, force: true }); } catch { /* profile may still be locked briefly */ }
  }
  return results;
}

main()
  .then(results => {
    process.stdout.write(JSON.stringify(results, null, 2));
    process.exit(results.every(r => r.ok) ? 0 : 2);
  })
  .catch(err => { console.error(err.stack || String(err)); process.exit(1); });
