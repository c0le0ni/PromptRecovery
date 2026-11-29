// Renders stage.html frame by frame into an MP4 (or a few PNG stills to check the layout).
//
//   node render.mjs wide                 -> out/promptrecovery-wide.mp4   (1920x1080)
//   node render.mjs tall                 -> out/promptrecovery-tall.mp4   (1080x1920)
//   node render.mjs wide --stills 3,9.5  -> out/still-wide-3.png, out/still-wide-9.5.png
//   node render.mjs wide --serve         -> just serves the page, to watch it in a browser (?play)
//
// Uses the Chrome or Edge already installed. The interface is the real one (../ui), fed with
// the sample data in mock.js, so no real history ever shows up in a video.
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import puppeteer from 'puppeteer-core';
import ffmpeg from 'ffmpeg-static';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '..');
const args = process.argv.slice(2);
const format = args.find((a) => !a.startsWith('--')) || 'wide';
const opt = (name) => { const i = args.indexOf('--' + name); return i < 0 ? null : (args[i + 1] ?? ''); };
const fps = Number(opt('fps') || 30);
const [W, H] = format === 'tall' ? [1080, 1920] : [1920, 1080];
const outDir = path.join(here, 'out');
fs.mkdirSync(outDir, { recursive: true });

const types = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8', '.svg': 'image/svg+xml', '.png': 'image/png', '.woff2': 'font/woff2' };
// While recording, the interface's own CSS transitions are switched off: the stage animates everything,
// so each frame depends only on its time.
const freeze = '<style>*,*::before,*::after{transition:none!important;animation:none!important;caret-color:transparent!important}</style>';

const server = http.createServer((req, res) => {
  const url = new URL(req.url, 'http://x');
  let p = decodeURIComponent(url.pathname);
  if (p.startsWith('/ui/clip/')) p = '/promo/clip.svg';
  const file = path.join(root, p);
  if (!file.startsWith(root) || !fs.existsSync(file) || fs.statSync(file).isDirectory()) { res.writeHead(404); res.end(); return; }
  let body = fs.readFileSync(file);
  if (p === '/ui/index.html') {
    body = body.toString('utf8').replace('<script src="icons.js"></script>', `${freeze}<script src="/promo/mock.js"></script>\n  <script src="icons.js"></script>`);
  }
  res.writeHead(200, { 'Content-Type': types[path.extname(file)] || 'application/octet-stream', 'Cache-Control': 'no-store' });
  res.end(body);
});
await new Promise((r) => server.listen(0, '127.0.0.1', r));
const base = `http://127.0.0.1:${server.address().port}`;
const pageUrl = `${base}/promo/stage.html?format=${format}`;

if (args.includes('--serve')) {
  console.log(`${pageUrl}&play`);
} else {
  const exe = ['C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe', 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe'].find((f) => fs.existsSync(f));
  const browser = await puppeteer.launch({
    executablePath: exe, headless: true,
    args: ['--hide-scrollbars', '--force-color-profile=srgb', '--disable-lcd-text', `--window-size=${W},${H}`]
  });
  try {
    const page = await browser.newPage();
    page.on('pageerror', (e) => console.error('page error:', e.message));
    page.on('console', (m) => { if (m.type() === 'error') console.error('console:', m.text()); });
    await page.setViewport({ width: W, height: H, deviceScaleFactor: 1 });
    await page.goto(pageUrl, { waitUntil: 'load' });
    await page.waitForFunction('window.stageReady === true', { timeout: 20000 });
    const duration = await page.evaluate('window.DURATION');
    const settle = () => page.evaluate(() => new Promise((r) => requestAnimationFrame(() => requestAnimationFrame(r))));

    const stills = opt('stills');
    if (stills) {
      for (const t of stills.split(',').map(Number).sort((a, b) => a - b)) {
        await page.evaluate((x) => window.seek(x), t);
        await settle();
        const f = path.join(outDir, `still-${format}-${t}.png`);
        await page.screenshot({ path: f });
        console.log(f);
      }
    } else {
      const out = path.join(outDir, `promptrecovery-${format}.mp4`);
      const ff = spawn(ffmpeg, ['-y', '-loglevel', 'error', '-f', 'image2pipe', '-framerate', String(fps), '-c:v', 'png', '-i', '-',
        '-c:v', 'libx264', '-preset', 'slow', '-crf', '17', '-pix_fmt', 'yuv420p', '-movflags', '+faststart', out], { stdio: ['pipe', 'inherit', 'inherit'] });
      const done = new Promise((r, j) => ff.on('close', (c) => (c === 0 ? r() : j(new Error('ffmpeg exit ' + c)))));
      const frames = Math.round(duration * fps);
      for (let i = 0; i < frames; i++) {
        await page.evaluate((x) => window.seek(x), i / fps);
        await settle();
        const buf = await page.screenshot({ type: 'png', optimizeForSpeed: true });
        if (!ff.stdin.write(buf)) await new Promise((r) => ff.stdin.once('drain', r));
        if (i % 60 === 0) console.log(`${format}: frame ${i}/${frames}`);
      }
      ff.stdin.end();
      await done;
      console.log(out);
    }
  } finally {
    await browser.close();
    server.close();
  }
}
