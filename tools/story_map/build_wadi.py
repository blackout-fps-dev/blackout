"""WADI AL-RAMAD - chapter two: the desert road and the gun on the ridge.

Six kilometres of open ground in the brief. A phone cannot walk six kilometres of geometry, so the
map is the ambush site itself: the road runs the length of it, the ridge stands over the whole road,
and the convoy comes at the player from the far end. What the map has to teach is the same thing the
brief's six kilometres teach: from the road there is nowhere to hide, and from the ridge the road is
a line you can shoot down.

    python3 tools/story_map/build_wadi.py
"""

import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import Map, write  # noqa: E402

SAND = "Plaster#C9B48B"
SAND_DARK = "Plaster#B4A078"
ROAD = "Asphalt#6E6A64"
TAR = "Asphalt#55524E"
LINE = "Plaster#D8C46A"
ROCK = "Concrete#8E8577"
ROCK_DARK = "Concrete#6E675C"
METAL = "Metal#4A4F52"
RUST = "Plaster#8C5A3A"
LAMP = "Lamp#FFD9A0"
WATER = "Lamp#2A4A50"

ROAD_HALF = 4.5          # 9 m of asphalt
SHOULDER = 2.2
RIDGE_Z = 74.0           # the foot of the ridge, north of the road
RIDGE_TOP = 26.0


def ground(m):
    # the desert floor, one slab, so there is nowhere to fall through
    m.slab(-540, 540, -90, 150, SAND, 0.0, 1.0)
    # the road, its shoulders and the centre line
    m.B(-540, 540, 0.0, 0.12, -ROAD_HALF, ROAD_HALF, ROAD)
    for s in (-1, 1):
        m.B(-540, 540, 0.0, 0.08, s * ROAD_HALF, s * (ROAD_HALF + SHOULDER), SAND_DARK)
    for x in range(-540, 540, 24):
        m.B(x, x + 11, 0.12, 0.14, -0.14, 0.14, LINE, False)
    # wind-blown sand over the asphalt in patches, so the road is not a clean ribbon
    for i, x in enumerate(range(-520, 520, 70)):
        m.B(x, x + 26, 0.12, 0.15, -3.4 + (i % 3), 2.6 + (i % 4), SAND_DARK, False)


def ridge(m, top_z_height=26.4):
    # the ridge: terraces stepping up to a flat top, with the gun on it
    z = RIDGE_Z
    y = 0.0
    steps = 9
    for i in range(steps):
        h = 2.9
        depth = 9.0
        key = ROCK if i % 2 == 0 else ROCK_DARK
        # the wadi cut is a slot through the terraces, so the ones it crosses are built either side
        if z + depth > RIDGE_Z and z < RIDGE_Z + 44.0:
            m.B(-540, 35, 0.0, y + h, z, z + depth, key)
            m.B(45, 540, 0.0, y + h, z, z + depth, key)
        else:
            m.B(-540, 540, 0.0, y + h, z, z + depth, key)
        # a cut face, so the ridge reads as rock and not as a wall of steps
        m.B(-540, 35, y + h - 0.6, y + h, z - 0.8, z, ROCK_DARK, False)
        m.B(45, 540, y + h - 0.6, y + h, z - 0.8, z, ROCK_DARK, False)
        y += h
        z += depth
    top_z = z
    # the top: flat rock, a low parapet of stones along the lip, the gun pit and its shelter
    m.B(-540, 540, y - 0.5, y, top_z - 9, top_z + 26, ROCK)
    for x in range(-520, 520, 7):
        m.B(x, x + 5.2, y, y + 0.85, top_z - 9.4, top_z - 8.2, ROCK_DARK)
    gx, gz = 120.0, top_z - 4.0
    # the gun pit: sandbagged on three sides, the gun on its mount
    m.sandbag_line(gx - 4.5, gx + 4.5, gz - 3.0, 1.2, y)
    m.sandbag_line(gx - 4.5, gx - 3.6, gz - 3.0, 1.2, y)
    m.sandbag_line(gx + 3.6, gx + 4.5, gz - 3.0, 1.2, y)
    m.B(gx - 1.9, gx + 1.9, y, y + 0.85, gz - 1.6, gz + 1.6, METAL)              # the mount
    m.B(gx - 0.35, gx + 0.35, y + 0.85, y + 1.25, gz - 1.9, gz + 2.6, METAL)     # the barrel, laid down the ridge
    m.B(gx - 1.2, gx + 1.2, y + 1.25, y + 2.1, gz + 1.4, gz + 2.2, RUST)         # the breech
    m.B(gx - 2.6, gx - 1.4, y, y + 0.9, gz - 2.6, gz - 1.4, "Wood#6E5B3E")       # ready rounds
    # the shelter behind the pit: four posts and a roof, the shade the crew lives in
    for px in (gx - 3.0, gx + 3.0):
        for pz in (gz + 4.4, gz + 7.6):
            m.B(px - 0.1, px + 0.1, y, y + 2.6, pz - 0.1, pz + 0.1, METAL)
    m.B(gx - 3.6, gx + 3.6, y + 2.6, y + 2.8, gz + 4.0, gz + 8.0, "Metal#7A6A4E")
    m.crate(gx + 2.2, gz + 6.0, 0.9, y)
    m.crate(gx + 0.6, gz + 6.0, 0.9, y)
    m.barrels(gx - 2.6, gz + 6.4, 3, True, y)

    # the way up: a wadi cut that climbs inside the ridge, from the road shoulder to the top.
    # It runs north, so it never crosses the road, and it is a stepped trench: walls on both sides,
    # a floor a man can walk up, open to the sky.
    wx = 40.0
    m.B(wx - 5.0, wx + 5.0, 0.0, 0.3, 58.0, RIDGE_Z, "Plaster#BFA97F")
    # the floor of the cut is a fine staircase, 60 treads of 0.44 m over 44 m: a man can walk it and
    # the character controller's step limit is not asked to do anything it cannot
    n = 60
    for i in range(n):
        z0 = RIDGE_Z + 44.0 * i / n
        z1 = RIDGE_Z + 44.0 * (i + 1) / n
        top = (i + 1) * (top_z_height / n)
        m.B(wx - 5.0, wx + 5.0, top - 0.45, top, z0, z1, "Plaster#C4AE84")
    # the cut walls, in the same rhythm as the terraces, so the slot reads as cut rock
    for i in range(11):
        yy = i * 2.4
        z0 = RIDGE_Z + i * 4.0
        z1 = z0 + 4.0
        m.B(wx - 6.0, wx - 5.0, 0.0, yy + 2.4, z0, z1, ROCK_DARK)
        m.B(wx + 5.0, wx + 6.0, 0.0, yy + 2.4, z0, z1, ROCK_DARK)

    return y, top_z, gx, gz, wx


def road_detail(m):
    # the culvert where the wadi crosses under the road: a headwall each side and a dark mouth
    for s in (-1, 1):
        m.B(112, 128, 0.0, 2.6, s * (ROAD_HALF + SHOULDER), s * (ROAD_HALF + SHOULDER + 0.8), ROCK)
        m.B(114, 126, 0.0, 1.7, s * (ROAD_HALF + SHOULDER + 0.8), s * (ROAD_HALF + SHOULDER + 1.0), "Dark#141210", False)
    m.B(112, 128, 2.6, 3.0, -ROAD_HALF - SHOULDER - 1.0, ROAD_HALF + SHOULDER + 1.0, ROCK_DARK, False)

    # the light poles the brief asks for: one every three hundred metres, so four on this map
    for x in (-420, -120, 180, 480):
        m.B(x - 0.16, x + 0.16, 0.0, 9.0, -ROAD_HALF - 3.0, -ROAD_HALF - 2.7, METAL)
        m.B(x - 0.9, x + 0.9, 9.0, 9.2, -ROAD_HALF - 3.4, -ROAD_HALF - 2.6, METAL, False)
        m.B(x - 0.7, x + 0.7, 8.8, 9.0, -ROAD_HALF - 3.3, -ROAD_HALF - 2.7, LAMP, False)
        m.lamps.append({"x": x, "z": -ROAD_HALF - 3.0, "h": 9.0})
        m.point(x, 8.6, -ROAD_HALF - 3.0, 26, 0.75, (1.0, 0.85, 0.6))

    # cover on the road: rocks, a burned truck, a bus shelter, drums
    rocks = [(-300, -14), (-250, 16), (-180, -18), (-120, 12), (-60, -20), (20, 14), (60, -16),
             (200, -15), (260, 18), (330, -12), (400, 20), (460, -16)]
    for i, (x, z) in enumerate(rocks):
        s = 2.0 + (i % 3) * 0.9
        m.B(x - s, x + s, 0.0, 1.1 + (i % 4) * 0.5, z - s * 0.8, z + s * 0.8, ROCK if i % 2 else ROCK_DARK)
        m.B(x - s * 0.7, x + s * 0.7, 1.1 + (i % 4) * 0.5, 1.9 + (i % 4) * 0.5, z - s * 0.5, z + s * 0.5, ROCK, False)
        m.cover(x + s + 1.0, z)
        m.cover(x - s - 1.0, z)

    # a truck burned out on the shoulder, the shape of the last convoy that came this way
    m.B(74, 82, 0.0, 2.2, -8.6, -5.8, "Plaster#4A3A30")
    m.B(74.4, 79, 2.2, 3.0, -8.4, -6.0, "Plaster#3A2C24", False)
    for wx in (75.0, 81.0):
        m.B(wx - 0.45, wx + 0.45, 0.0, 1.0, -9.0, -8.6, "Dark#141210")
    m.cover(70.0, -7.2)
    m.cover(86.0, -7.2)

    # a bus shelter, the only shade on the road
    m.B(-40, -33, 0.0, 2.4, 9.6, 9.8, "Plaster#B8A98C")
    m.B(-40.4, -32.6, 2.4, 2.7, 8.6, 10.2, "Metal#7A6A4E")
    m.B(-40.0, -39.8, 0.0, 2.4, 8.8, 9.6, "Plaster#B8A98C")
    m.B(-33.2, -33.0, 0.0, 2.4, 8.8, 9.6, "Plaster#B8A98C")
    m.B(-39.4, -33.6, 0.45, 0.55, 9.0, 9.6, "Wood#6E5B3E")
    m.cover(-36.5, 8.0)

    # drums and a fuel point where the convoy would stop
    m.barrels(150, -9.0, 4)
    m.barrels(152, -9.0, 3)
    m.cover(150, -6.6)

    # a low stone wall marking the edge of the wadi, and a warning board before the culvert
    for x in range(-520, 520, 11):
        if 105 < x < 135:
            continue
        m.B(x, x + 9.0, 0.0, 0.55, ROAD_HALF + SHOULDER + 0.2, ROAD_HALF + SHOULDER + 0.6, ROCK_DARK, False)
    m.B(96, 104, 0.0, 2.2, -ROAD_HALF - 3.2, -ROAD_HALF - 3.0, "Plaster#D8C46A")
    m.B(96.4, 103.6, 0.4, 1.8, -ROAD_HALF - 3.25, -ROAD_HALF - 3.1, "Dark#141210", False)


def route(m, ridge_top, gx, gz, wx):
    """The walk the capture pass films: the road first, so the ridge is what the player looks up at,
    then up the wadi to the gun, and the last stretch is the road seen from the top of the ridge."""
    e = 0.05
    pts = [
        (-150.0, 0.1, -1.0), (-120.0, 0.1, -1.0), (-90.0, 0.1, -1.5), (-60.0, 0.1, -1.0),
        (-30.0, 0.1, 1.5), (-10.0, 0.1, 2.0), (10.0, 0.1, 1.0), (40.0, 0.1, 2.5),
        (70.0, 0.1, 3.0), (95.0, 0.1, 2.0), (112.0, 0.1, 1.0), (124.0, 0.1, 0.0),
        (140.0, 0.1, 3.0), (150.0, 0.1, 8.0), (140.0, 0.1, 14.0), (110.0, 0.1, 16.0),
        (80.0, 0.1, 20.0), (55.0, 0.1, 30.0), (41.0, 0.1, 52.0), (41.0, 0.4, 60.0),
    ]
    # up the wadi cut: the treads, walked one by one
    for i in range(0, 60, 3):
        zz = RIDGE_Z + 44.0 * (i + 0.5) / 60.0
        pts.append((wx, (i + 1) * 26.4 / 60.0 + 0.04, zz))
    pts.append((wx, 26.45, RIDGE_Z + 45.5))
    pts += [
        (wx + 2.0, ridge_top + 0.05, RIDGE_Z + 46.0), (wx + 6.0, ridge_top + 0.05, RIDGE_Z + 34.0),
        (60.0, ridge_top + 0.05, RIDGE_Z + 22.0), (90.0, ridge_top + 0.05, RIDGE_Z + 16.0),
        (gx - 6.0, ridge_top + 0.05, RIDGE_Z + 12.0), (gx, ridge_top + 0.05, RIDGE_Z + 9.0),
        (gx + 6.0, ridge_top + 0.05, RIDGE_Z + 12.0), (150.0, ridge_top + 0.05, RIDGE_Z + 16.0),
        (180.0, ridge_top + 0.05, RIDGE_Z + 20.0),
    ]
    m.route = pts


if __name__ == "__main__":
    m = Map("wadi_al_ramad", "WADI AL-RAMAD")
    m.player_start = [-150.0, 0.1, -1.0]
    m.player_yaw = 90.0
    m.walkable = [0.0, 12.0, 20.0, 1100.0, 70.0, 260.0]
    ground(m)
    top, top_z, gx, gz, wx = ridge(m)
    road_detail(m)
    route(m, top, gx, gz, wx)

    m.anchor("A1_ROAD_WEST", "The road, west end: the convoy comes from here", -150.0, 0.1, -1.0)
    m.anchor("A2_CULVERT", "The culvert under the road", 120.0, 0.1, 0.0)
    m.anchor("A3_RIDGE_GUN", "The gun on the ridge", gx + 2.6, top + 0.1, gz - 3.6)
    m.anchor("A4_WADI_PATH", "The wadi cut up to the ridge", wx, 0.1, 62.0)
    m.anchor("A5_OVERWATCH", "The ridge lip, the road below", 180.0, top + 0.1, RIDGE_Z + 20.0)

    m.spawn(-140.0, 0.1, -1.0)
    m.spawn(-60.0, 0.1, 2.0)
    m.spawn(60.0, 0.1, -2.0)
    m.spawn(200.0, 0.1, 2.0)
    m.spawn_in(gx + 2.0, top + 0.1, gz + 5.0)

    m.grid(-160, 220, -12, 12, 8.0, 0.1)
    m.grid(-120, 220, RIDGE_Z + 10, RIDGE_Z + 24, 6.0, top + 0.1)

    m.rect(-540, 540, -ROAD_HALF, ROAD_HALF, 1, "the road")
    m.rect(-540, 540, RIDGE_Z, RIDGE_Z + 81, 0, "the ridge")
    m.rect(gx - 5, gx + 5, gz - 3, gz + 8, 5, "the gun pit")
    m.rect(wx - 6, wx + 6, 4, RIDGE_Z + 6, 3, "the wadi cut")
    m.rect(112, 128, -9, 9, 3, "the culvert")

    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..",
                       "Assets", "Resources", "Story", "wadi_al_ramad.json")
    write(m, os.path.normpath(out))
