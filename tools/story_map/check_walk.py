#!/usr/bin/env python3
"""Walk each map's capture route against the colliders and report where a body would drop.

    python3 tools/story_map/check_walk.py [id ...]

The cutscene capture walks CaptureRoute point by point with a CharacterController, so the question
this answers is: standing at each point, is there ground under the next half metre, and is the step
down to it something a controller takes (stepOffset 0.45, slopeLimit 50)? A flight of treads reads as
a series of 0.27 m steps, which is fine; a missing floor reads as a fall of metres, which is not.

Ramps (a box with a pitch) are handled: the sample point is turned into the box's own frame, and the
top surface height is read there. Exit code 1 if any route has a break.
"""
import json, math, os, sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
STORY = os.path.join(ROOT, "Assets", "Resources", "Story")
STEP_OK = 0.5          # a drop a CharacterController takes without leaving the ground for long
SAMPLE = 0.5           # metres between samples along the route


def ground(x, z, boxes, below=None):
    """Highest collider top under (x, z), optionally only counting surfaces at or below `below`."""
    best = None
    for b in boxes:
        x0, x1, y0, y1, z0, z1 = b["b"]
        pitch = b.get("pitch", 0.0) or 0.0
        if abs(pitch) < 0.01:
            if not (x0 - 0.01 <= x <= x1 + 0.01 and z0 - 0.01 <= z <= z1 + 0.01):
                continue
            top = y1
        else:
            # Turn the point into the box's own frame. Unity rotates about +X: y' = y cos - z sin,
            # z' = y sin + z cos, so on the top face (local y = +hy) the local z is
            # (dz - hy sin) / cos, and the surface height there is cy + hy cos - lz sin.
            cx, cy, cz = (x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2
            th = math.radians(pitch)
            sin_t, cos_t = math.sin(th), math.cos(th)
            if abs(cos_t) < 1e-4:
                continue
            hy, hz = (y1 - y0) / 2, (z1 - z0) / 2
            lz = (z - cz - hy * sin_t) / cos_t
            if not (x0 - 0.01 <= x <= x1 + 0.01 and -hz - 0.01 <= lz <= hz + 0.01):
                continue
            top = cy + hy * cos_t - lz * sin_t
        if below is not None and top > below + 0.6:
            continue
        if best is None or top > best:
            best = top
    return best


def check(mid):
    d = json.load(open(os.path.join(STORY, mid + ".json")))
    boxes = [b for b in d["boxes"] if b.get("c")]
    route = [p["p"] for p in d["route"]]
    breaks = []
    prev = None
    for i in range(len(route) - 1):
        a, b = route[i], route[i + 1]
        seg = math.dist((a[0], a[2]), (b[0], b[2]))
        n = max(2, int(seg / SAMPLE))
        for k in range(n + 1):
            t = k / n
            x = a[0] + (b[0] - a[0]) * t
            z = a[2] + (b[2] - a[2]) * t
            want = a[1] + (b[1] - a[1]) * t
            g = ground(x, z, boxes, below=want + 1.2)
            if g is None:
                breaks.append(("no ground", i, round(x, 1), round(z, 1), None))
                prev = None
                continue
            if prev is not None and prev - g > STEP_OK:
                breaks.append(("drop %.2f m" % (prev - g), i, round(x, 1), round(z, 1), round(g, 2)))
            prev = g
    return breaks, len(route)


if __name__ == "__main__":
    ids = sys.argv[1:] or sorted(f[:-5] for f in os.listdir(STORY)
                                 if f.endswith(".json") and f not in ("stages.json", "map_atlas.json"))
    bad = 0
    for mid in ids:
        breaks, n = check(mid)
        if not breaks:
            print("%-22s route %d points: ground the whole way" % (mid, n))
            continue
        bad += 1
        print("%-22s route %d points: %d breaks" % (mid, n, len(breaks)))
        for b in breaks[:12]:
            print("    %-14s at route[%d] near (%s, %s) ground %s" % (b[0], b[1], b[2], b[3], b[4]))
        if len(breaks) > 12:
            print("    ... %d more" % (len(breaks) - 12))
    sys.exit(1 if bad else 0)
