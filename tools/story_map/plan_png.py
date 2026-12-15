#!/usr/bin/env python3
"""Draw a 2D architectural plan of one level of a story map straight from the
JSON the game consumes (Assets/Resources/Story/<id>.json).

    python3 tools/story_map/plan_png.py <map_id> [outdir]

One PNG per level: floors filled, walls in solid dark, anchor callouts, the
capture route dashed, a scale bar and a title block with the real numbers.
"""
import json, math, os, sys
from PIL import Image, ImageDraw, ImageFont

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
STORY = os.path.join(REPO, "Assets", "Resources", "Story")
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"
FONTB = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"

W, H = 2200, 1500
SS = 2                      # supersample factor
PAPER = (244, 241, 234)
INK = (34, 34, 34)
FLOOR = (214, 208, 195)
WALL = (74, 74, 78)
WALLLINE = (28, 28, 30)
ROUTE = (31, 111, 235)
ANCHOR = (200, 40, 40)
LIGHT = (255, 190, 60)


def f(size, bold=False):
    return ImageFont.truetype(FONTB if bold else FONT, size)


def load(map_id):
    with open(os.path.join(STORY, map_id + ".json")) as fh:
        return json.load(fh)


def _rlen(d):
    r = d.get("route", [])
    pts = [(q["p"] if isinstance(q, dict) else q) for q in r]
    return sum(math.dist(pts[i], pts[i + 1]) for i in range(len(pts) - 1)) if len(pts) > 1 else 0.0


def level_boxes(d, y):
    """Walls, props and furniture standing on level y. Floor/ceiling slabs are
    skipped: they would cover the whole plan as one dark rectangle."""
    out = []
    for b in d.get("boxes", []):
        x0, x1, y0, y1, z0, z1 = b["b"]
        if not (y0 >= y - 1.6 and y0 <= y + 3.2):
            continue
        if (y1 - y0) < 0.45:            # slab: floor or ceiling plate
            continue
        if (x1 - x0) * (z1 - z0) > 1200:  # huge mass, not a plan element
            continue
        out.append((x0, x1, z0, z1, b.get("k", "")))
    return out


def level_rects(d, i):
    return [r for r in d.get("rects", []) if r.get("floor") == i]


def draw_level(d, li, outdir, y=None, name=None):
    if y is None:
        fl = d["floors"][li]
        y = float(fl["y"])
        name = fl.get("name", "level %d" % li)
    else:
        y = float(y)
        name = name or ("Section at y = %+.1f m" % y)
    boxes = level_boxes(d, y)
    rects = level_rects(d, li)

    # extents: the room rects define the level; boxes are clipped to them so a
    # stair shaft or a lamp mast from another level cannot stretch the drawing
    xs, zs = [], []
    for r in rects:
        x0, x1, z0, z1 = r["r"]
        xs += [x0, x1]; zs += [z0, z1]
    if not xs:
        for x0, x1, z0, z1, k in boxes:
            xs += [x0, x1]; zs += [z0, z1]
    if not xs:
        return None
    minx, maxx, minz, maxz = min(xs), max(xs), min(zs), max(zs)
    raw_w, raw_d = maxx - minx, maxz - minz
    m = 8.0
    minx -= m; maxx += m; minz -= m; maxz += m
    boxes = [b for b in boxes
             if b[0] >= minx - 12 and b[1] <= maxx + 12 and b[2] >= minz - 12 and b[3] <= maxz + 12]

    _xs, _zs = [], []
    for r in rects:
        _x0, _x1, _z0, _z1 = r["r"]; _xs += [_x0, _x1]; _zs += [_z0, _z1]
    _sx = max(1e-6, (max(_xs) - min(_xs)) + 16.0)
    _sz = max(1e-6, (max(_zs) - min(_zs)) + 16.0)
    _pad0, _title0 = 90 * SS, 96 * SS
    _sc_w = (W * SS - 2 * _pad0) / _sx
    _h = _title0 + _sz * _sc_w + 2 * _pad0
    _h = max(640 * SS, min(2600 * SS, _h))
    HH = int(_h / SS)
    img = Image.new("RGB", (W * SS, int(_h)), PAPER)
    dr = ImageDraw.Draw(img)
    title_h = 96 * SS
    pad = 90 * SS
    spanx, spanz = max(1e-6, maxx - minx), max(1e-6, maxz - minz)
    Hss = img.size[1]
    sc = min((W * SS - 2 * pad) / spanx, (Hss - title_h - 2 * pad) / spanz)
    ox = (W * SS - spanx * sc) / 2
    oy = title_h + (Hss - title_h - spanz * sc) / 2

    def P(x, z):
        # +Z points up the page
        return (ox + (x - minx) * sc, oy + (maxz - z) * sc)

    # floor plates
    for r in rects:
        x0, x1, z0, z1 = r["r"]
        dr.rectangle([P(x0, z1), P(x1, z0)], fill=FLOOR)

    # room labels from the rects
    for r in rects:
        x0, x1, z0, z1 = r["r"]
        lab = r.get("label")
        if not lab or (x1 - x0) < 6 or (z1 - z0) < 6:
            continue
        cx, cy = P((x0 + x1) / 2, (z0 + z1) / 2)
        tw = dr.textlength(lab, font=f(15 * SS))
        dr.text((cx - tw / 2, cy - 8 * SS), lab, font=f(15 * SS), fill=(70, 70, 70))

    # walls / props: light fill with a drawn edge so the plan reads as a drawing
    for x0, x1, z0, z1, k in boxes:
        a, b = P(x0, z1), P(x1, z0)
        dx, dz = abs(x1 - x0), abs(z1 - z0)
        thin = min(dx, dz) < 1.1 and max(dx, dz) > 2.0   # a wall, not a crate
        dr.rectangle([a, b], fill=WALL if thin else (222, 216, 204),
                     outline=WALLLINE, width=2 * SS)

    # lights on this level
    for p in d.get("points", []):
        px, py, pz = p["p"]
        if abs(py - y) < 3.0:
            cx, cy = P(px, pz)
            rr = 4 * SS
            dr.ellipse([cx - rr, cy - rr, cx + rr, cy + rr], fill=LIGHT)

    # route (only on the level it belongs to, drawn on every level for context)
    route = d.get("route", [])
    if route:
        pts = []
        for i, q in enumerate(route):
            p3 = q["p"] if isinstance(q, dict) else q
            qx, qy, qz = p3[0], p3[1], p3[2]
            pts.append((qx, qz, qy))
        # dashed polyline in page space
        dash, gap = 14 * SS, 10 * SS
        for i in range(len(pts) - 1):
            x0, z0, yy0 = pts[i]; x1, z1, yy1 = pts[i + 1]
            if abs(yy0 - y) > 4.0 and abs(yy1 - y) > 4.0:
                continue
            a, b = P(x0, z0), P(x1, z1)
            L = math.hypot(b[0] - a[0], b[1] - a[1])
            if L < 1: continue
            t = 0.0
            while t < L:
                t2 = min(L, t + dash)
                dr.line([(a[0] + (b[0] - a[0]) * t / L, a[1] + (b[1] - a[1]) * t / L),
                         (a[0] + (b[0] - a[0]) * t2 / L, a[1] + (b[1] - a[1]) * t2 / L)],
                        fill=ROUTE, width=3 * SS)
                t = t2 + gap

    # anchors near this level
    _ai = 0
    for an in d.get("anchors", []):
        ax, ay, az = an["p"]
        if abs(ay - y) > 4.0:
            continue
        _ai += 1
        cx, cy = P(ax, az)
        rr = 8 * SS
        dr.ellipse([cx - rr, cy - rr, cx + rr, cy + rr], fill=ANCHOR, outline=(255, 255, 255), width=2 * SS)
        label = an["id"].replace("_", " ")
        dy = (-9 if _ai % 2 else -26) * SS
        dr.text((cx + 14 * SS, cy + dy), label, font=f(15 * SS, True), fill=ANCHOR)

    # title block
    dr.rectangle([0, 0, W * SS, title_h], fill=(30, 32, 36))
    title = "%s  -  %s" % (d["name"], name)
    dr.text((36 * SS, 16 * SS), title, font=f(30 * SS, True), fill=(255, 255, 255))
    sub = "level y = %+.1f m   |   %.0f x %.0f m   |   %d boxes on this level   |   route %.0f m / %.0f s" % (
        y, raw_w, raw_d, len(boxes),
        _rlen(d), _rlen(d) / 1.4)
    dr.text((36 * SS, 56 * SS), sub, font=f(17 * SS), fill=(210, 214, 220))

    # scale bar
    target = 240 * SS
    nice = [1, 2, 5, 10, 20, 25, 50, 100, 200, 500]
    mlen = min(nice, key=lambda n: abs(n * sc - target))
    bx, by = W * SS - 60 * SS - mlen * sc, Hss - 60 * SS
    dr.line([(bx, by), (bx + mlen * sc, by)], fill=INK, width=4 * SS)
    for xx in (bx, bx + mlen * sc):
        dr.line([(xx, by - 8 * SS), (xx, by + 8 * SS)], fill=INK, width=3 * SS)
    dr.text((bx + mlen * sc / 2 - 20 * SS, by - 34 * SS), "%d m" % mlen, font=f(16 * SS, True), fill=INK)

    # north arrow (+Z)
    ax0, ay0 = W * SS - 70 * SS, title_h + 70 * SS
    dr.line([(ax0, ay0 + 26 * SS), (ax0, ay0 - 20 * SS)], fill=INK, width=4 * SS)
    dr.polygon([(ax0, ay0 - 34 * SS), (ax0 - 10 * SS, ay0 - 14 * SS), (ax0 + 10 * SS, ay0 - 14 * SS)], fill=INK)
    dr.text((ax0 - 6 * SS, ay0 + 30 * SS), "N", font=f(16 * SS, True), fill=INK)

    # source line, in the title band so it never sits on the drawing
    src = "geometry from Assets/Resources/Story/%s.json" % d["id"]
    tw = dr.textlength(src, font=f(14 * SS))
    dr.text((W * SS - tw - 36 * SS, 62 * SS), src, font=f(14 * SS), fill=(150, 155, 162))

    img = img.resize((W, HH), Image.LANCZOS)
    safe = name.lower().replace(" ", "_").replace("/", "_")
    out = os.path.join(outdir, "plan_%s_%d_%s.png" % (d["id"], li, safe))
    img.save(out, optimize=True)
    return out


def main():
    if len(sys.argv) < 2:
        print(__doc__); return 1
    map_id = sys.argv[1]
    outdir = sys.argv[2] if len(sys.argv) > 2 else os.path.join(REPO, "tools", "story_map", "plans")
    os.makedirs(outdir, exist_ok=True)
    d = load(map_id)
    for i in range(len(d["floors"])):
        p = draw_level(d, i, outdir)
        print(p)
    for extra in sys.argv[3:]:
        y = float(extra)
        p = draw_level(d, len(d["floors"]), outdir, y=y)
        print(p)
    return 0


if __name__ == "__main__":
    sys.exit(main())
