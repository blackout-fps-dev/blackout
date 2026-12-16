// PREVIEW RENDERER for the story maps.
//
// Reads the same geometry data the Unity builder reads (Assets/Resources/Story/<id>.json) and draws
// it with three.js in headless Chrome, so a map can be looked at before a build. It is a check, not
// the deliverable: the walkthrough the user sees comes from the CI capture pass, which renders the
// real engine. Nothing here invents geometry.
//
//   node render.mjs plan ostervik_underground            -> preview/plan_<level>.png
//   node render.mjs walk ostervik_underground 90         -> preview/frames/*.jpg
//
// needs: npm i three puppeteer-core   (and a local Chrome at /usr/bin/google-chrome)

import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
import { fileURLToPath } from 'node:url';
import puppeteer from 'puppeteer-core';

const here = path.dirname(fileURLToPath(import.meta.url));
const repo = path.resolve(here, '..', '..', '..');
const outDir = path.join(here, 'out');
fs.mkdirSync(outDir, { recursive: true });

const mode = process.argv[2] || 'plan';
const mapId = process.argv[3] || 'ostervik_underground';
const secs = Number(process.argv[4] || 80);
const dataPath = path.join(repo, 'Assets', 'Resources', 'Story', `${mapId}.json`);
const data = JSON.parse(fs.readFileSync(dataPath, 'utf8'));

// ---------------------------------------------------------------- colour per MapKit key
function colourOf(key) {
  const parts = key.split('#');
  const base = parts[0];
  const tint = parts[1];
  const base3 = {
    Concrete: 0x9c9a94, Concrete2: 0xa8a49a, Asphalt: 0x8e8e8e, Brick: 0x8a4b39, Metal: 0x4a4f52,
    Wood: 0x6e5b3e, Dark: 0x2a2b2a, Lamp: 0xffe8be, Glass: 0x1a2228, Plaster: 0xcfc6b4, Roof: 0x6b6b66,
    TileWall: 0xe4dcc4, TileFloor: 0xcfc7b4, Leaf: 0x3e5233,
  };
  let c = base3[base] !== undefined ? base3[base] : 0x8a8a86;
  if (tint) c = parseInt(tint, 16);
  return c;
}

const emissive = (key) => key.startsWith('Lamp');

// ---------------------------------------------------------------- the map atlas (Blackout/MapAtlas)
// The preview has to show what the game will show, so it applies the same rule: a family that has a
// rectangle in the sheet samples the sheet, tiling inside that rectangle; Lamp# heads stay flat.
let ATLAS = null;
try {
  const table = JSON.parse(fs.readFileSync(path.join(repo, 'Assets', 'Resources', 'Story', 'map_atlas.json'), 'utf8'));
  const png = fs.readFileSync(path.join(repo, 'Assets', 'Resources', 'Tex', 'MapAtlasColor.png'));
  ATLAS = { entries: table.entries || [], image: 'data:image/png;base64,' + png.toString('base64') };
} catch (e) {
  ATLAS = null;
}
if (process.env.ATLAS === '0') ATLAS = null;          // ATLAS=0 renders the flat-colour map, for a before frame

// ---------------------------------------------------------------- scene source
const sceneSrc = fs.readFileSync(path.join(here, 'scene.js'), 'utf8');
const html = `<!doctype html><html><head><meta charset="utf-8">
<style>html,body{margin:0;height:100%;background:#05070a;overflow:hidden}canvas{display:block;width:100vw;height:100vh}</style>
<script type="importmap">{"imports":{"three":"/node_modules/three/build/three.module.js","three/addons/":"/node_modules/three/examples/jsm/"}}</script>
</head><body><script type="module">
import * as THREE from 'three';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
const DATA = ${JSON.stringify(data)};
const COLOUR = ${colourOf.toString()};
const EMISSIVE = ${emissive.toString()};
const ATLAS = ${JSON.stringify(ATLAS)};
${sceneSrc}
</script></body></html>`;

// ---------------------------------------------------------------- static server
const server = http.createServer((req, res) => {
  const url = req.url.split('?')[0];
  if (url === '/' || url === '/index.html') {
    res.writeHead(200, { 'content-type': 'text/html' });
    return res.end(html);
  }
  const file = url.startsWith('/node_modules/') ? path.join(here, url) : null;
  if (file && fs.existsSync(file)) {
    res.writeHead(200, { 'content-type': 'text/javascript' });
    return res.end(fs.readFileSync(file));
  }
  res.writeHead(404); res.end('no');
});
await new Promise((r) => server.listen(0, '127.0.0.1', r));
const port = server.address().port;

const browser = await puppeteer.launch({
  executablePath: '/usr/bin/google-chrome',
  headless: 'new',
  args: ['--no-sandbox', '--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--disable-dev-shm-usage'],
});
const page = await browser.newPage();
page.on('pageerror', (e) => console.log('PAGE ERROR:', e.message));
page.on('console', (m) => { if (m.type() === 'error') console.log('PAGE:', m.text()); });
await page.setViewport(mode === 'plan' ? { width: 1280, height: 720, deviceScaleFactor: 1 } : { width: 640, height: 360, deviceScaleFactor: 1 });
await page.goto(`http://127.0.0.1:${port}/index.html`, { waitUntil: 'networkidle0' });
await page.waitForFunction('window.__ready === true', { timeout: 60000 });

if (mode === 'video') {
  const fps = Number(process.argv[4] || 12);
  const info = await page.evaluate((sec, f) => window.__encode(sec, f), secs, fps);
  const err = await page.evaluate(() => window.__encError || null);
  if (!info) { console.log('encode failed:', err); process.exit(1); }
  const out = path.join(outDir, `${mapId}.ivf`);
  const head = Buffer.alloc(32);
  head.write('DKIF', 0, 'ascii');
  head.writeUInt16LE(0, 4);
  head.writeUInt16LE(32, 6);
  head.write('VP90', 8, 'ascii');
  head.writeUInt16LE(info.width, 12);
  head.writeUInt16LE(info.height, 14);
  head.writeUInt32LE(info.fps, 16);
  head.writeUInt32LE(1, 20);
  head.writeUInt32LE(info.chunks.length, 24);
  const parts = [head];
  for (const c of info.chunks) {
    const data = Buffer.from(c.data, 'base64');
    const fh = Buffer.alloc(12);
    fh.writeUInt32LE(data.length, 0);
    fh.writeBigUInt64LE(BigInt(c.ts), 4);
    parts.push(fh, data);
  }
  fs.writeFileSync(out, Buffer.concat(parts));
  console.log('wrote', out, info.chunks.length, 'frames', info.width + 'x' + info.height);
} else if (mode === 'bench') {
  await page.evaluate(() => { window.__secs = 90; });
  let t = Date.now();
  for (let i = 0; i < 6; i++) await page.evaluate((tt) => window.__walk(tt), i * 0.4);
  console.log('evaluate only ms/frame', ((Date.now() - t) / 6).toFixed(0));
  t = Date.now();
  for (let i = 0; i < 6; i++) {
    const d = await page.evaluate((tt) => { window.__walk(tt); return document.querySelector('canvas').toDataURL('image/jpeg', 0.9); }, i * 0.4);
    fs.writeFileSync(path.join(outDir, 'b.jpg'), Buffer.from(d.split(',')[1], 'base64'));
  }
  console.log('toDataURL ms/frame', ((Date.now() - t) / 6).toFixed(0));
  t = Date.now();
  for (let i = 0; i < 6; i++) { await page.evaluate((tt) => window.__walk(tt), i * 0.4); await page.screenshot({ path: path.join(outDir, 'b2.jpg'), type: 'jpeg', quality: 92 }); }
  console.log('screenshot ms/frame', ((Date.now() - t) / 6).toFixed(0));
} else if (mode === 'plan') {
  // plan <id> <levelY[,levelY...]>: the data's own levels by default, or the heights given
  const given = (process.argv[4] || '').split(',').filter((v) => v.length > 0).map(Number);
  const levels = given.length > 0
    ? given.map((y, i) => ({ i, y, name: String(y) }))
    : await page.evaluate(() => window.__levels());
  for (const lv of levels) {
    await page.evaluate((y) => window.__plan(y), lv.y);
    const file = path.join(outDir, `plan_${mapId}_${lv.i}.png`);
    await page.screenshot({ path: file });
    console.log('wrote', file, lv.name);
  }
} else if (mode === 'cine') {
  // cine <id> <secs> <fps> <from> <to>: the scripted camera in scene.js (window.__cine)
  const secs = Number(process.argv[4] || 40);
  const fps = Number(process.argv[5] || 15);
  const from = Number(process.argv[6] || 0);
  const to = Number(process.argv[7] || Math.round(secs * fps));
  const dir = path.join(outDir, 'frames');
  if (from === 0) fs.rmSync(dir, { recursive: true, force: true });
  fs.mkdirSync(dir, { recursive: true });
  const t0 = Date.now();
  for (let i = from; i < to; i++) {
    await page.evaluate((t) => window.__cine(t), i / fps);
    await page.screenshot({ path: path.join(dir, `f${String(i).padStart(5, '0')}.jpg`), type: 'jpeg', quality: 92 });
    if ((i - from) % 60 === 0) console.log(`frame ${i}/${to} ${((Date.now() - t0) / 1000).toFixed(0)}s`);
  }
  console.log('frames', to - from, 'in', ((Date.now() - t0) / 1000).toFixed(1), 's');
} else if (mode === 'still') {
  // still <id> <t> <width> <height> <file>: one hero frame, full size
  const t = Number(process.argv[4] || 34);
  const w = Number(process.argv[5] || 1920);
  const h = Number(process.argv[6] || 1080);
  const file = process.argv[7] || path.join(outDir, `${mapId}_hero.png`);
  await page.setViewport({ width: w, height: h, deviceScaleFactor: 1 });
  await page.evaluate((tt) => window.__cine(tt), t);
  await new Promise((r) => setTimeout(r, 250));
  await page.evaluate((tt) => window.__cine(tt), t);
  await page.screenshot({ path: file });
  console.log('wrote', file, w + 'x' + h, 't=' + t);
} else if (mode === 'view') {
  // view <id> <x,y,z> <tx,ty,tz> <w> <h> <file> [fov]: one frame from a camera you place by hand
  const [px, py, pz] = (process.argv[4] || '').split(',').map(Number);
  const [tx, ty, tz] = (process.argv[5] || '').split(',').map(Number);
  const w = Number(process.argv[6] || 1600);
  const h = Number(process.argv[7] || 900);
  const file = process.argv[8] || path.join(outDir, 'view.png');
  const fov = Number(process.argv[9] || 62);
  await page.setViewport({ width: w, height: h, deviceScaleFactor: 1 });
  await page.evaluate((a) => window.__view(...a), [px, py, pz, tx, ty, tz, fov]);
  await new Promise((r) => setTimeout(r, 250));
  await page.evaluate((a) => window.__view(...a), [px, py, pz, tx, ty, tz, fov]);
  await page.screenshot({ path: file });
  console.log('wrote', file, w + 'x' + h, 'from', px, py, pz, 'to', tx, ty, tz);
} else if (mode === 'cut') {
  // cut <id> <cx,cz> <radius> <aboveY> <x,y,z> <tx,ty,tz> <w> <h> <file> [fov]: the dollhouse view
  const [cx, cz] = (process.argv[4] || '').split(',').map(Number);
  const radius = Number(process.argv[5] || 20);
  const aboveY = Number(process.argv[6] || 99);
  const [px, py, pz] = (process.argv[7] || '').split(',').map(Number);
  const [tx, ty, tz] = (process.argv[8] || '').split(',').map(Number);
  const w = Number(process.argv[9] || 1600);
  const h = Number(process.argv[10] || 900);
  const file = process.argv[11] || path.join(outDir, 'cut.png');
  const fov = Number(process.argv[12] || 55);
  await page.setViewport({ width: w, height: h, deviceScaleFactor: 1 });
  await page.evaluate((a) => window.__cut(...a), [cx, cz, radius, aboveY, true]);
  await page.evaluate((a) => window.__view(...a), [px, py, pz, tx, ty, tz, fov]);
  await new Promise((r) => setTimeout(r, 250));
  await page.evaluate((a) => window.__view(...a), [px, py, pz, tx, ty, tz, fov]);
  await page.screenshot({ path: file });
  console.log('wrote', file, w + 'x' + h, 'cut above', aboveY);
} else if (mode === 'spot') {
  // a few frames spread over the walk, for a quick look before rendering the whole thing
  const n = Number(process.argv[4] || 6);
  await page.evaluate((sec) => { window.__secs = sec; }, 80);
  for (let i = 0; i < n; i++) {
    const t = (i / (n - 1)) * 80;
    await page.evaluate((tt) => window.__walk(tt), t);
    const file = path.join(outDir, `spot_${String(i).padStart(2, '0')}.jpg`);
    await page.screenshot({ path: file, type: 'jpeg', quality: 92 });
    console.log('wrote', file, 't=' + t.toFixed(1) + 's');
  }
} else {
  const fps = Number(process.argv[5] || 24);
  const from = Number(process.argv[6] || 0);
  const to = Number(process.argv[7] || Math.round(secs * fps));
  const frames = to - from;
  const dir = path.join(outDir, 'frames');
  if (from === 0) fs.rmSync(dir, { recursive: true, force: true });
  fs.mkdirSync(dir, { recursive: true });
  const t0 = Date.now();
  await page.evaluate((sec) => { window.__secs = sec; }, secs);
  for (let i = from; i < to; i++) {
    await page.evaluate((t) => window.__walk(t), i / fps);
    await page.screenshot({ path: path.join(dir, `f${String(i).padStart(5, '0')}.jpg`), type: 'jpeg', quality: 92 });
    if ((i - from) % 60 === 0) console.log(`frame ${i}/${to} ${((Date.now() - t0) / 1000).toFixed(0)}s`);
  }
  console.log('frames', frames, 'in', ((Date.now() - t0) / 1000).toFixed(1), 's');
}

await browser.close();
server.close();
