import puppeteer from 'puppeteer-core';
import fs from 'fs';
import path from 'path';

// Renders the cutscene JSON frame by frame through a headless Chrome (SwiftShader WebGL),
// using the same camera grammar as CutscenePlayer.RunShot. It is a previs, not a capture from
// the phone: it exists so the shot list, the timing and the framing can be looked at before a
// Unity capture pass is scheduled.
//
//   node render.mjs            all frames
//   node render.mjs 0 120      frames 0..120 only (a quick look)


const FPS = 30;
const CHROME = '/usr/bin/google-chrome';
const OUT = process.env.OUT || '/downloads/work/previs/frames';
const URL = process.env.SCENE || 'http://127.0.0.1:8765/previs/scene.html';

const from = process.argv[2] !== undefined ? parseInt(process.argv[2], 10) : 0;
const to = process.argv[3] !== undefined ? parseInt(process.argv[3], 10) : -1;

const browser = await puppeteer.launch({
  executablePath: CHROME,
  headless: 'new',
  args: ['--no-sandbox', '--enable-unsafe-swiftshader', '--use-gl=angle', '--use-angle=swiftshader',
         '--disable-gpu-sandbox', '--hide-scrollbars', '--mute-audio'],
});
const page = await browser.newPage();
await page.setViewport({ width: 1280, height: 720, deviceScaleFactor: 1 });
page.on('console', m => {
  const t = m.text();
  if (t.includes('GL Driver') || t.includes('GPU stall')) return;
  console.log('[page]', t);
});
page.on('pageerror', e => console.log('[pageerror]', e.message));

await page.goto(URL, { waitUntil: 'load', timeout: 60000 });
await page.waitForFunction('window.NF && window.NF.ready', { timeout: 60000 });

const meta = await page.evaluate(() => ({ total: window.NF.total, shots: window.NF.shots }));
console.log('total', meta.total, 's');
for (const s of meta.shots) console.log('  ', s.id, s.duration + 's', JSON.stringify(s.line));

const nFrames = Math.round(meta.total * FPS);
const last = to < 0 ? nFrames - 1 : Math.min(to, nFrames - 1);
fs.mkdirSync(OUT, { recursive: true });

const t0 = Date.now();
for (let i = from; i <= last; i++) {
  const t = i / FPS;
  await page.evaluate(tt => window.NF.renderAt(tt), t);
  await page.screenshot({
    path: path.join(OUT, String(i).padStart(5, '0') + '.png'),
    clip: { x: 0, y: 0, width: 1280, height: 720 },
  });
  if (i % 60 === 0) console.log('frame', i, '/', last, ((Date.now() - t0) / 1000).toFixed(1) + 's');
}
console.log('done', last - from + 1, 'frames in', ((Date.now() - t0) / 1000).toFixed(1) + 's');
await browser.close();
