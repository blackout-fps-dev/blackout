// three.js side of the preview renderer: builds the map from DATA, exposes __plan and __walk.
// DATA, COLOUR and EMISSIVE are injected by render.mjs.

const renderer = new THREE.WebGLRenderer({ antialias: false, preserveDrawingBuffer: false, powerPreference: 'high-performance' });
renderer.setSize(window.innerWidth, window.innerHeight, false);
window.__cap = { w: 720, h: 405 };
renderer.setPixelRatio(1);
document.body.appendChild(renderer.domElement);

const scene = new THREE.Scene();
scene.background = new THREE.Color(0x05070a);

const camera = new THREE.PerspectiveCamera(64, window.innerWidth / window.innerHeight, 0.06, 400);
const planCam = new THREE.OrthographicCamera(-1, 1, 1, -1, 0.1, 400);

// ---------------------------------------------------------------- lights
const amb = new THREE.AmbientLight(0xb9c6d6, 0.9);
scene.add(amb);
const hemi = new THREE.HemisphereLight(0x9fb6cc, 0x241f1a, 0.5);
scene.add(hemi);
const sun = new THREE.DirectionalLight(0xfff2dd, 0.85);
sun.position.set(-40, 80, 60);
scene.add(sun);

// A pool of point lights that follows the camera: the map has a hundred lamps and a software renderer
// cannot afford a hundred live lights, so the nearest twelve are kept lit. Geometry and layout are what
// a preview has to be right about; the pool keeps the local pools of light real.
const POOL = 12;
const lampLights = [];
for (let i = 0; i < POOL; i++) {
  const l = new THREE.PointLight(0xffe8be, 0, 12, 1.6);
  l.visible = false;
  scene.add(l);
  lampLights.push(l);
}
const lampData = (DATA.points || []).map((p) => ({
  pos: new THREE.Vector3(p.p[0], p.p[1], p.p[2]),
  colour: new THREE.Color(p.c[0], p.c[1], p.c[2]),
  intensity: p.i * 2.2,
  range: p.r * 1.5,
}));
function poolLights(at) {
  for (const l of lampLights) l.visible = false;
  const near = lampData
    .map((d) => ({ d, dist: d.pos.distanceToSquared(at) }))
    .sort((a, b) => a.dist - b.dist)
    .slice(0, POOL);
  for (let i = 0; i < near.length; i++) {
    const l = lampLights[i];
    l.position.copy(near[i].d.pos);
    l.color.copy(near[i].d.colour);
    l.intensity = near[i].d.intensity;
    l.distance = near[i].d.range;
    l.visible = true;
  }
}

// ---------------------------------------------------------------- geometry, one merged mesh per colour
const groups = new Map();          // key -> { geoms: [], level: Set }
const levelOf = (yc) => {
  let idx = 0;
  for (let i = 0; i < DATA.floors.length; i++) if (yc >= DATA.floors[i].y - 1.2) idx = i;
  return idx;
};

// ---------------------------------------------------------------- the map atlas
// MapKit's rule, mirrored: a box whose family has a rectangle in the sheet rides the atlas material
// and tiles inside that rectangle; Lamp# heads and anything without a family stay flat.
const TILE = { Concrete: 4, Concrete2: 4, Asphalt: 5, Brick: 3, Metal: 2, Wood: 2, Dark: 4, Lamp: 4,
  Glass: 4, Plaster: 4, Roof: 4, TileFloor: 4, TileWall: 4 };
const rectOf = (name) => {
  if (!ATLAS) return null;
  for (const e of ATLAS.entries) if (e.name === name) return e;
  return null;
};
let atlasTex = null;
if (ATLAS) {
  atlasTex = new THREE.TextureLoader().load(ATLAS.image);
  atlasTex.colorSpace = THREE.SRGBColorSpace;
  atlasTex.wrapS = atlasTex.wrapT = THREE.ClampToEdgeWrapping;
  atlasTex.anisotropy = 4;
  atlasTex.minFilter = THREE.LinearFilter;
  atlasTex.magFilter = THREE.LinearFilter;
  atlasTex.generateMipmaps = false;
}

// world-space UVs per face, so a wall tiles by the metre the way MapKit.Tile does: BoxGeometry gives
// every face 0..1, and the face's world size over the family's tile size is what it should span
function tileUV(g, w, h, d, tile) {
  const uv = g.attributes.uv;
  const dims = [[d, h], [d, h], [w, d], [w, d], [w, h], [w, h]];
  for (let f = 0; f < 6; f++) {
    const su = dims[f][0] / tile, sv = dims[f][1] / tile;
    for (let i = 0; i < 4; i++) {
      const idx = f * 4 + i;
      uv.setXY(idx, uv.getX(idx) * su, uv.getY(idx) * sv);
    }
  }
  uv.needsUpdate = true;
}

function atlasMaterial(rect, tint) {
  const m = new THREE.MeshLambertMaterial({ map: atlasTex, color: tint });
  m.onBeforeCompile = (sh) => {
    sh.uniforms.uRect = { value: new THREE.Vector4(rect.x, rect.y, rect.w, rect.h) };
    sh.fragmentShader = 'uniform vec4 uRect;\n' + sh.fragmentShader.replace(
      '#include <map_fragment>',
      '#ifdef USE_MAP\n' +
      '  vec2 atlasUv = fract(vMapUv) * uRect.zw + uRect.xy;\n' +
      '  diffuseColor *= texture2D(map, atlasUv);\n' +
      '#endif');
  };
  m.customProgramCacheKey = () => 'atlas';
  return m;
}

for (const box of DATA.boxes) {
  if (!box.r) continue;
  const [x0, x1, y0, y1, z0, z1] = box.b;
  const w = x1 - x0, h = y1 - y0, d = z1 - z0;
  const g = new THREE.BoxGeometry(w, h, d);
  if (box.yaw) g.rotateY(box.yaw * Math.PI / 180);
  g.translate((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2);
  const parts = box.k.split('#');
  const family = parts[0];
  const emissive = EMISSIVE(box.k);
  const sheet = ATLAS && !emissive ? rectOf(family) : null;
  const flat = ATLAS && !emissive && !sheet && parts[1] ? rectOf('Flat') : null;
  const rect = sheet || flat;
  let key, mat;
  if (rect) {
    let tint;
    if (sheet) {
      tint = parts[1] ? parseInt(parts[1], 16) : 0xffffff;
    } else {
      // the flat path darkens by 0.80 in MapKit to stop the sun clipping a pure colour to white
      const c = parseInt(parts[1], 16);
      const ch = (v) => Math.round(v * 0.8);
      tint = (ch((c >> 16) & 255) << 16) | (ch((c >> 8) & 255) << 8) | ch(c & 255);
    }
    tileUV(g, w, h, d, TILE[family] || 3);
    key = 'a:' + rect.name + ':' + tint.toString(16);
    mat = atlasMaterial(rect, tint);
  } else {
    const col = COLOUR(box.k);
    key = 'f:' + col + (emissive ? 'e' : '');
    mat = null;
  }
  if (!groups.has(key)) groups.set(key, { geoms: [], mat, flat: !rect, col: COLOUR(box.k), emissive, level: new Set() });
  const grp = groups.get(key);
  grp.geoms.push(g);
  grp.level.add(levelOf((y0 + y1) / 2));
}

const meshes = [];
for (const [key, grp] of groups) {
  const merged = mergeGeometries(grp.geoms, false);
  const mat = grp.mat || new THREE.MeshLambertMaterial({
    color: grp.col,
    emissive: grp.emissive ? grp.col : 0x000000,
    emissiveIntensity: grp.emissive ? 1.6 : 0,
  });
  const mesh = new THREE.Mesh(merged, mat);
  mesh.userData.levels = grp.level;
  scene.add(mesh);
  meshes.push(mesh);
}

// a car is one box in the data, drawn as the two-box shape MapKit.Car makes
for (const c of DATA.cars || []) {
  const body = new THREE.Mesh(new THREE.BoxGeometry(4.4, 0.8, 1.8), new THREE.MeshLambertMaterial({ color: COLOUR(c.k) }));
  body.position.set(c.x, 0.62, c.z); body.rotation.y = (-c.yaw * Math.PI) / 180; scene.add(body);
  const cab = new THREE.Mesh(new THREE.BoxGeometry(2.2, 0.62, 1.62), new THREE.MeshLambertMaterial({ color: COLOUR(c.k) }));
  cab.position.set(c.x, 1.28, c.z); cab.rotation.y = (-c.yaw * Math.PI) / 180; scene.add(cab);
}

// ---------------------------------------------------------------- the route
const route = (DATA.route || []).map((r) => new THREE.Vector3(r.p[0], r.p[1], r.p[2]));
const cum = [0];
for (let i = 1; i < route.length; i++) cum.push(cum[i - 1] + route[i].distanceTo(route[i - 1]));
const total = cum[cum.length - 1] || 1;

function at(d) {
  d = Math.max(0, Math.min(total, d));
  let i = 1;
  while (i < cum.length - 1 && cum[i] < d) i++;
  const t = (d - cum[i - 1]) / Math.max(1e-6, cum[i] - cum[i - 1]);
  return route[i - 1].clone().lerp(route[i], t);
}

const EYE = 1.62;
let yaw = 0, pitch = 0, first = true;

function lookAtSmooth(pos, ahead, dt) {
  const dir = ahead.clone().sub(pos);
  const wantYaw = Math.atan2(dir.x, dir.z);
  const wantPitch = Math.atan2(dir.y, Math.max(0.2, Math.hypot(dir.x, dir.z)));
  if (first) { yaw = wantYaw; pitch = wantPitch; first = false; }
  const k = 1 - Math.exp(-6 * dt);
  let dy = wantYaw - yaw;
  while (dy > Math.PI) dy -= Math.PI * 2;
  while (dy < -Math.PI) dy += Math.PI * 2;
  yaw += dy * k;
  pitch += (wantPitch - pitch) * k;
}

function placeCamera(pos, look) {
  camera.position.copy(pos);
  const dir = new THREE.Vector3(
    Math.sin(yaw) * Math.cos(pitch),
    Math.sin(pitch),
    Math.cos(yaw) * Math.cos(pitch),
  );
  camera.lookAt(pos.clone().add(dir.multiplyScalar(look)));
}

window.__walk = (t) => {
  renderer.clippingPlanes = [];
  const SKY = (DATA.sky && DATA.sky.length === 3)
    ? new THREE.Color(DATA.sky[0] / 255, DATA.sky[1] / 255, DATA.sky[2] / 255)
    : new THREE.Color(0x2c3a4d);
  scene.background = SKY;
  renderer.setClearColor(SKY, 1);
  hemi.intensity = 1.15;
  amb.intensity = 2.1;
  sun.intensity = 0.45;
  sun.position.set(-40, 80, 60);
  const secs = window.__secs || 80;
  const d = (t / secs) * total;
  const pos = at(d);
  const ahead = at(d + 4.5);
  pos.y += EYE;
  ahead.y += EYE;
  lookAtSmooth(pos, ahead, 1 / 24);
  placeCamera(pos, 6);
  poolLights(pos);
  // the lamp glow only matters where it can be seen: keep every light on, three culls by distance
  renderer.render(scene, camera);
};


// ---------------------------------------------------------------- cinematic shot
// A look-at-it camera for Raml Station: low on the island with the two trams, a drift past the
// shelter, then a slow rise and pull back over the square to the corniche and the sea.
const CINE_PATH = new THREE.CatmullRomCurve3([
  new THREE.Vector3(-46, 2.10, -11.5),
  new THREE.Vector3(-20, 2.10, -10.8),
  new THREE.Vector3(4, 2.20, -10.2),
  new THREE.Vector3(26, 2.40, -9.6),
  new THREE.Vector3(40, 7.5, -15.0),
  new THREE.Vector3(52, 20.0, -34.0),
  new THREE.Vector3(62, 42.0, -60.0),
], false, 'catmullrom', 0.35);
const CINE_LOOK = new THREE.CatmullRomCurve3([
  new THREE.Vector3(-8, 3.1, 0.0),
  new THREE.Vector3(12, 3.4, 1.0),
  new THREE.Vector3(26, 3.0, 2.0),
  new THREE.Vector3(34, 4.0, 18.0),
  new THREE.Vector3(24, 14.0, 110.0),
  new THREE.Vector3(14, 24.0, 210.0),
], false, 'catmullrom', 0.35);

window.__cineSecs = 40;
let cineShadows = false;
function enableShadows() {
  if (cineShadows) return;
  cineShadows = true;
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  sun.castShadow = true;
  sun.shadow.mapSize.set(2048, 2048);
  const c = sun.shadow.camera;
  c.left = -170; c.right = 170; c.top = 170; c.bottom = -170; c.near = 10; c.far = 500;
  sun.shadow.bias = -0.0006;
  for (const m of meshes) { m.castShadow = true; m.receiveShadow = true; }
  scene.traverse((o) => { if (o.isMesh) { o.castShadow = true; o.receiveShadow = true; } });
}

window.__cine = (t) => {
  // shadows off: they cost 5x the frame time in this renderer and barely read at this light angle
  renderer.clippingPlanes = [];
  const SKY = (DATA.sky && DATA.sky.length === 3)
    ? new THREE.Color(DATA.sky[0] / 255, DATA.sky[1] / 255, DATA.sky[2] / 255)
    : new THREE.Color(0x2c3a4d);
  scene.background = SKY;
  renderer.setClearColor(SKY, 1);
  hemi.intensity = 0.75;
  amb.intensity = 1.35;
  sun.intensity = 1.15;
  sun.position.set(-90, 120, 70);
  sun.target.position.set(20, 0, 40);
  sun.target.updateMatrixWorld();
  const u = Math.max(0, Math.min(1, t / window.__cineSecs));
  const e = u * u * (3 - 2 * u);                 // smoothstep: no snap at either end
  const pos = CINE_PATH.getPointAt(e);
  const look = CINE_LOOK.getPointAt(Math.min(1, e * 1.02));
  camera.fov = 50 + 14 * e;                      // widens as it rises
  camera.updateProjectionMatrix();
  camera.position.copy(pos);
  camera.lookAt(look);
  poolLights(pos);
  renderer.render(scene, camera);
};

// One camera, one frame, anywhere in the map: the interior and roof shots use this, because the
// cinematic path is a street walk and cannot be pointed at a room.
window.__view = (px, py, pz, tx, ty, tz, fov) => {
  camera.fov = fov || 62;
  camera.updateProjectionMatrix();
  camera.position.set(px, py, pz);
  camera.lookAt(new THREE.Vector3(tx, ty, tz));
  poolLights(new THREE.Vector3(px, py, pz));
  renderer.render(scene, camera);
};

// A dollhouse cut: hide every mesh whose centre is above y and near the point, so the floors of a
// building can be seen stacked instead of from inside one room.
window.__cut = (cx, cz, radius, aboveY, on) => {
  const box = new THREE.Box3();
  for (const m of meshes) {
    if (!m.geometry) continue;
    if (!m.geometry.boundingBox) m.geometry.computeBoundingBox();
    box.copy(m.geometry.boundingBox).applyMatrix4(m.matrixWorld);
    const c = box.getCenter(new THREE.Vector3());
    const near = Math.abs(c.x - cx) < radius && Math.abs(c.z - cz) < radius;
    // the tallest box wins: a ground-floor wall runs the whole height of the building, so hiding by
    // its centre would leave it standing after the floors above it were cut away
    if (!m.userData.cutHidden && near && box.max.y > aboveY) { m.visible = false; m.userData.cutHidden = true; }
    else if (on === false && m.userData.cutHidden) { m.visible = true; m.userData.cutHidden = false; }
  }
};

window.__levels = () => DATA.floors.map((f) => ({ i: f.i, y: f.y, name: f.name || '' }));

window.__plan = (levelY) => {
  // top-down slice of one level: two horizontal clipping planes cut the ceiling of that level away,
  // so the plan reads as the floor the player walks on
  const lo = levelY - 4.6, hi = levelY + 0.45;
  renderer.clippingPlanes = [
    new THREE.Plane(new THREE.Vector3(0, -1, 0), hi),
    new THREE.Plane(new THREE.Vector3(0, 1, 0), -lo),
  ];
  for (const l of lampLights) l.visible = false;
  scene.background = new THREE.Color(0xf2f0ea);
  renderer.setClearColor(0xf2f0ea, 1);
  hemi.intensity = 0.6;
  amb.intensity = 2.0;
  sun.intensity = 1.1;
  sun.position.set(30, 200, 45);

  let minX = 1e9, maxX = -1e9, minZ = 1e9, maxZ = -1e9;
  for (const box of DATA.boxes) {
    if (!box.r) continue;
    const y0 = box.b[2], y1 = box.b[3];
    if (y1 < lo || y0 > hi) continue;
    minX = Math.min(minX, box.b[0]); maxX = Math.max(maxX, box.b[1]);
    minZ = Math.min(minZ, box.b[4]); maxZ = Math.max(maxZ, box.b[5]);
  }
  if (minX > maxX) { minX = -10; maxX = 10; minZ = -10; maxZ = 10; }
  const cx = (minX + maxX) / 2, cz = (minZ + maxZ) / 2;
  const w = (maxX - minX) * 0.55, h = (maxZ - minZ) * 0.55;
  const aspect = window.innerWidth / window.innerHeight;
  const halfH = Math.max(h, w / aspect), halfW = halfH * aspect;
  planCam.left = -halfW; planCam.right = halfW; planCam.top = halfH; planCam.bottom = -halfH;
  planCam.position.set(cx, levelY + 120, cz);
  planCam.up.set(0, 0, -1);
  planCam.lookAt(cx, levelY, cz);
  planCam.updateProjectionMatrix();
  renderer.render(scene, planCam);
};

// Encode the walk inside the page with WebCodecs: a frame read back over the wire costs more than
// rendering it, so the pixels never leave the browser; only the encoded VP9 chunks do. The chunks are
// packed into a bare IVF file by the caller, which ffmpeg reads.
window.__encode = async (secs, fps) => {
  const W = window.__cap.w, H = window.__cap.h;
  const chunks = [];
  const enc = new VideoEncoder({
    output: (chunk) => {
      const buf = new Uint8Array(chunk.byteLength);
      chunk.copyTo(buf);
      let s = '';
      for (let i = 0; i < buf.length; i++) s += String.fromCharCode(buf[i]);
      chunks.push({ ts: chunk.timestamp, key: chunk.type === 'key', data: btoa(s) });
    },
    error: (e) => { window.__encError = String(e); },
  });
  const support = await VideoEncoder.isConfigSupported({ codec: 'vp09.00.10.08', width: W, height: H, bitrate: 9000000, framerate: fps });
  if (!support.supported) { window.__encError = 'vp9 not supported'; return null; }
  enc.configure({ codec: 'vp09.00.10.08', width: W, height: H, bitrate: 9000000, framerate: fps, latencyMode: 'quality' });
  const n = Math.round(secs * fps);
  for (let i = 0; i < n; i++) {
    window.__walk(i / fps);
    const frame = new VideoFrame(renderer.domElement, { timestamp: Math.round((i * 1e6) / fps), duration: Math.round(1e6 / fps) });
    enc.encode(frame, { keyFrame: i % (fps * 2) === 0 });
    frame.close();
    if (i % 24 === 23) await enc.flush();
  }
  await enc.flush();
  enc.close();
  return { width: W, height: H, fps, chunks };
};

window.__secs = 80;
window.__ready = true;
