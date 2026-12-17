"""Builds chapter one: RAML STATION, Alexandria.

    python3 tools/story_map/build_alex_raml.py

The street layout is not invented. tools/story_map/data/raml_osm.json is a real OpenStreetMap
extract around محطة الرمل: every building footprint, every named street, the two tram tracks and the
tram stops. This file projects it to metres, turns it so the tram runs along +x, and rebuilds it in
the kit's box language: blocks, balconies, shopfronts, rails, the island platform, the sea at the edge.

What it does not carry: no Google mesh, no OSM geometry copied verbatim. The footprints are reduced to
their best-fit rectangle (a building is a box in this engine), heights come from the OSM level tag where
it exists and from the street's own look where it does not. The square is cleared and rebuilt by hand.
"""

import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from kit import Map, write  # noqa: E402

REPO = os.path.dirname(os.path.dirname(HERE))
OSM = os.path.join(HERE, "data", "raml_osm.json")
OUT = os.path.join(REPO, "Assets", "Resources", "Story", "alex_raml.json")

LAT0, LON0 = 31.201459, 29.901005          # the Raml Station tram stop
M_LAT = 110574.0
M_LON = 111320.0 * math.cos(math.radians(LAT0))
ROT = math.radians(-24.0)                   # the tram line runs at 24 degrees: turn it onto +x
COS_R, SIN_R = math.cos(ROT), math.sin(ROT)

X0, X1 = -240.0, 250.0                      # the map, metres, in the turned frame
Z0, Z1 = -210.0, 250.0
SEA_Z = 232.0                               # the sea starts here, at the north edge

PLAZA_R = 66.0                              # the square: no OSM block survives inside this radius
FLOOR_H = 3.4

# The four buildings the player can walk into: centre x, centre z, width, depth. One list, because the
# OSM block loop has to know where they are as much as the enterable() calls do.
SITES = [(56.0, 40.0, 20.0, 14.0), (26.0, 84.0, 20.0, 14.0), (-34.0, 88.0, 24.0, 16.0), (98.0, -34.0, 22.0, 16.0)]

WALLS = ["Plaster#D9C9A8", "Plaster#C9A87C", "Plaster#C7B79B", "Brick#9A6B52",
         "Plaster#D6C3A0", "Plaster#BFA07E", "Plaster#CDB69A", "Concrete2#C4BBA8"]
SHOPS = ["Dark#3A3330", "Glass#5E7A80", "Wood#6B4A2E", "Metal#4A5054"]
RAIL = "Metal#6E7378"
ROAD = "Asphalt#3E3C3A"
WALK = "Concrete#BDB6A6"


def W(lat, lon):
    """Lat/lon to map metres: origin at the station, +x along the tram, +z across it."""
    x = (lon - LON0) * M_LON
    z = (lat - LAT0) * M_LAT
    return (x * COS_R - z * SIN_R, x * SIN_R + z * COS_R)


def hull(pts):
    pts = sorted(set((round(p[0], 2), round(p[1], 2)) for p in pts))
    if len(pts) < 3:
        return pts

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])

    lower, upper = [], []
    for p in pts:
        while len(lower) >= 2 and cross(lower[-2], lower[-1], p) <= 0:
            lower.pop()
        lower.append(p)
    for p in reversed(pts):
        while len(upper) >= 2 and cross(upper[-2], upper[-1], p) <= 0:
            upper.pop()
        upper.append(p)
    return lower[:-1] + upper[:-1]


def min_rect(pts):
    """Best-fit rectangle: centre, two side lengths, angle in radians. A building becomes one box."""
    h = hull(pts)
    if len(h) < 3:
        xs = [p[0] for p in pts]
        zs = [p[1] for p in pts]
        return ((min(xs) + max(xs)) * 0.5, (min(zs) + max(zs)) * 0.5,
                max(1.0, max(xs) - min(xs)), max(1.0, max(zs) - min(zs)), 0.0)
    best = None
    for i in range(len(h)):
        ax, az = h[i]
        bx, bz = h[(i + 1) % len(h)]
        ang = math.atan2(bz - az, bx - ax)
        ca, sa = math.cos(-ang), math.sin(-ang)
        us = [p[0] * ca - p[1] * sa for p in h]
        vs = [p[0] * sa + p[1] * ca for p in h]
        du, dv = max(us) - min(us), max(vs) - min(vs)
        if best is None or du * dv < best[0]:
            best = (du * dv, ang, (max(us) + min(us)) * 0.5, (max(vs) + min(vs)) * 0.5, du, dv)
    _, ang, cu, cv, du, dv = best
    ca, sa = math.cos(ang), math.sin(ang)
    cx = cu * ca - cv * sa
    cz = cu * sa + cv * ca
    if dv > du:
        du, dv = dv, du
        ang += math.pi * 0.5
    return (cx, cz, du, dv, ang)


def place(m, cx, cz, a, u, v, su, sv, y0, y1, key, collide=True, render=True):
    """A box in a building's own frame: u along its long side, v across, a in radians."""
    wx = cx + u * math.cos(a) - v * math.sin(a)
    wz = cz + u * math.sin(a) + v * math.cos(a)
    m.Rb(wx, wz, su, sv, y0, y1, -math.degrees(a), key, collide, render)


def strip(m, p0, p1, width, y0, y1, key, collide=False, step=18.0):
    """A long thin thing between two points: a road, a rail, a kerb."""
    dx, dz = p1[0] - p0[0], p1[1] - p0[1]
    L = math.hypot(dx, dz)
    if L < 0.3:
        return
    a = math.atan2(dz, dx)
    n = max(1, int(L / step))
    for i in range(n):
        t0, t1 = i / n, (i + 1) / n
        mx, mz = p0[0] + dx * (t0 + t1) * 0.5, p0[1] + dz * (t0 + t1) * 0.5
        m.Rb(mx, mz, L / n + 0.4, width, y0, y1, -math.degrees(a), key, collide, True)


ROAD_W = {"primary": 15.0, "secondary": 12.0, "tertiary": 10.0, "residential": 8.5,
          "living_street": 7.5, "service": 5.5, "pedestrian": 9.0, "footway": 2.6, "steps": 3.0}


def clip(p0, p1, x0, x1, z0, z1):
    """Liang-Barsky: the part of a segment that is inside the map. OSM ways run far past it."""
    dx, dz = p1[0] - p0[0], p1[1] - p0[1]
    t0, t1 = 0.0, 1.0
    for pp, qq in ((-dx, p0[0] - x0), (dx, x1 - p0[0]), (-dz, p0[1] - z0), (dz, z1 - p0[1])):
        if abs(pp) < 1e-9:
            if qq < 0:
                return None
            continue
        r = qq / pp
        if pp < 0:
            if r > t1:
                return None
            t0 = max(t0, r)
        else:
            if r < t0:
                return None
            t1 = min(t1, r)
    if t0 >= t1:
        return None
    return ((p0[0] + dx * t0, p0[1] + dz * t0), (p0[0] + dx * t1, p0[1] + dz * t1))


def build_ground(m, streets, tram):
    m.slab(X0, X1, Z0, Z1, "Concrete2#8E8B84", top=-0.05, thick=1.0)      # the base under everything
    for s in streets:
        pts = [W(*q) for q in s["p"]]
        w = ROAD_W.get(s["k"], 7.0)
        keep = []
        for i in range(len(pts) - 1):
            c = clip(pts[i], pts[i + 1], X0, X1, Z0, Z1)
            if c:
                keep.append(c)
        pts = [p for seg in keep for p in seg]
        if len(pts) < 2:
            continue
        for i in range(len(pts) - 1):
            strip(m, pts[i], pts[i + 1], w, 0.0, 0.02, ROAD)
            # kerbs either side, so a street reads as a street from eye height
            for side in (-1, 1):
                a = math.atan2(pts[i + 1][1] - pts[i][1], pts[i + 1][0] - pts[i][0])
                ox, oz = -math.sin(a) * side * (w * 0.5 + 1.4), math.cos(a) * side * (w * 0.5 + 1.4)
                strip(m, (pts[i][0] + ox, pts[i][1] + oz), (pts[i + 1][0] + ox, pts[i + 1][1] + oz),
                      3.0, 0.0, 0.14, WALK)
    # the tram bed and its four rails
    for t in tram:
        pts = [W(*q) for q in t["p"]]
        segs = [c for c in (clip(pts[i], pts[i + 1], X0, X1, Z0, Z1) for i in range(len(pts) - 1)) if c]
        pts = [p for seg in segs for p in seg]
        for i in range(len(pts) - 1):
            strip(m, pts[i], pts[i + 1], 7.4, 0.0, 0.03, "Concrete2#7A7772")
            a = math.atan2(pts[i + 1][1] - pts[i][1], pts[i + 1][0] - pts[i][0])
            for off in (-2.55, -1.12, 1.12, 2.55):
                ox, oz = -math.sin(a) * off, math.cos(a) * off
                strip(m, (pts[i][0] + ox, pts[i][1] + oz), (pts[i + 1][0] + ox, pts[i + 1][1] + oz),
                      0.14, 0.03, 0.10, RAIL, step=10.0)


def build_block(m, cx, cz, du, dv, ang, levels, key, detail):
    """One street block. detail 0: the mass only. 1: plus parapet, shopfront and window bands.
    2: plus balconies, which is what a Raml Station facade is, so they are spent where they show."""
    h = max(10.2, min(27.2, levels * FLOOR_H))
    m.Rb(cx, cz, du, dv, 0.0, h, -math.degrees(ang), key)
    if detail <= 0:
        return
    for u in (-du * 0.5 + 0.25, du * 0.5 - 0.25):
        place(m, cx, cz, ang, u, 0.0, 0.5, dv, h, h + 0.9, "Concrete#9C968A", False)
    for v in (-dv * 0.5 + 0.25, dv * 0.5 - 0.25):
        place(m, cx, cz, ang, 0.0, v, du, 0.5, h, h + 0.9, "Concrete#9C968A", False)
    for v in (-dv * 0.5 - 0.12, dv * 0.5 + 0.12):
        place(m, cx, cz, ang, 0.0, v, du - 0.6, 0.24, 0.0, 4.0, SHOPS[int(abs(cx + cz)) % len(SHOPS)], False)
    for f in range(1, min(levels, 6)):
        y = f * FLOOR_H + 0.9
        for v in (-dv * 0.5 - 0.06, dv * 0.5 + 0.06):
            place(m, cx, cz, ang, 0.0, v, du - 2.0, 0.12, y, y + 1.45, "Glass#3E4E52", False)
    if detail <= 1:
        return
    floors = max(1, min(3, levels - 1))
    n = max(2, int(du / 4.6))
    for v in (-dv * 0.5, dv * 0.5):
        sd = -1 if v < 0 else 1
        for f in range(1, floors + 1):
            y = f * FLOOR_H
            for i in range(n):
                u = -du * 0.5 + (i + 0.5) * (du / n)
                place(m, cx, cz, ang, u, v + sd * 0.75, 2.9, 1.5, y, y + 0.22, "Concrete#B5AE9E", False)
                place(m, cx, cz, ang, u, v + sd * 1.45, 2.9, 0.10, y + 0.22, y + 1.05, "Metal#4C4A46", False)


def slab_hole(m, x0, x1, z0, z1, hx0, hx1, hz0, hz1, key, top, thick):
    """A floor slab with a hole in it. A stair that climbs into a solid slab is a stair that goes
    nowhere, and the flight has to pass through the floor it arrives on."""
    m.slab(x0, x1, z0, hz0, key, top=top, thick=thick)
    m.slab(x0, x1, hz1, z1, key, top=top, thick=thick)
    m.slab(x0, hx0, hz0, hz1, key, top=top, thick=thick)
    m.slab(hx1, x1, hz0, hz1, key, top=top, thick=thick)


def stair_chain(m, x, z0, z1, y0, y1, n=5):
    """A hand-placed chain of nodes up one flight.

    A grid is a flat rectangle, so no grid can follow a stair. This is the same thing BuildingMap
    does in C#: a handful of nodes down the middle of the flight, each one a step higher, close
    enough together that BuildNav's 26 m linecast joins them and far enough apart that they are not
    the same node twice. Without it the levels stay disconnected: a man in an apartment can move
    around the flat and can never come down.
    """
    # one node per step, standing on the top of that step: the flights are solid boxes from the floor
    # up, so a node at the interpolated height sits inside the next step and nothing can reach it
    steps = 10
    for i in range(steps):
        t = (i + 0.5) / float(steps)
        m.wp(x, y0 + (y1 - y0) * (i + 1) / float(steps) + 0.25, z0 + (z1 - z0) * t)


def enterable(m, cx, cz, sx, sz, floors, key, door, label, anchor_id, anchor_name, furniture):
    """A building the player can walk into and up: a ground floor with the door and the first flight,
    an apartment on every floor above it, stairs that keep going, and a roof deck he can stand on.

    The inside is real rooms, not mass: each upper floor is a slab, a corridor down the middle, two
    apartments either side of it with a doorway each, furniture, one light and one enemy spawn. The
    stair lands on the roof through a hole in the slab, and the roof is walled with a parapet.
    """
    t = 0.34
    dw, dh = 2.6, 2.9
    y0 = 0.10
    x0, x1 = cx - sx * 0.5, cx + sx * 0.5
    z0, z1 = cz - sz * 0.5, cz + sz * 0.5
    h = y0 + FLOOR_H * floors                       # top of the walls, roof slab sits here
    m.slab(x0, x1, z0, z1, "Concrete#B0A99A", top=y0, thick=0.5)

    # ---- ground floor: four walls, one door
    if door == "west":
        m.B(x0, x0 + t, y0, h, z0, cz - dw * 0.5, key)
        m.B(x0, x0 + t, y0, h, cz + dw * 0.5, z1, key)
        m.B(x0, x0 + t, dh, h, cz - dw * 0.5, cz + dw * 0.5, key)
        m.door(x0 + t * 0.5, cz, 90.0, dw, dh, -96.0, y0)
        m.B(x1 - t, x1, y0, h, z0, z1, key)
        m.B(x0, x1, y0, h, z0, z0 + t, key)
        m.B(x0, x1, y0, h, z1 - t, z1, key)
    elif door == "east":
        m.B(x1 - t, x1, y0, h, z0, cz - dw * 0.5, key)
        m.B(x1 - t, x1, y0, h, cz + dw * 0.5, z1, key)
        m.B(x1 - t, x1, dh, h, cz - dw * 0.5, cz + dw * 0.5, key)
        m.door(x1 - t * 0.5, cz, 90.0, dw, dh, -96.0, y0)
        m.B(x0, x0 + t, y0, h, z0, z1, key)
        m.B(x0, x1, y0, h, z0, z0 + t, key)
        m.B(x0, x1, y0, h, z1 - t, z1, key)
    else:                                   # south face
        m.B(x0, cx - dw * 0.5, y0, h, z0, z0 + t, key)
        m.B(cx + dw * 0.5, x1, y0, h, z0, z0 + t, key)
        m.B(cx - dw * 0.5, cx + dw * 0.5, dh, h, z0, z0 + t, key)
        m.door(cx, z0 + t * 0.5, 0.0, dw, dh, -96.0, y0)
        m.B(x0, x1, y0, h, z1 - t, z1, key)
        m.B(x0, x0 + t, y0, h, z0, z1, key)
        m.B(x1 - t, x1, y0, h, z0, z1, key)

    # ---- the ground floor is one room: the counter, the furniture the caller passed in, the light
    for f in furniture:
        m.B(cx + f[0] - f[2] * 0.5, cx + f[0] + f[2] * 0.5, y0, f[4], cz + f[1] - f[3] * 0.5,
            cz + f[1] + f[3] * 0.5, f[5])
    m.point(cx, y0 + FLOOR_H - 0.4, cz, 9.0, 0.9, (1.0, 0.86, 0.62))
    m.anchor(anchor_id, anchor_name, cx, y0, cz)
    m.spawn_in(cx, y0, cz)

    # ---- the first flight: ground floor to the first apartment
    m.stairs(cx + sx * 0.5 - 3.4, cx + sx * 0.5 - 2.0, cz - sz * 0.5 + 1.2, cz + sz * 0.5 - 1.2,
             y0, y0 + FLOOR_H, n=10)
    stair_chain(m, cx + sx * 0.5 - 2.7, cz - sz * 0.5 + 1.2, cz + sz * 0.5 - 1.2, y0, y0 + FLOOR_H)

    # ---- every floor above the ground: slab, corridor, two apartments, a light, a man in each
    for f in range(2, floors + 1):
        yb = y0 + (f - 1) * FLOOR_H                 # the slab this floor stands on
        yt = yb + FLOOR_H
        # the hole is over the flight that ARRIVES on this floor, which was built on the previous
        # pass: east for an even floor below, west for an odd one
        # east unless the arriving flight was one of the odd-numbered west ones. The ground flight is
        # east, and the flight from floor 2 is east too, so the first two floors both open east.
        if (f - 1) <= 1 or (f - 1) % 2 == 0:
            hx0, hx1 = cx + sx * 0.5 - 3.8, cx + sx * 0.5 - 1.6
        else:
            hx0, hx1 = cx - sx * 0.5 + 1.6, cx - sx * 0.5 + 3.8
        slab_hole(m, x0 + t, x1 - t, z0 + t, z1 - t, hx0, hx1, cz - sz * 0.5 + 0.8, cz + sz * 0.5 - 0.8,
                  "Concrete#9E978A", yb, 0.3)
        # a window band on the two long faces, and the wall above and below it
        for v in (z0, z1 - t):
            m.B(x0, x1, yb, yb + 0.9, v, v + t, key)
            m.B(x0, x1, yb + 2.4, yt, v, v + t, key)
            m.B(x0, x1, yb + 0.9, yb + 2.4, v + 0.12, v + t - 0.12, "Glass#3E4E52", False)
        # the corridor down the middle of the building, with a doorway at each end
        for v in (cz - 0.9, cz + 0.7):
            m.B(x0 + t, cx - 1.2, yb, yt, v, v + 0.2, key)
            m.B(cx + 1.2, x1 - t, yb, yt, v, v + 0.2, key)
        # two apartments either side, one partition in each, one bed and one table in each
        for side in (-1, 1):
            za = cz + side * 0.9
            zb = cz + side * (sz * 0.5 - t)
            lo, hi = min(za, zb), max(za, zb)
            mid = cx + (sx * 0.18) * side
            m.B(mid - 0.1, mid + 0.1, yb, yt, lo + 0.6, hi - 0.6, key)     # partition with a way round it
            m.B(cx - 2.6, cx - 1.4, yb, yb + 0.55, lo + 1.0, lo + 2.6, "Wood#6B4A2E")   # a bed
            m.B(cx + 1.2, cx + 2.2, yb, yb + 0.78, hi - 2.2, hi - 1.2, "Wood#7A5636")   # a table
            # In the room, not in the corner: a corner can sit inside the neighbouring block's mass.
            # AN INTERIOR ANCHOR, not a street one. MapKit keeps the inside of a building in its own
            # list, and the game reads that list to put a man in a flat who waits behind the door
            # instead of a man standing in the open. A flat anchor left in the street list is worse
            # than useless: the street pool is filtered by distance from the player (10-25 m for his
            # own side, 35 m out for the other), and a flat five metres away can never be chosen for
            # the men it exists for - while a street man who did pick it would stand inside a wall.
            m.spawn_in(cx + (1.6 if side > 0 else -1.6), yb + 0.05, (lo + hi) * 0.5)
        m.point(cx, yt - 0.5, cz, 7.0, 0.75, (1.0, 0.88, 0.68))
        # the next flight, alternating ends so the shaft is not a chimney
        if f < floors:
            if f % 2 == 0:
                m.stairs(cx + sx * 0.5 - 3.4, cx + sx * 0.5 - 2.0, cz - sz * 0.5 + 1.2, cz + sz * 0.5 - 1.2,
                         yb, yt, n=10)
                stair_chain(m, cx + sx * 0.5 - 2.7, cz - sz * 0.5 + 1.2, cz + sz * 0.5 - 1.2, yb, yt)
            else:
                m.stairs(cx - sx * 0.5 + 2.0, cx - sx * 0.5 + 3.4, cz + sz * 0.5 - 1.2, cz - sz * 0.5 + 1.2,
                         yb, yt, n=10)
                stair_chain(m, cx - sx * 0.5 + 2.7, cz + sz * 0.5 - 1.2, cz - sz * 0.5 + 1.2, yb, yt)

    # ---- the roof: a slab with a hole over the stair, a parapet, and a way up to it
    yr = y0 + FLOOR_H * floors
    sx0, sx1 = cx + sx * 0.5 - 3.8, cx + sx * 0.5 - 1.6      # the stair shaft, in plan
    sz0, sz1 = cz - sz * 0.5 + 0.8, cz + sz * 0.5 - 0.8
    m.B(x0, x1, yr, yr + 0.3, z0, sz0, "Concrete#A8A296")                       # south of the hole
    m.B(x0, x1, yr, yr + 0.3, sz1, z1, "Concrete#A8A296")                       # north of the hole
    m.B(x0, sx0, yr, yr + 0.3, sz0, sz1, "Concrete#A8A296")                     # west of it
    m.B(sx1, x1, yr, yr + 0.3, sz0, sz1, "Concrete#A8A296")                     # east of it
    for (ax0, ax1, az0, az1) in ((x0, x1, z0, z0 + 0.3), (x0, x1, z1 - 0.3, z1),
                                 (x0, x0 + 0.3, z0, z1), (x1 - 0.3, x1, z0, z1)):
        m.B(ax0, ax1, yr + 0.3, yr + 1.15, az0, az1, key)                       # the parapet
    m.stairs(cx + sx * 0.5 - 3.4, cx + sx * 0.5 - 2.0, cz + sz * 0.5 - 1.2, cz - sz * 0.5 + 1.2,
             y0 + FLOOR_H * (floors - 1), yr, n=10)
    stair_chain(m, cx + sx * 0.5 - 2.7, cz + sz * 0.5 - 1.2, cz - sz * 0.5 + 1.2, y0 + FLOOR_H * (floors - 1), yr)
    # ---- navigation: one grid per level, inside the building's own walls.
    # The map's ground grid is a 10 m pass over the whole street and it already covers the ground
    # floor of every building, so only the levels above it and the roof are added. Step 5, because
    # MapKit's own note says interiors need four or the nodes land in walls and the squad stands still.
    for f in range(1, floors):
        m.grid(x0 + t + 1.0, x1 - t - 1.0, z0 + t + 1.0, z1 - t - 1.0, 5.0, y0 + f * FLOOR_H)
    m.grid(x0 + 1.0, x1 - 1.0, z0 + 1.0, z1 - 1.0, 5.0, yr + 0.3)

    m.spawn(cx, yr + 0.35, cz + sz * 0.25)
    m.point(cx, yr + 1.6, cz, 8.0, 0.55, (0.85, 0.9, 1.0))
    m.rect(x0, x1, z0, z1, 2, label)


def build_station(m):
    """The island platform and its canopy: the thing the chapter is named after."""
    m.B(-36, 36, 0.0, 0.35, -2.0, 2.0, "Concrete#B8B2A4")               # the island
    m.B(-36, 36, 0.33, 0.35, -2.0, 2.0, "Concrete2#C6C0B2", False)
    for x in range(-32, 33, 8):
        m.B(x - 0.16, x + 0.16, 0.35, 4.1, -1.9, -1.58, RAIL)           # canopy columns, off the walk line
        m.B(x - 0.16, x + 0.16, 0.35, 4.1, 1.58, 1.9, RAIL)
    m.B(-34, 34, 4.1, 4.32, -2.6, 2.6, "Metal#7C7A72", False)           # the canopy
    m.B(-34, 34, 4.32, 4.42, -2.6, -2.3, "Metal#5E5C56", False)
    m.B(-34, 34, 4.32, 4.42, 2.3, 2.6, "Metal#5E5C56", False)
    for x in range(-28, 29, 6):                                          # benches along the island
        m.B(x, x + 2.2, 0.35, 0.80, -1.55, -1.05, "Wood#6B4A2E")
        m.B(x, x + 2.2, 0.35, 0.80, 1.05, 1.55, "Wood#6B4A2E")
    for x in (-30, -10, 10, 30):
        m.point(x, 3.7, 0.0, 11.0, 0.85, (1.0, 0.9, 0.72))
    m.rect(-36, 36, -2.0, 2.0, 2, "island platform")
    tram_car(m, -18.0, -1.85)
    tram_car(m, 9.0, 1.85)
    m.anchor("A3_TRAM", "The island platform, Raml Station", 0.0, 0.35, 0.0)
    m.spawn(0.0, 0.35, 0.0)


def tram_car(m, x, z, flip=1):
    """One blue and cream Alexandria tram, standing at the island."""
    L, Wd, H = 13.6, 2.5, 3.15
    m.B(x - L * 0.5, x + L * 0.5, 0.35, H, z - Wd * 0.5, z + Wd * 0.5, "Plaster#22409A")
    m.B(x - L * 0.5, x + L * 0.5, 0.35, 1.05, z - Wd * 0.5 - 0.04, z + Wd * 0.5 + 0.04, "Plaster#1B3478")
    m.B(x - L * 0.5, x + L * 0.5, 1.05, 1.35, z - Wd * 0.5 - 0.05, z + Wd * 0.5 + 0.05, "Plaster#E6D9B4", False)
    m.B(x - L * 0.5, x + L * 0.5, 1.35, 2.55, z - Wd * 0.5 - 0.05, z + Wd * 0.5 + 0.05, "Glass#274A5E", False)
    m.B(x - L * 0.5, x + L * 0.5, 2.55, 2.75, z - Wd * 0.5 - 0.05, z + Wd * 0.5 + 0.05, "Plaster#E6D9B4", False)
    m.B(x - L * 0.5 + 0.3, x + L * 0.5 - 0.3, H, H + 0.22, z - Wd * 0.5 + 0.2, z + Wd * 0.5 - 0.2, "Metal#4C4A46", False)
    for ex in (x - L * 0.5 + 0.6, x + L * 0.5 - 0.6):
        m.B(ex - 0.9, ex + 0.9, 0.05, 0.42, z - 0.95, z + 0.95, "Metal#2E2C2A")
    m.point(x, 2.4, z, 6.0, 0.7, (1.0, 0.9, 0.72))


def build_square(m, lamp_xz):
    """The square itself: paving, planters, benches, kiosks. Nothing invented that the eye can check."""
    m.B(-72, 96, 0.02, 0.10, -56, 62, "Concrete#B6B0A2", False)          # the paving
    for i in range(-6, 9):                                               # paving joints, so it reads as slabs
        m.B(i * 12.0, i * 12.0 + 0.12, 0.10, 0.12, -56, 62, "Concrete2#A29C8E", False)
    for (px, pz, pw, pd) in ((-58, 34, 10, 7), (-58, -30, 9, 8), (74, 52, 11, 6), (40, -44, 9, 7)):
        m.B(px - pw * 0.5, px + pw * 0.5, 0.10, 0.55, pz - pd * 0.5, pz + pd * 0.5, "Concrete#9C968A")
        m.B(px - pw * 0.5 + 0.3, px + pw * 0.5 - 0.3, 0.55, 0.62, pz - pd * 0.5 + 0.3,
            pz + pd * 0.5 - 0.3, "Plaster#6E7A4E", False)                # a planter with soil
        for k in range(3):
            m.shrub(px - pw * 0.3 + k * pw * 0.3, pz, 1.3)
    for bx in (-30, 20, 62):
        for bz in (-20, 26):
            m.B(bx - 1.1, bx + 1.1, 0.10, 0.55, bz - 0.3, bz + 0.3, "Wood#6B4A2E")
            m.B(bx - 1.1, bx + 1.1, 0.55, 0.95, bz - 0.34, bz - 0.24, "Wood#5A3E26", False)
    for (lx, lz) in lamp_xz:
        m.lamp(lx, lz, 7.0)
        m.point(lx, 6.4, lz, 13.0, 0.8, (1.0, 0.86, 0.6))
    m.rect(-72, 96, -56, 62, 5, "the square")
    m.anchor("A2_SQUARE", "Raml Station square, by the kiosks", -40.0, 0.10, 20.0)


def build_sea(m):
    """The sea, visual only, past the corniche at the north edge. No swimming, no water movement."""
    m.B(X0, X1, -1.4, 0.06, SEA_Z, Z1 + 60, "Glass#3B7385")              # the water
    m.B(X0, X1, -1.4, 0.04, SEA_Z - 1.0, SEA_Z, "Concrete2#8C877C")      # the sea wall
    m.B(X0, X1, 0.0, 0.03, SEA_Z - 24, SEA_Z - 9, ROAD)                  # the corniche
    for x in range(int(X0), int(X1), 4):                                  # the railing along the water
        m.B(x, x + 0.13, 0.04, 1.15, SEA_Z - 1.5, SEA_Z - 1.37, "Metal#55534E", False)
    m.B(X0, X1, 1.10, 1.18, SEA_Z - 1.55, SEA_Z - 1.3, "Metal#55534E", False)
    for x in range(int(X0) + 8, int(X1), 26):
        m.lamp(x, SEA_Z - 6.0, 8.0)
        m.point(x, 7.3, SEA_Z - 6.0, 16.0, 0.8, (1.0, 0.85, 0.6))
    m.rect(X0, X1, SEA_Z, Z1, 4, "the sea")
    m.rect(X0, X1, SEA_Z - 24, SEA_Z - 9, 1, "the corniche")


ROUTE_PTS = [(-206, -6), (-170, -5), (-120, -4), (-70, -2), (-42, 0), (-20, 0), (0, 0), (24, 0),
             (40, 0), (44, 10), (46, 26), (45, 40), (50, 40), (44, 40), (44, 52), (36, 66),
             (26, 74), (26, 80), (26, 74), (18, 70), (8, 80), (2, 96), (2, 120), (2, 150),
             (2, 178), (2, 196), (12, 202), (40, 204), (90, 204), (140, 204), (180, 204)]


def near_route(x, z, r):
    """Nothing may be built on the walk the capture films."""
    for i in range(len(ROUTE_PTS) - 1):
        ax, az = ROUTE_PTS[i]
        bx, bz = ROUTE_PTS[i + 1]
        dx, dz = bx - ax, bz - az
        L2 = dx * dx + dz * dz
        t = 0.0 if L2 < 1e-6 else max(0.0, min(1.0, ((x - ax) * dx + (z - az) * dz) / L2))
        px, pz = ax + dx * t, az + dz * t
        if (x - px) ** 2 + (z - pz) ** 2 < r * r:
            return True
    return False


def fill_street_walls(m, streets, occupied):
    """OSM maps only a fraction of the blocks around Raml Station, so the street walls are completed
    from the street lines themselves: rows of five and six storey buildings set back from the kerb.
    That continuous frontage, not the individual footprint, is what the place looks like."""
    made = 0
    for st in streets:
        w = ROAD_W.get(st["k"], 7.0)
        if w < 6.0:
            continue
        pts = [W(*q) for q in st["p"]]
        for i in range(len(pts) - 1):
            c = clip(pts[i], pts[i + 1], X0, X1, Z0, Z1)
            if not c:
                continue
            a, b = c
            dx, dz = b[0] - a[0], b[1] - a[1]
            L = math.hypot(dx, dz)
            if L < 12:
                continue
            ang = math.atan2(dz, dx)
            nx, nz = -math.sin(ang), math.cos(ang)
            n = max(1, int(L / 19.0))
            for k in range(n):
                t = (k + 0.5) / n
                mx, mz = a[0] + dx * t, a[1] + dz * t
                for side in (-1, 1):
                    off = w * 0.5 + 2.2 + 7.0
                    cx, cz = mx + nx * side * off, mz + nz * side * off
                    if not (X0 + 6 < cx < X1 - 6 and Z0 + 6 < cz < Z1 - 6):
                        continue
                    if cz > SEA_Z - 30:
                        continue
                    if math.hypot(cx, cz) < PLAZA_R + 8:
                        continue
                    if CORRIDOR[0] - 11 < cx < CORRIDOR[1] + 11 and cz > CORRIDOR[2] - 6:
                        continue
                    if any((cx - ox) ** 2 + (cz - oz) ** 2 < 225.0 for ox, oz in occupied):
                        continue
                    if near_route(cx, cz, 15.0):
                        continue
                    lv = 4 + ((k + int(abs(mx + cz))) % 3)
                    detail = 2 if math.hypot(cx, cz) < 165 else 1
                    build_block(m, cx, cz, 19.8, 14.0, ang, lv, WALLS[(k + side) % len(WALLS)], detail)
                    occupied.append((cx, cz))
                    made += 1
    return made


CORRIDOR = (-14.0, 18.0, 30.0)          # Saad Zaghloul: the street from the square up to the corniche


def in_corridor(cx, cz, du, dv):
    return (cx + du * 0.5 > CORRIDOR[0] - 4 and cx - du * 0.5 < CORRIDOR[1] + 4
            and cz + dv * 0.5 > CORRIDOR[2])


def main():
    osm = json.load(open(OSM))
    m = Map("alex_raml", "RAML STATION")
    m.player_start = [-206.0, 0.12, -6.0]
    m.player_yaw = 90.0
    m.walkable = [(X0 + X1) * 0.5, 0.0, (Z0 + Z1) * 0.5, X1 - X0, 34.0, Z1 - Z0]
    # The floors of the four enterable buildings, registered once because all four are built on the
    # same FLOOR_H and the same slab heights. MapKit.FloorAt picks the floor from the player's height,
    # and the minimap draws one picture per floor, so these have to be real levels, not decoration.
    m.floor_at(0, 0.0, "Street")
    for _f in range(1, 6):
        m.floor_at(_f, 0.10 + _f * FLOOR_H, "Floor %d" % _f)
    m.floor_at(6, 0.10 + 6 * FLOOR_H, "Roof")
    m.sky = [176, 198, 214]                  # a bright hazy Alexandria afternoon

    build_ground(m, osm["streets"], osm["tram"])
    build_station(m)
    build_square(m, [(-46, -40), (-22, 44), (34, 48), (62, -44), (-4, 96), (60, 96)])
    build_sea(m)

    # the street up to the corniche, carved through whatever OSM block stood there
    m.B(CORRIDOR[0], CORRIDOR[1], 0.0, 0.03, CORRIDOR[2], SEA_Z - 24, ROAD)
    for x in (CORRIDOR[0] - 1.5, CORRIDOR[1] + 1.5):
        m.B(x - 1.5, x + 1.5, 0.0, 0.14, CORRIDOR[2], SEA_Z - 24, WALK, False)

    n_blocks = 0
    skipped = 0
    occupied = [(ex, ez) for (ex, ez, _w, _d) in SITES]   # the four enterable sites stay clear
    for b in osm["buildings"]:
        pts = [W(*q) for q in b["p"]]
        if len(pts) < 3:
            continue
        cx, cz, du, dv, ang = min_rect(pts)
        if du < 6.0 or dv < 6.0:
            continue
        if not (X0 + 3 < cx < X1 - 3 and Z0 + 3 < cz < Z1 - 3):
            continue
        if cz + dv * 0.5 > SEA_Z - 26:
            continue
        plaza = math.hypot(cx, cz)
        if near_route(cx, cz, 13.0):
            skipped += 1
            continue
        if plaza < PLAZA_R or in_corridor(cx, cz, du, dv):
            skipped += 1
            continue
        lv = b.get("lv") or ""
        try:
            levels = int(float(lv))
        except ValueError:
            levels = 5
        levels = max(3, min(8, levels))
        # a block that stands where an enterable building goes has to go, or the building is buried
        # in the OSM mass and its door opens into a wall. The four sites are cut out of the massing.
        half_u, half_v = du * 0.5 * abs(math.cos(ang)) + dv * 0.5 * abs(math.sin(ang)), \
                         du * 0.5 * abs(math.sin(ang)) + dv * 0.5 * abs(math.cos(ang))
        if any(abs(cx - ex) < half_u + ew * 0.5 + 1.0 and abs(cz - ez) < half_v + ed * 0.5 + 1.0
               for (ex, ez, ew, ed) in SITES):
            skipped += 1
            continue
        detail = 2 if plaza < 120 else 1
        build_block(m, cx, cz, du, dv, ang, levels, WALLS[n_blocks % len(WALLS)], detail)
        occupied.append((cx, cz))
        n_blocks += 1

    filled = fill_street_walls(m, osm["streets"], occupied)
    for side in (-1, 1):                     # the frontage of Saad Zaghloul, up to the corniche
        x = CORRIDOR[0] - 8.0 if side < 0 else CORRIDOR[1] + 8.0
        for k in range(int((SEA_Z - 34 - CORRIDOR[2]) / 19.0)):
            cz = CORRIDOR[2] + 10 + k * 19.0
            if cz > SEA_Z - 30:
                break
            if near_route(x, cz, 15.0):
                continue
            build_block(m, x, cz, 19.8, 14.0, 0.0, 4 + (k % 3), WALLS[(k + side) % len(WALLS)], 2)
            filled += 1

    # the four places the player can walk into
    enterable(m, 56, 40, 20, 14, 5, "Plaster#CBB894", "west", "the cafe on the square",
              "A4_CAFE", "The cafe on the square, Raml Station",
              [(-6, -4, 1.2, 1.2, 0.95, "Wood#6B4A2E"), (-3, 3, 1.2, 1.2, 0.95, "Wood#6B4A2E"),
               (5, 4, 1.2, 1.2, 0.95, "Wood#6B4A2E"), (7, -2, 6.0, 0.8, 1.05, "Wood#5A3E26")])
    enterable(m, 26, 84, 20, 14, 4, "Plaster#D8CDB4", "south", "the arcade",
              "A5_ARCADE", "The arcade, north side of the square",
              [(-6, 0, 0.8, 6.0, 1.0, "Wood#6B4A2E"), (6, 0, 0.8, 6.0, 1.0, "Wood#6B4A2E")])
    enterable(m, -34, 88, 24, 16, 6, "Plaster#C2B49B", "south", "the hotel",
              "A6_HOTEL", "The hotel lobby, Raml Station",
              [(-8, -3, 5.0, 1.2, 1.05, "Wood#5A3E26"), (6, -3, 4.0, 1.2, 1.05, "Wood#5A3E26"),
               (0, 4, 1.4, 1.4, 0.6, "Concrete#9C968A")])
    enterable(m, 98, -34, 22, 16, 4, "Plaster#B9A98C", "west", "the tram company office",
              "A7_OFFICE", "The tram company office",
              [(-6, 0, 6.0, 1.0, 1.05, "Wood#5A3E26"), (6, 0, 6.0, 1.0, 1.05, "Wood#5A3E26")])

    # lamps: the tram street, the corridor, the square edges
    for x in range(int(X0) + 12, int(X1), 30):
        m.lamp(x, -9.0, 7.0)
        m.point(x, 6.4, -9.0, 13.0, 0.75, (1.0, 0.86, 0.62))
    for z in range(40, int(SEA_Z) - 30, 28):
        m.lamp(-12.0, z, 7.0)
        m.lamp(16.0, z + 14, 7.0)

    for (kx, kz, kyaw) in ((-150, -13, 90), (-96, 12, 88), (-30, 13, 92), (60, -13, 90),
                           (110, 12, 88), (-170, 11, 92), (150, -12, 90)):
        m.car(kx, kz, kyaw, "Plaster#8E9AA2")
        m.car(kx + 7, kz, kyaw, "Plaster#7A5B4A")
    dressing = build_dressing(m)

    for (sx, sz, syaw) in ((-206, -6, 90), (-60, 0, 90), (20, 30, 0), (0, 150, 0), (60, 200, 0)):
        m.spawn(sx, 0.12, sz)

    m.anchor("A1_STREET_WEST", "The tram street, west end, where the chapter opens", -206.0, 0.10, -6.0)
    m.anchor("A5_SAAD_ZAGHLOUL", "Saad Zaghloul, halfway up to the corniche", 2.0, 0.10, 130.0)
    m.anchor("A8_CORNICHE", "The corniche, the sea on the left", 0.0, 0.10, 198.0)

    for (cx, cz) in ((-30, -18), (40, 18), (-6, 70), (12, 120)):
        m.cover(cx, cz)

    m.grid(X0 + 6, X1 - 6, Z0 + 6, SEA_Z - 20, 10.0, 0.1)
    # The street grid goes first. StoryMapBuilder calls MapKit.Grid on the first entry, which empties
    # the waypoint list, and MapKit.GridAdd on every one after it: a floor grid that came first would
    # leave the whole street to be "added" behind it. Ordering by height puts the ground where the
    # clear belongs and keeps the buildings above it.
    m.grids.sort(key=lambda g: g["y"])

    route = ROUTE_PTS
    m.route = [(float(x), 0.12, float(z)) for (x, z) in route]
    # the spawn is its own point, not the first point of the film route: the route opens on the
    # empty square and the player must not open the game looking at it.
    m.player_start = [-162.0, 0.12, 54.0]
    m.player_yaw = 0.0

    # Every hand-placed node has to be somewhere a soldier can stand. The flights are solid boxes and
    # the buildings have walls, so a chain node that lands inside one is a node nothing can reach; they
    # are dropped here and counted out loud rather than left for the AI to find.
    def _blocked(x, y, z, r=0.10):
        for b in m.boxes:
            if not b.get("c"):
                continue
            bb = b["b"]
            if bb[0] - r <= x <= bb[1] + r and bb[2] - r <= y <= bb[3] + r and bb[4] - r <= z <= bb[5] + r:
                return True
        return False
    kept = [w for w in m.waypoints if not _blocked(w["x"], w["y"], w["z"])]
    print("alex_raml: stair nodes %d kept, %d dropped for sitting inside geometry" % (len(kept), len(m.waypoints) - len(kept)))
    m.waypoints = kept

    write(m, OUT)
    print("alex_raml: osm blocks=%d, street-wall blocks=%d (skipped %d), dressing=%d boxes, total=%d, route=%.0f m"
          % (n_blocks, filled, skipped, dressing, len(m.boxes),
             sum(math.dist(m.route[i], m.route[i + 1]) for i in range(len(m.route) - 1))))




# ---------------------------------------------------------------- street dressing
# After the collapse, not before it: barricades where a checkpoint would be, rubble where a facade
# came down, containers used as walls, cars burned where they stopped. Placed by hand, not scattered.

def barricade(m, cx, cz, yaw, w=2.6):
    """A concrete jersey barrier, solid: this one blocks."""
    if near_route(cx, cz, 3.6):
        return
    a = math.radians(yaw)
    place(m, cx, cz, a, 0.0, 0.0, w, 0.62, 0.0, 0.34, "Concrete#A9A395")
    place(m, cx, cz, a, 0.0, 0.0, w - 0.5, 0.44, 0.34, 1.02, "Concrete#9E978A")
    place(m, cx, cz, a, 0.0, 0.0, w - 0.2, 0.30, 1.02, 1.12, "Concrete#B4AE9F", False)


def checkpoint(m, cx, cz, yaw, gap=3.2):
    """Two barricades with a gap a man can walk through, sandbags on one side, a table by the gap."""
    if near_route(cx, cz, 5.0):
        return
    a = math.radians(yaw)
    for s in (-1, 1):
        off = (gap * 0.5 + 1.3) * s
        barricade(m, cx + math.cos(a) * off, cz + math.sin(a) * off, yaw)
    sandbag_wall(m, cx + math.cos(a) * (gap * 0.5 + 3.6), cz + math.sin(a) * (gap * 0.5 + 3.6), yaw + 90, 2.4)
    place(m, cx, cz, a, 0.0, -2.6, 1.6, 0.8, 0.0, 0.95, "Wood#6B4A2E")


def sandbag_wall(m, cx, cz, yaw, length, rows=3):
    a = math.radians(yaw)
    n = max(2, int(length / 0.62))
    for r in range(rows):
        for i in range(n):
            u = -length * 0.5 + (i + 0.5) * (length / n) + (0.31 if r % 2 else 0.0)
            place(m, cx, cz, a, u, 0.0, 0.60, 0.44, r * 0.30, r * 0.30 + 0.30,
                  "Plaster#8E8367" if r % 2 == 0 else "Plaster#7E7358")


def rubble(m, cx, cz, spread=2.6, n=9, seed=0):
    """A pile of broken slab: boxes of different sizes, only the big ones collide."""
    if near_route(cx, cz, spread + 2.0):
        return
    for i in range(n):
        t = (i * 2.399963 + seed) % (2 * math.pi)
        r = spread * (0.25 + 0.75 * ((i * 7 + seed) % 11) / 11.0)
        x = cx + math.cos(t) * r
        z = cz + math.sin(t) * r
        s = 0.5 + 0.5 * ((i * 5 + seed) % 7) / 7.0
        yaw = ((i * 37 + seed * 13) % 90)
        place(m, x, z, math.radians(yaw), 0.0, 0.0, s * 1.7, s * 1.2,
              0.0, 0.18 + 0.30 * s, "Concrete#B7B0A2", collide=(s > 0.85))
        if i % 3 == 0:
            place(m, x, z, math.radians(yaw + 25), 0.0, 0.0, s * 0.9, 0.10,
                  0.18 + 0.30 * s, 0.22 + 0.30 * s, "Metal#6E7378", False)


def burnt_car(m, cx, cz, yaw):
    """A car where it stopped and burned: real footprint, collapsed roofline, no glass left.
    The scorch patch on the paving is what makes it read at distance, not the body."""
    if near_route(cx, cz, 3.4):
        return
    a = math.radians(yaw)
    # the burn mark on the ground: wider than the car, so the silhouette sits on something dark
    place(m, cx, cz, a, 0.0, 0.0, 6.0, 3.2, 0.0, 0.05, "Scorch#1C1917", False)
    # wheels first, so the body sits on them rather than floating
    for u in (-1.50, 1.50):
        for v in (-0.88, 0.88):
            place(m, cx, cz, a, u, v, 0.72, 0.26, 0.0, 0.70, "Dark#100F0E", False)
    # body: 4.4 x 1.80, sill at 0.34, belt line at 1.06
    place(m, cx, cz, a, 0.0, 0.0, 4.40, 1.80, 0.34, 1.06, "Dark#171514")
    # bonnet and boot step down from the belt line
    place(m, cx, cz, a, 1.42, 0.0, 1.50, 1.72, 1.06, 1.14, "Dark#151312", False)
    place(m, cx, cz, a, -1.55, 0.0, 1.28, 1.72, 1.06, 1.16, "Dark#151312", False)
    # burned-out roofline: collapsed, low, and only over the cabin
    place(m, cx, cz, a, -0.15, 0.0, 1.85, 1.60, 1.16, 1.30, "Dark#131110", False)
    # the pillars that are left standing, thin so they read as burnt-out framing
    for u in (-0.95, 0.70):
        for v in (-0.82, 0.82):
            place(m, cx, cz, a, u, v, 0.10, 0.10, 1.06, 1.28, "Dark#0F0E0D", False)


def debris_line(m, x0, z0, x1, z1, n=14):
    """The sweepings along a kerb: flat bits of plaster and paper, nothing to walk around."""
    for i in range(n):
        t = (i + 0.5) / n
        x = x0 + (x1 - x0) * t + ((i * 13) % 5 - 2) * 0.35
        z = z0 + (z1 - z0) * t + ((i * 7) % 5 - 2) * 0.35
        place(m, x, z, math.radians((i * 41) % 180), 0.0, 0.0, 0.7 + (i % 3) * 0.25, 0.5, 0.0, 0.07,
              "Concrete#C4BBA8" if i % 2 else "Wood#6B4A2E", False)


def build_dressing(m):
    """Where it reads as a city after the collapse, not an even scatter."""
    before = len(m.boxes)
    # the two ends of the island platform, where the station is entered
    checkpoint(m, -40.0, -7.0, 90.0)
    checkpoint(m, 40.0, 7.0, 90.0)
    # the square's edges: rubble where facades came down, debris along the kerbs
    for (rx, rz, sd) in ((-64, 44, 3), (-40, -48, 7), (70, 58, 11), (92, -12, 5), (-70, -6, 13)):
        rubble(m, rx, rz, 3.0, 10, sd)
    debris_line(m, -70, -54, -70, 58, 16)
    debris_line(m, 94, -54, 94, 58, 16)
    debris_line(m, -68, -56, 92, -56, 18)
    # two side streets closed off, away from the walk
    checkpoint(m, 118.0, -46.0, 20.0)
    checkpoint(m, -128.0, 44.0, 165.0)
    sandbag_wall(m, 120.0, -52.0, 110, 3.6)
    sandbag_wall(m, -130.0, 50.0, 75, 3.2)
    # containers used as walls, a burnt car where it stopped, more rubble
    for (kx, kz, kyaw) in ((108, -58, 20), (-120, 36, 165), (84, 66, 8)):
        if not near_route(kx, kz, 4.0):
            m.container(kx, kz, kyaw, "Metal#3E5C46", 0.0, 6.0)
    # the one on the camera's side of the island, in the opening shot, clear of the route at z=0
    burnt_car(m, -14.0, -6.8, 172.0)
    for (bx, bz, byaw) in ((-14, 9, 168), (30, 11, 8), (6, 17, 96),
                           (62, -6, 12), (-96, 18, 74), (14, 62, 150), (140, 30, 100)):
        burnt_car(m, bx, bz, byaw)
    for (rx, rz, sd) in ((150, -20, 2), (-150, 10, 9), (40, 110, 6), (-20, 170, 4)):
        rubble(m, rx, rz, 2.6, 8, sd)
    return len(m.boxes) - before


if __name__ == "__main__":
    main()
