"""Checks a story map before it is captured or built.

    python3 tools/story_map/check_map.py ostervik_underground

Three things it refuses to let through:
  - a capture-route point that sits inside solid geometry, at eye height or at floor height;
  - a route segment that walks through a wall (sampled every 20 cm with a body radius);
  - a spawn or story anchor inside solid geometry.

It reads the same data the Unity builder reads, so a clean run means the camera in the capture pass
cannot be inside a wall at the sample it checked.
"""

import json
import math
import os
import sys

BODY = 0.32          # the radius the walk is checked with: a player is wider than this, the camera is not
EYE = 1.62
WALK = 1.4           # metres a second: the pace the capture route is timed at
MIN_WALK_SECONDS = 90.0   # a story map whose own route is shorter than this is a room, not a chapter
MIN_FOOTPRINT = 20000.0   # square metres: a map needs room the route does not use, so a fight can move


def load(mid):
    here = os.path.dirname(os.path.abspath(__file__))
    path = os.path.normpath(os.path.join(here, "..", "..", "Assets", "Resources", "Story", mid + ".json"))
    with open(path) as f:
        return json.load(f), path


def solids(d):
    """Every solid box as (box, cos, sin, cx, cz): a turned box is tested in its own frame."""
    out = []
    for b in d["boxes"]:
        if not b["c"]:
            continue
        yaw = math.radians(b.get("yaw", 0.0) or 0.0)
        bb = b["b"]
        out.append((bb, math.cos(yaw), math.sin(yaw), (bb[0] + bb[1]) * 0.5, (bb[4] + bb[5]) * 0.5))
    return out


def to_local(sol, p):
    """World point into the box's own frame (Unity yaw turns local +x toward -z)."""
    bb, co, si, cx, cz = sol
    dx, dz = p[0] - cx, p[2] - cz
    return (cx + dx * co - dz * si, p[1], cz + dx * si + dz * co)


def inside(sol, p, radius=0.0):
    box = sol[0] if len(sol) == 5 else sol
    x0, x1, y0, y1, z0, z1 = box
    x, y, z = p
    return (x0 - radius < x < x1 + radius and y0 - radius < y < y1 + radius and z0 - radius < z < z1 + radius)


def hit(solids, p, radius):
    for sol in solids:
        if inside(sol, to_local(sol, p), radius):
            return sol[0]
    return None


def floor_under(sol, x, z, y_hint):
    """The top of whatever the walk is standing on: a slab, a stair tread, a platform."""
    best = y_hint
    for s in sol:
        b = s[0]
        lp = to_local(s, (x, y_hint, z))
        x0, x1, y0, y1, z0, z1 = b
        if x0 - 0.15 <= lp[0] <= x1 + 0.15 and z0 - 0.15 <= lp[2] <= z1 + 0.15:
            if y1 <= y_hint + 0.45 and y1 > best - 2.2:
                best = max(best, y1)
    return best


def blocked(sol, p, radius):
    """Is there something in the body column at this spot: from knee height to the top of the head."""
    x, y, z = p
    fy = floor_under(sol, x, z, y)
    lo, hi = fy + 0.35, fy + 1.72
    for s in sol:
        b = s[0]
        lp = to_local(s, p)
        x0, x1, y0, y1, z0, z1 = b
        if not (x0 - radius < lp[0] < x1 + radius and z0 - radius < lp[2] < z1 + radius):
            continue
        # a stair tread the walk is standing on, or the next one up, is not an obstruction
        if y1 <= fy + 0.62 and y0 >= fy - 0.35:
            continue
        if y1 > lo and y0 < hi:
            return b
    return None


def main():
    mid = sys.argv[1] if len(sys.argv) > 1 else "ostervik_underground"
    d, path = load(mid)
    sol = solids(d)
    bad = 0
    print(f"{mid}: {len(d['boxes'])} boxes ({len(sol)} solid), {len(d['route'])} route points, "
          f"{len(d['spawns'])} spawns, {len(d['anchors'])} anchors")

    route = [tuple(p["p"]) for p in d["route"]]

    for i, p in enumerate(route):
        b = blocked(sol, p, 0.16)
        if b:
            bad += 1
            print(f"  ROUTE point {i} {tuple(round(v, 2) for v in p)} blocked by {b}")

    for i in range(len(route) - 1):
        a, b = route[i], route[i + 1]
        steps = max(1, int(math.dist(a, b) / 0.2))
        for s in range(steps + 1):
            t = s / steps
            p = (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t)
            box = blocked(sol, p, BODY)
            if box:
                bad += 1
                print(f"  SEGMENT {i}->{i + 1} blocked at {tuple(round(v, 2) for v in p)} by {box}")
                break

    for i, p in enumerate(d["spawns"]):
        q = (p["x"], p["y"], p["z"])
        b = blocked(sol, q, BODY)
        if b:
            bad += 1
            print(f"  SPAWN {i} {tuple(round(v, 2) for v in q)} blocked by {b}")
    for a in d["anchors"]:
        q = (a["p"][0], a["p"][1], a["p"][2])
        b = blocked(sol, q, BODY)
        if b:
            bad += 1
            print(f"  ANCHOR {a['id']} {tuple(round(v, 2) for v in q)} blocked by {b}")

    # 4. the size of the map itself: the rule that came out of Ostervik being too small to stage a scene
    length = sum(math.dist(route[i], route[i + 1]) for i in range(len(route) - 1))
    secs = length / WALK
    xs = [b["b"][0] for b in d["boxes"]] + [b["b"][1] for b in d["boxes"]]
    zs = [b["b"][4] for b in d["boxes"]] + [b["b"][5] for b in d["boxes"]]
    span_x, span_z = max(xs) - min(xs), max(zs) - min(zs)
    footprint = span_x * span_z
    print(f"  size: route {length:.0f} m = {secs:.0f} s at {WALK} m/s; footprint {span_x:.0f} x {span_z:.0f} m "
          f"= {footprint:.0f} m2")
    if secs < MIN_WALK_SECONDS:
        bad += 1
        print(f"  TOO SMALL: the walk is {secs:.0f} s, under the {MIN_WALK_SECONDS:.0f} s minimum")
    if footprint < MIN_FOOTPRINT:
        bad += 1
        print(f"  TOO SMALL: footprint {footprint:.0f} m2 is under the {MIN_FOOTPRINT:.0f} m2 minimum")

    print("OK" if bad == 0 else f"{bad} problems")
    return 0 if bad == 0 else 1


if __name__ == "__main__":
    sys.exit(main())
