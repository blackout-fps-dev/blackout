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
await page.setViewport({ width: 1280, height: 720, deviceScaleFactor: 1 });
await page.goto(`http://127.0.0.1:${port}/index.html`, { waitUntil: 'networkidle0' });
await page.waitForFunction('window.__ready === true', { timeout: 60000 });

if (mode === 'plan') {
  const levels = await page.evaluate(() => window.__levels());
  for (const lv of levels) {
    await page.evaluate((y) => window.__plan(y), lv.y);
    const file = path.join(outDir, `plan_${lv.i}.png`);
    await page.screenshot({ path: file });
    console.log('wrote', file, lv.name);
  }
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
  const fps = 24;
  const frames = Math.round(secs * fps);
  const dir = path.join(outDir, 'frames');
  fs.rmSync(dir, { recursive: true, force: true });
  fs.mkdirSync(dir, { recursive: true });
  const t0 = Date.now();
  await page.evaluate((sec) => { window.__secs = sec; }, secs);
  for (let i = 0; i < frames; i++) {
    await page.evaluate((t) => window.__walk(t), i / fps);
    await page.screenshot({ path: path.join(dir, `f${String(i).padStart(5, '0')}.jpg`), type: 'jpeg', quality: 92 });
    if (i % 120 === 0) console.log(`frame ${i}/${frames} ${((Date.now() - t0) / 1000).toFixed(0)}s`);
  }
  console.log('frames', frames, 'in', ((Date.now() - t0) / 1000).toFixed(1), 's');
}

await browser.close();
server.close();
