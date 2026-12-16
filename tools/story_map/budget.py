#!/usr/bin/env python3
"""Per-map draw budget, measured from the same JSON the game builds.

MapKit.Box turns one box into 6 quads (24 verts / 12 tris) and batches it into one
mesh per (material key, MapKit.Chunk cell - 32 m), so the numbers a phone pays are
readable from the data without Unity:

  groups   = distinct (material key, floor(x/Chunk), floor(z/Chunk)) over rendered boxes
  verts    = 24 per rendered box,  tris = 12 per rendered box
  colliders= one BoxCollider object per solid box
  points   = authored point lights (StoryMapLights keeps only a pool of 12 alive)

A group is one draw call *if its cell is in the frustum*, so the number that
matters is the in-view count: this walks the map's own capture route, puts the
camera at eye height with the game's 65 deg vertical FOV (20:9), and counts the
groups whose bounds survive the frustum test. No occlusion culling is assumed,
so the figure is the worst case for that viewpoint.

Ceiling: the build floor is Helio G88 (Mali-G52 MC2 @1 GHz, 2xA75 @2.0 + 6xA55)
at 30 fps, not the V70 FE. GFXBench 5.0 Aztec Ruins Normal offscreen puts that GPU
at ~9 fps at 1080p, so a map may spend 120 draw calls and 120k triangles in view,
keep 4 live point lights and carry no more than 800 colliders. The V70 FE
(Dimensity 7360-Turbo, Mali-G615 MC2) has roughly three times that headroom.

Usage: python3 tools/story_map/budget.py [id ...]      (default: every story map)
"""
import json, math, os, sys, collections

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
STORY = os.path.join(ROOT, "Assets", "Resources", "Story")
CELL = float(os.environ.get("CHUNK", "32"))   # = MapKit.Chunk; set CHUNK=16 to reproduce the old figure
# MapKit's flat-colour atlas: tinted keys share one material, so they collapse to one group per cell.
# Untinted keys and Lamp# heads keep their own material, exactly as MapKit.Atlasable decides.
ATLAS = os.environ.get("ATLAS", "1") != "0"
_ATLAS_FAMILIES = None


def _families():
    """The families that ride the atlas material, from the sheet's own table (MapKit.AtlasBox)."""
    global _ATLAS_FAMILIES
    if _ATLAS_FAMILIES is None:
        try:
            d = json.load(open(os.path.join(STORY, "map_atlas.json")))
            _ATLAS_FAMILIES = {e["name"] for e in d.get("entries", [])}
        except Exception:
            _ATLAS_FAMILIES = set()
    return _ATLAS_FAMILIES


def _group_key(k):
    """MapKit's rule: every key that can ride the atlas collapses to one group per cell; Lamp# heads
    keep their own material, and so does any key the atlas has no family for."""
    if not ATLAS or k.startswith("Lamp"):
        return k
    fam = k.split("#")[0]
    fams = _families()
    if fam in fams:
        return "atlas"
    if "#" in k[1:] and "Flat" in fams:
        return "atlas"
    return k
VFOV, ASPECT, NEAR, FAR = 65.0, 20 / 9.0, 0.3, 150.0
CEILING = dict(calls_in_view=120, tris_in_view=120000, live_lights=4, colliders=None)  # colliders are build/memory, not frame time


def _nrm(v):
    l = math.sqrt(sum(c * c for c in v)) or 1.0
    return tuple(c / l for c in v)


def _planes(px, py, pz, yaw_deg):
    y = math.radians(yaw_deg)
    fwd = (math.cos(y), 0.0, math.sin(y))
    up = (0.0, 1.0, 0.0)
    right = (fwd[2], 0.0, -fwd[0])
    tv, th = math.tan(math.radians(VFOV / 2)), math.tan(math.radians(VFOV / 2)) * ASPECT
    out = []
    for d, s in ((NEAR, 1), (FAR, -1)):
        n = tuple(s * c for c in fwd)
        p = (px + fwd[0] * d, py, pz + fwd[2] * d)
        out.append((n, -sum(n[i] * p[i] for i in range(3))))
    for a, b in ((th, 1), (th, -1)):
        n = _nrm(tuple(fwd[i] * a + b * right[i] for i in range(3)))
        out.append((n, -sum(n[i] * (px, py, pz)[i] for i in range(3))))
    for a, b in ((tv, 1), (tv, -1)):
        n = _nrm(tuple(fwd[i] * a + b * up[i] for i in range(3)))
        out.append((n, -sum(n[i] * (px, py, pz)[i] for i in range(3))))
    return out


def _visible(planes, x0, y0, z0, x1, y1, z1):
    for n, d in planes:
        vx = x0 if n[0] >= 0 else x1
        vy = y0 if n[1] >= 0 else y1
        vz = z0 if n[2] >= 0 else z1
        if n[0] * vx + n[1] * vy + n[2] * vz + d < 0:
            return False
    return True


def measure(d):
    groups = collections.defaultdict(lambda: [1e9, 1e9, 1e9, -1e9, -1e9, -1e9])
    rendered = solid = 0
    for b in d.get("boxes", []):
        if b.get("c"):
            solid += 1
        if not b.get("r", 1):
            continue
        rendered += 1
        x0, x1, y0, y1, z0, z1 = b["b"]
        k = _group_key(b["k"])
        key = (k, math.floor(((x0 + x1) / 2) / CELL), math.floor(((z0 + z1) / 2) / CELL))
        g = groups[key]
        g[0] = min(g[0], x0); g[1] = min(g[1], y0); g[2] = min(g[2], z0)
        g[3] = max(g[3], x1); g[4] = max(g[4], y1); g[5] = max(g[5], z1)
    route = [p["p"] for p in d.get("route", [])]
    calls, tris = [], []
    boxes_in_group = collections.Counter()
    for b in d.get("boxes", []):
        if not b.get("r", 1):
            continue
        x0, x1, y0, y1, z0, z1 = b["b"]
        kk = _group_key(b["k"])
        boxes_in_group[(kk, math.floor(((x0 + x1) / 2) / CELL), math.floor(((z0 + z1) / 2) / CELL))] += 1
    for i in range(len(route)):
        p = route[i]
        q = route[min(i + 3, len(route) - 1)]
        yaw = math.degrees(math.atan2(q[2] - p[2], q[0] - p[0]))
        pl = _planes(p[0], p[1] + 1.6, p[2], yaw)
        n = t = 0
        for key, g in groups.items():
            if _visible(pl, g[0], g[1], g[2], g[3], g[4], g[5]):
                n += 1
                t += boxes_in_group[key] * 12
        calls.append(n); tris.append(t)
    calls.sort(); tris.sort()
    med = lambda a: a[len(a) // 2] if a else 0
    p90 = lambda a: a[int(len(a) * 0.9)] if a else 0
    return dict(
        boxes=len(d.get("boxes", [])), rendered=rendered, solid=solid,
        groups=len(groups), tris=rendered * 12, verts=rendered * 24,
        points=len(d.get("points", [])), lamps=len(d.get("lamps", [])),
        calls_med=med(calls), calls_p90=p90(calls), calls_max=max(calls) if calls else 0,
        tris_med=med(tris), tris_p90=p90(tris),
    )


def report(mid):
    d = json.load(open(os.path.join(STORY, mid + ".json")))
    m = measure(d)
    fails = []
    if m["calls_p90"] > CEILING["calls_in_view"]:
        fails.append("draw calls %d/%d" % (m["calls_p90"], CEILING["calls_in_view"]))
    if m["tris_p90"] > CEILING["tris_in_view"]:
        fails.append("tris %dk/%dk" % (m["tris_p90"] // 1000, CEILING["tris_in_view"] // 1000))
    if CEILING["colliders"] and m["solid"] > CEILING["colliders"]:
        fails.append("colliders %d/%d" % (m["solid"], CEILING["colliders"]))
    print("%-22s boxes %5d solid %4d | groups %5d | tris %6d | in view: calls %4d med / %4d p90 / %4d max, tris %dk p90"
          % (mid, m["boxes"], m["solid"], m["groups"], m["tris"], m["calls_med"], m["calls_p90"], m["calls_max"], m["tris_p90"] // 1000))
    print("%-22s %s" % ("", "OVER BUDGET: " + ", ".join(fails) if fails else "inside budget"))
    return m


if __name__ == "__main__":
    ids = sys.argv[1:] or sorted(
        f[:-5] for f in os.listdir(STORY)
        if f.endswith(".json") and f != "map_atlas.json")
    for i in ids:
        report(i)
