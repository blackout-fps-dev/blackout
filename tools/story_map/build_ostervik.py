"""OSTERVIK UNDERGROUND - chapter one of THE NORTHERN FRONTIER.

Three levels beneath the station: a ticket hall, the platform hall with one flooded
platform, and the service level with the signal room at the end of it. The geometry is
written out as data (Assets/Resources/Story/ostervik_underground.json) so that the
Unity builder and the preview renderer read the same map.

    python3 tools/story_map/build_ostervik.py

Levels, in metres:
    street        y = 0        the entrance pavilion and the stairs down
    ticket hall   y = -6.5     ceiling -10.5
    platform hall y = -13.0    ceiling -18.0
    service level y = -19.5    ceiling -22.5
"""

import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import Map, write  # noqa: E402

# ---------------------------------------------------------------- levels
L0, L1, L2, L3 = 0.0, -6.5, -13.0, -19.5
C1, C2, C3 = -2.9, -9.4, -15.9   # each one 3.6 m above its own floor
T = 0.5                    # slab thickness

# palette: cool tile below ground, bare concrete in the service level
TILE_WALL = "TileWall#E4DCC4"
TILE_FLOOR = "TileFloor#CFC7B4"
TILE_DARK = "TileWall#8E8B7E"
CONC = "Concrete#9C9A94"
CONC2 = "Concrete2#A8A49A"
CONC_DARK = "Concrete#6E6C66"
STEEL = "Metal#4A4F52"
STEEL_DARK = "Metal#2E3336"
GLASS = "Glass#1A2228"
LAMP_WARM = "Lamp#FFE8BE"
LAMP_COLD = "Lamp#DCEBFF"
LAMP_RED = "Lamp#FF4A3C"
WATER = "Lamp#16333F"
SIGN_BLUE = "Plaster#1F5FA8"
SIGN_GREEN = "Plaster#2E8B57"
SIGN_YELLOW = "Plaster#E0A800"


def slab_ring(m, x0, x1, z0, z1, top, thick, key, hole=None):
    """A floor or ceiling slab with one rectangular hole in it, built as four pieces."""
    if hole is None:
        m.B(x0, x1, top - thick, top, z0, z1, key)
        return
    hx0, hx1, hz0, hz1 = hole
    if hz0 > z0:
        m.B(x0, x1, top - thick, top, z0, hz0, key)
    if hz1 < z1:
        m.B(x0, x1, top - thick, top, hz1, z1, key)
    if hx0 > x0:
        m.B(x0, hx0, top - thick, top, hz0, hz1, key)
    if hx1 < x1:
        m.B(hx1, x1, top - thick, top, hz0, hz1, key)


def stairs_x(m, x0, x1, z0, z1, y0, y1, n=16, key=CONC2):
    """Stairs that climb along x instead of z."""
    dx = (x1 - x0) / n
    dy = (y1 - y0) / n
    for i in range(n):
        m.B(x0 + dx * i, x0 + dx * (i + 1), y0, y0 + dy * (i + 1), z0, z1, key)


# ================================================================ level 0: street
def street(m):
    m.floor_at(0, L0, "Street")

    # the plaza outside the station, and the kerb of the street it sits on
    m.slab(-26, 26, 34, 62, CONC2, L0, 0.6)
    m.B(-26, 26, L0 - 0.6, L0 - 0.1, 62, 63, "Concrete#B9B3A6")
    m.B(-26, -25.6, L0, L0 + 1.1, 34, 62, "Concrete#B9B3A6")
    m.B(25.6, 26, L0, L0 + 1.1, 34, 62, "Concrete#B9B3A6")

    # the entrance pavilion: a glass box over the stair mouth
    m.B(-11, -10.6, L0, L0 + 3.8, 32, 44, CONC)
    m.B(10.6, 11, L0, L0 + 3.8, 32, 44, CONC)
    # the door is on the plaza side: the player walks in off the plaza, not round the back
    m.B(-11, -6.5, L0, L0 + 3.8, 43.6, 44, CONC)
    m.B(6.5, 11, L0, L0 + 3.8, 43.6, 44, CONC)
    m.B(-6.5, 6.5, L0 + 3.0, L0 + 3.8, 43.6, 44, CONC)
    m.B(-11, -6.5, L0, L0 + 3.8, 32, 32.4, CONC)
    m.B(6.5, 11, L0, L0 + 3.8, 32, 32.4, CONC)
    m.B(-6.5, 6.5, L0 + 3.2, L0 + 3.8, 32, 32.4, CONC)
    # glazing, and the roof with its skylight band
    m.B(-10.6, -10.5, L0 + 0.3, L0 + 3.4, 33, 43.5, GLASS, False)
    m.B(10.5, 10.6, L0 + 0.3, L0 + 3.4, 33, 43.5, GLASS, False)
    m.B(-10.5, -6.6, L0 + 0.3, L0 + 3.4, 43.4, 43.5, GLASS, False)
    m.B(6.6, 10.5, L0 + 0.3, L0 + 3.4, 43.4, 43.5, GLASS, False)
    m.B(-11.4, 11.4, L0 + 3.8, L0 + 4.3, 31.6, 44.4, "Concrete#B4AFA4")
    m.B(-6, 6, L0 + 4.3, L0 + 4.5, 34, 42, GLASS, False)
    # the name board over the door
    m.B(-5.5, 5.5, L0 + 3.05, L0 + 3.6, 43.66, 43.72, SIGN_BLUE, False)
    m.B(-5.2, 5.2, L0 + 3.12, L0 + 3.5, 43.73, 43.76, LAMP_COLD, False)

    # the stair shaft: walls on both sides, open to the sky above the mouth
    m.B(-6.5, -6.1, L1, L0, 18, 32.4, TILE_DARK)
    m.B(6.1, 6.5, L1, L0, 18, 32.4, TILE_DARK)
    # 22 steps down, from the pavilion floor to the hall floor
    m.stairs(-6.1, 6.1, 18.4, 32.0, L1, L0, 22, CONC2)
    # handrails
    for sx in (-5.9, 5.9):
        m.B(sx - 0.06, sx + 0.06, L0 + 0.9, L0 + 1.0, 19, 31.6, STEEL, False)
        for z in range(19, 32, 3):
            m.B(sx - 0.05, sx + 0.05, L1 + 0.6, L0 + 1.0, z, z + 0.1, STEEL, False)

    # street furniture on the plaza: barriers, a kiosk, two lamps, a parked car
    m.barrier(-20, -14, 40, 40.6)
    m.barrier(14, 20, 40, 40.6)
    m.B(16, 21, L0, L0 + 2.6, 48, 52, "Plaster#3E4A52")
    m.B(15.8, 21.2, L0 + 2.6, L0 + 2.9, 47.8, 52.2, "Concrete#B4AFA4", False)
    m.B(16.2, 20.8, L0 + 1.1, L0 + 2.1, 47.9, 48.0, LAMP_WARM, False)
    m.lamp(-22, 44, 7.5)
    m.lamp(22, 58, 7.5)
    m.car(-18, 56, 90, "Plaster#4A5560")
    m.shrub(-23, 36)
    m.shrub(23, 36)

    m.rect(-26, 26, 34, 62, 5, "plaza")
    m.rect(-11, 11, 32, 44, 2, "entrance")
    m.rect(-6.5, 6.5, 18, 32, 3, "stairs down")
    m.anchor("A1_ENTRANCE", "Station entrance, Ostervik", 0, L0, 44)


# ================================================================ level 1: ticket hall
def ticket_hall(m):
    m.floor_at(1, L1, "Ticket hall")

    # floor, with the escalator void cut out of it
    slab_ring(m, -26, 26, -12, 30, L1, T, TILE_FLOOR, hole=(-8, 8, -12, 2))
    m.B(-26, 26, L1, L1 + 0.02, -12, 30, TILE_FLOOR, False)
    # ceiling over the hall, open over the escalator
    # the ceiling, with the escalator void and the stairwell cut out of it
    m.B(-26, -8, C1, C1 + T, -12, 30, CONC_DARK)
    m.B(8, 26, C1, C1 + T, -12, 30, CONC_DARK)
    m.B(-8, 8, C1, C1 + T, 2, 18, CONC_DARK)
    m.B(-8, -6.5, C1, C1 + T, 18, 30, CONC_DARK)
    m.B(6.5, 8, C1, C1 + T, 18, 30, CONC_DARK)

    # walls
    m.B(-26, -25.6, L1, C1, -12, 30, TILE_WALL)
    m.B(25.6, 26, L1, C1, -12, 30, TILE_WALL)
    m.B(-26, 26, L1, C1, 29.6, 30, TILE_WALL)
    m.B(-26, -6.1, L1, C1, 29.6, 30, TILE_WALL)
    m.B(6.1, 26, L1, C1, 29.6, 30, TILE_WALL)
    m.B(-26, -8, L1, C1, -12, -11.6, TILE_WALL)
    m.B(8, 26, L1, C1, -12, -11.6, TILE_WALL)
    # a dark skirting band, so the wall reads as tiled and not painted
    m.B(-25.98, 25.98, L1, L1 + 0.9, 29.5, 29.6, TILE_DARK, False)

    # pillars in two rows
    for px in (-18, -10, 10, 18):
        for pz in (0, 10, 20):
            if abs(px) < 9 and -12 <= pz <= 2:
                continue
            m.B(px - 0.5, px + 0.5, L1, C1, pz - 0.5, pz + 0.5, CONC)
            m.B(px - 0.6, px + 0.6, L1, L1 + 0.3, pz - 0.6, pz + 0.6, CONC_DARK, False)

    # ticket barrier line across z = 8, with a wide gap at the escalator and two at the sides
    for x0, x1 in ((-24, -14), (-12, -4), (4, 12), (14, 24)):
        m.B(x0, x1, L1, L1 + 1.1, 7.8, 8.4, STEEL)
        m.B(x0, x1, L1 + 1.1, L1 + 1.2, 7.75, 8.45, STEEL_DARK, False)
    for x in (-14, -12, -4, 4, 12, 14):
        m.B(x - 0.12, x + 0.12, L1, L1 + 1.35, 7.75, 8.45, STEEL_DARK)

    # ticket machines against the south wall, a kiosk in the middle, benches
    for i in range(5):
        m.B(-22 + i * 1.5, -20.9 + i * 1.5, L1, L1 + 1.9, 28.2, 29.4, "Plaster#0F5E8C")
        m.B(-21.9 + i * 1.5, -21.0 + i * 1.5, L1 + 1.1, L1 + 1.8, 28.1, 28.2, LAMP_COLD, False)
    m.B(-16.6, -10.6, L1, L1 + 1.15, 16, 19.4, "Plaster#1E6F8C")
    m.B(-16.8, -10.4, L1 + 1.15, L1 + 1.25, 15.8, 19.6, "Plaster#E9E0C6", False)
    m.B(-16.3, -10.9, L1 + 1.25, L1 + 2.9, 16.1, 16.3, GLASS, False)
    m.B(-16.4, -10.8, L1 + 2.9, L1 + 3.1, 15.9, 19.5, SIGN_BLUE, False)
    for bx in (-20, 20):
        m.B(bx - 2.2, bx + 2.2, L1 + 0.45, L1 + 0.55, 13.4, 14.6, "Wood#6E5B3E")
        m.B(bx - 2.2, bx + 2.2, L1, L1 + 0.45, 13.5, 13.7, STEEL)
        m.B(bx - 2.2, bx + 2.2, L1, L1 + 0.45, 14.3, 14.5, STEEL)
    # a row of lockers and a bin pair, for cover off the main line
    m.B(20, 24.6, L1, L1 + 1.9, 2, 3.4, "Metal#5C6660")
    m.B(-24.6, -20, L1, L1 + 1.9, 2, 3.4, "Metal#5C6660")

    # the escalator shaft: two inclined runs and a landing between them
    # upper run: z 2 -> -4, y L1 -> -9.75 ; lower run: z -4 -> -11, y -9.75 -> L2
    escalator_run(m, 0.0, L1, 2.0, -9.75, -4.0)
    escalator_run(m, 0.0, -9.75, -4.0, L2, -14.0)
    m.B(-8, 8, -9.75 - 0.4, -9.75, -4.6, -3.4, CONC2)          # landing
    # shaft walls, sloping with the runs, and the balustrades
    for sx in (-8, 8):
        m.B(sx - 0.4, sx, L1, C1, 2, -4, TILE_WALL)
        m.B(sx - 0.4, sx, L2, C1, -4, -14, TILE_WALL)
    m.B(-8, 8, L2, C1, 2, -14, CONC_DARK, False)
    for sx in (-3.4, -0.4, 0.4, 3.4):
        pass
    m.B(-7.6, -7.2, L1 + 1.0, L1 + 1.9, 1, -3.6, "Glass#2A3A44", False)
    m.B(7.2, 7.6, L1 + 1.0, L1 + 1.9, 1, -3.6, "Glass#2A3A44", False)

    # signage and lights
    m.B(-1.8, 1.8, C1 - 0.12, C1 - 0.02, 24, 24.2, LAMP_WARM, False)
    m.B(-2.6, 2.6, C1 - 0.2, C1 - 0.05, 12, 14, LAMP_COLD, False)
    m.B(-6.5, -3.5, C1 - 0.9, C1 - 0.3, 6, 6.1, SIGN_GREEN, False)
    m.B(3.5, 6.5, C1 - 0.9, C1 - 0.3, 6, 6.1, SIGN_YELLOW, False)
    for x in (-18, -10, 10, 18):
        m.point(x, C1 + 0.4, 12, 13, 0.9, (1.0, 0.92, 0.78))
    m.point(0, C1 + 0.4, 22, 14, 0.85, (1.0, 0.92, 0.78))
    m.point(0, C1 + 0.4, 4, 12, 0.8, (0.86, 0.93, 1.0))

    m.rect(-26, 26, -12, 30, 2, "ticket hall")
    m.rect(-8, 8, -12, 2, 3, "escalator")
    m.anchor("A2_TICKET_HALL", "Ticket hall, the barrier line", 0, L1, 12)
    m.spawn(-20, L1 + 0.1, 20)
    m.spawn(20, L1 + 0.1, 20)
    m.spawn_in(0, L1 + 0.1, 24)
    m.grid(-24, 24, -10, 28, 6.0, L1 + 0.1)


def escalator_run(m, x_center, y0, z0, y1, z1, width=6.8):
    """One inclined run of the escalator: the belt, the balustrades and the truss under it."""
    n = 14
    dz = (z1 - z0) / n
    dy = (y1 - y0) / n
    for i in range(n):
        za, zb = z0 + dz * i, z0 + dz * (i + 1)
        ya = y0 + dy * i
        yb = y0 + dy * (i + 1)
        m.B(x_center - width * 0.5, x_center + width * 0.5, min(ya, yb) - 0.45, max(ya, yb), min(za, zb), max(za, zb), CONC2)
        m.B(x_center - width * 0.5 - 0.12, x_center - width * 0.5, max(ya, yb), max(ya, yb) + 1.0, min(za, zb), max(za, zb), "Glass#2A3A44", False)
        m.B(x_center + width * 0.5, x_center + width * 0.5 + 0.12, max(ya, yb), max(ya, yb) + 1.0, min(za, zb), max(za, zb), "Glass#2A3A44", False)
    # the treads, so the belt reads as steps from above
    for i in range(n):
        za = z0 + dz * i
        ya = y0 + dy * i
        m.B(x_center - width * 0.5, x_center + width * 0.5, ya, ya + 0.06, za, za + abs(dz) * 0.5, STEEL_DARK, False)


# ================================================================ level 2: platform hall
def platform_hall(m):
    m.floor_at(2, L2, "Platforms")

    # platform A (south), the track trench, platform B (north), the second trench
    m.B(-44, 22, L2 - T, L2, -20, -12, TILE_FLOOR)                 # platform A, dry
    m.B(22, 44, L2 - T, L2, -14, -12, TILE_FLOOR)                  # catwalk beside the flood
    m.B(22, 44, -14.2 - T, -14.2, -20, -14, "TileFloor#9A9484")    # the sunken, flooded half
    m.B(22, 44, -13.45, -13.4, -20, -14, WATER, False)             # the water itself
    m.B(-38, 44, -14.4 - T, -14.4, -26, -20, CONC_DARK)            # track 1 trench
    m.B(-38, 44, L2 - T, L2, -34, -26, TILE_FLOOR)                 # platform B
    m.B(-44, 44, -14.4 - T, -14.4, -40, -34, CONC_DARK)            # track 2 trench
    m.B(-44, 44, -14.4, -13.6, -46, -40, CONC_DARK)                # cable wall behind track 2

    # ceilings over the hall, and the wall over each trench mouth so the tunnel reads closed
    slab_ring(m, -44, 44, -46, -12, C2, T, CONC_DARK, hole=None)
    for z0, z1 in ((-26, -20), (-40, -34)):
        m.B(-44, 44, C2 - 0.3, C2, z0, z1, "Dark#1A1C1E", False)

    # walls
    m.B(-44, -43.6, L2, C2, -46, -12, TILE_WALL)
    m.B(43.6, 44, L2, C2, -46, -12, TILE_WALL)
    m.B(-44, 44, L2, C2, -46, -45.6, TILE_WALL)
    # the south wall, with the escalator mouth at x +-8
    m.B(-44, -8, L2, C2, -12, -11.6, TILE_WALL)
    m.B(8, 44, L2, C2, -12, -11.6, TILE_WALL)
    m.B(-8, 8, L2 + 3.2, C2, -12, -11.6, TILE_WALL)

    # rails, sleepers and the conductor rail in both trenches
    for zc in (-23.0, -37.0):
        for x in range(-44, 44, 3):
            m.B(x, x + 2.4, -14.35, -14.2, zc - 1.2, zc + 1.2, "Wood#4A3E2E", False)
        for off in (-0.72, 0.72):
            m.B(-44, 44, -14.22, -14.08, zc + off - 0.06, zc + off + 0.06, "Metal#8A8F92", False)
        m.B(-44, 44, -14.3, -14.22, zc + 1.05, zc + 1.15, "Metal#6E5B3E", False)

    # columns down the island between the platforms is the trench, so the columns stand on the platforms
    for x in range(-40, 44, 8):
        for zc in (-17.5, -29.5):
            m.B(x - 0.45, x + 0.45, L2, C2, zc - 0.45, zc + 0.45, CONC)
            m.B(x - 0.55, x + 0.55, L2, L2 + 0.25, zc - 0.55, zc + 0.55, CONC_DARK, False)

    # the platform edge lips, and the yellow line
    for z in (-20, -26, -34):
        m.B(-44, 44, L2, L2 + 0.12, z - 0.3, z + 0.3, "Concrete#C8C2B4", False)
        m.B(-44, 44, L2 + 0.001, L2 + 0.004, z - 1.1, z - 0.75, "Plaster#D8B24A", False)
    # the catwalk's rail over the water
    m.B(22, 44, L2 + 0.95, L2 + 1.05, -14.1, -14.0, STEEL, False)
    for x in range(22, 45, 3):
        m.B(x - 0.05, x + 0.05, L2, L2 + 1.05, -14.1, -14.0, STEEL, False)

    # furniture: benches, a kiosk, luggage, a maintenance trolley, bins
    for x in (-30, -18, -6, 6, 18):
        m.B(x - 1.9, x + 1.9, L2 + 0.42, L2 + 0.5, -16.2, -15.4, "Wood#6E5B3E")
        m.B(x - 1.9, x + 1.9, L2, L2 + 0.42, -16.1, -15.9, STEEL)
    m.B(-4, 4, L2, L2 + 2.6, -33.4, -31.4, "Plaster#3E4A52")
    m.B(-4.2, 4.2, L2 + 2.6, L2 + 2.9, -33.6, -31.2, "Concrete#B4AFA4", False)
    m.B(-3.4, 3.4, L2 + 1.1, L2 + 2.0, -31.5, -31.4, LAMP_WARM, False)
    m.crate(-36, -31.5, 0.9, L2)
    m.crate(-34.2, -31.5, 0.9, L2)
    m.B(26, 28.4, L2, L2 + 1.5, -31.8, -30.2, "Metal#5C6660")      # trolley
    m.B(26.2, 28.2, L2 + 1.5, L2 + 1.6, -31.7, -30.3, STEEL_DARK, False)

    # signs hanging over each platform and a strip of light along the ceiling
    for x in (-28, -8, 12, 30):
        m.B(x - 2.4, x + 2.4, C2 - 1.0, C2 - 0.35, -18.6, -18.5, SIGN_BLUE, False)
        m.B(x - 2.4, x + 2.4, C2 - 1.0, C2 - 0.35, -28.5, -28.4, SIGN_GREEN, False)
    for x in range(-40, 44, 10):
        m.B(x, x + 5.5, C2 - 0.14, C2 - 0.04, -19.4, -19.1, LAMP_COLD, False)
        m.B(x, x + 5.5, C2 - 0.14, C2 - 0.04, -28.9, -28.6, LAMP_COLD, False)
        m.point(x + 2.7, C2 + 0.5, -19.2, 13, 0.8, (0.85, 0.92, 1.0))
        m.point(x + 2.7, C2 + 0.5, -28.7, 12, 0.7, (0.85, 0.92, 1.0))
    # emergency lighting over the flood, red and sparse
    m.B(30, 31.2, C2 - 0.3, C2 - 0.14, -17, -16.8, LAMP_RED, False)
    m.B(40, 41.2, C2 - 0.3, C2 - 0.14, -17, -16.8, LAMP_RED, False)
    m.point(30.5, C2 + 0.4, -16.9, 10, 0.55, (1.0, 0.28, 0.2))
    m.point(40.5, C2 + 0.4, -16.9, 10, 0.45, (1.0, 0.28, 0.2))

    # the stair shaft down to the service level, at the west end of platform B
    m.B(-44, -43.6, L3, C2, -34, -20, TILE_WALL)                  # the wall behind it
    m.B(-38.4, -38, L3, L2, -34, -20, TILE_WALL)                  # the wall in front of it
    m.stairs(-43.6, -38.4, -30.0, -20.4, L3, L2, 20, CONC2)
    m.B(-44, -38, L3 - T, L3, -34, -30, CONC2)                    # landing at the bottom
    m.B(-38.4, -38, L2, L2 + 1.05, -30, -20.4, STEEL, False)       # handrail
    m.point(-41, C2 + 1.0, -25, 9, 0.7, (0.9, 0.9, 0.85))

    m.rect(-44, 44, -20, -12, 2, "platform south")
    m.rect(-44, 44, -26, -20, 4, "track 1")
    m.rect(-38, 44, -34, -26, 2, "platform north")
    m.rect(-44, 44, -40, -34, 4, "track 2")
    m.rect(22, 44, -20, -14, 9, "flooded platform")
    m.rect(-44, -38, -34, -20, 3, "stair to services")
    m.anchor("A3_PLATFORM", "Platform, Ostervik station", -6, L2, -16)
    m.anchor("A4_FLOOD", "The flooded platform", 34, L2, -13)
    m.spawn(-34, L2 + 0.1, -16)
    m.spawn(10, L2 + 0.1, -16)
    m.spawn(-20, L2 + 0.1, -30)
    m.spawn_in(-4, L2 + 0.1, -31)
    m.grid(-42, 20, -19, -13, 5.0, L2 + 0.1)
    m.grid(-36, 42, -33, -27, 5.0, L2 + 0.1)
    m.grid(23, 43, -13.5, -12.5, 4.0, L2 + 0.1)


# ================================================================ level 3: service level
def service_level(m):
    m.floor_at(3, L3, "Services")

    # the corridor, and the two rooms off it
    m.B(-44, 30, L3 - T, L3, -40, -24, CONC2)
    m.B(-44, 30, C3, C3 + T, -40, -34, CONC_DARK)
    m.B(-38, 30, C3, C3 + T, -34, -20, CONC_DARK)
    m.B(-44, 30, L3, C3, -40.4, -40, CONC_DARK)
    m.B(-44, 30, L3, C3, -24, -23.6, CONC_DARK)
    m.B(-44, -43.6, L3, C3, -40, -24, CONC_DARK)
    m.B(29.6, 30, L3, C3, -40, -24, CONC_DARK)
    # a wall across the corridor mouth at the stair foot, with a fire door opening
    m.B(-44, -43.6, L3, C3, -34, -24, CONC_DARK)

    # ---- signal room: the end of the chapter
    m.B(14, 14.4, L3, C3, -34, -24, CONC)
    m.B(29.6, 30, L3, C3, -34, -24, CONC)
    m.B(14, 30, L3, C3, -24.4, -24, CONC)
    # the south wall of the room, with the steel door at x 20..22.4
    m.B(14, 20, L3, C3, -34, -33.6, CONC)
    m.B(22.4, 30, L3, C3, -34, -33.6, CONC)
    m.B(20, 22.4, L3 + 2.6, L3 + 3.2, -34, -33.6, CONC)
    m.door(20, -33.8, 0.0, 2.4, 2.6, -92.0, L3)
    # the console, the relay cabinets, the signal board
    m.B(15, 24, L3, L3 + 0.95, -30.6, -28.6, "Metal#3E4346")
    m.B(15, 24, L3 + 0.95, L3 + 1.05, -30.7, -28.5, STEEL_DARK, False)
    for i in range(5):
        m.B(15.4 + i * 1.7, 16.7 + i * 1.7, L3 + 1.05, L3 + 1.75, -30.4, -30.35, "Lamp#7FD6FF", False)
    m.B(15, 24, L3 + 2.2, L3 + 3.4, -24.6, -24.5, SIGN_BLUE, False)
    for i in range(4):
        m.B(25.4, 27.6, L3, L3 + 2.1, -25.2 + i * 1.1, -24.4 + i * 1.1, "Metal#5C6660")
    m.point(19, C3 - 0.4, -28, 11, 0.75, (0.6, 0.85, 1.0))
    m.point(26, C3 - 0.4, -31, 9, 0.6, (1.0, 0.32, 0.24))
    m.B(21.6, 22.4, C3 - 0.3, C3 - 0.12, -31.2, -30.8, LAMP_RED, False)

    # ---- transformer room
    m.B(-30, -29.6, L3, C3, -34, -24, CONC)
    m.B(-16.4, -16, L3, C3, -34, -24, CONC)
    m.B(-30, -16, L3, C3, -24.4, -24, CONC)
    m.B(-30, -26, L3, C3, -34, -33.6, CONC)
    m.B(-20, -16, L3, C3, -34, -33.6, CONC)
    m.B(-26, -20, L3 + 2.6, L3 + 3.2, -34, -33.6, CONC)
    for i in range(3):
        m.B(-28.6 + i * 3.6, -26.2 + i * 3.6, L3, L3 + 2.3, -32, -29.4, "Metal#4E5A4A")
        m.B(-28.4 + i * 3.6, -26.4 + i * 3.6, L3 + 2.3, L3 + 2.4, -31.8, -29.6, STEEL_DARK, False)
    m.point(-23, C3 - 0.4, -29, 10, 0.55, (0.9, 0.95, 0.8))
    m.B(-22.4, -21.6, C3 - 0.3, C3 - 0.12, -30.4, -30.0, LAMP_WARM, False)

    # ---- corridor services: pipes, trays, a sump, a trolley
    for z in (-39.2, -38.6, -38.0):
        m.B(-44, 30, C3 - 0.55, C3 - 0.3, z - 0.14, z + 0.14, "Metal#7A6A4E", False)
    m.B(-44, 30, C3 - 0.9, C3 - 0.75, -25.2, -24.9, "Metal#3E4346", False)
    m.B(24, 29.4, -19.9, -19.4, -39.6, -35.4, WATER, False)        # sump water
    m.B(24, 29.4, L3 - 0.6, L3, -39.6, -35.4, CONC_DARK)
    m.B(6, 8.6, L3, L3 + 1.3, -39.4, -38.2, "Metal#5C6660")
    m.crate(-12, -38.9, 0.8, L3)
    m.crate(-14, -38.9, 0.8, L3)
    for x in (-36, -20, -4, 10):
        m.B(x, x + 2.2, C3 - 0.16, C3 - 0.04, -31, -30.8, LAMP_COLD, False)
        m.point(x + 1.1, C3 + 0.4, -31, 11, 0.6, (0.9, 0.94, 1.0))

    m.rect(-44, 30, -40, -34, 3, "service corridor")
    m.rect(14, 30, -34, -24, 7, "signal room")
    m.rect(-30, -16, -34, -24, 7, "transformer room")
    m.anchor("A5_SIGNAL_ROOM", "The signal room", 21, L3, -28)
    m.anchor("A6_SERVICE_TUNNEL", "Service corridor", 0, L3, -37)
    m.spawn(-30, L3 + 0.1, -37)
    m.spawn(4, L3 + 0.1, -37)
    m.spawn_in(17, L3 + 0.1, -27)
    m.grid(-43, 28, -39, -25, 4.0, L3 + 0.1)


# the camera walk the capture pass films, in the order a player meets the map.
# Floor level, not eye level: the capture adds the eye height itself.
def _entr(z):        # the entrance stairs, z 32.0 -> 18.4, y 0 -> -6.5
    return L1 + (z - 18.4) / 13.6 * 6.5


def _esc_up(z):      # escalator upper run, z 2.0 -> -4.0, y -6.5 -> -9.75
    return L1 - (2.0 - z) / 6.0 * 3.25


def _esc_dn(z):      # escalator lower run, z -4.0 -> -11.0, y -9.75 -> -13
    return -9.75 + (z + 4.0) * 0.325


def _svc(z):         # the stair down to the service level, z -20.4 -> -30.0, y -13 -> -19.5
    return L2 + (z + 20.4) * 0.6771


def route():
    e = 0.04
    pts = [
        (0.0, L0, 58.0), (0.0, L0, 52.0), (0.0, L0, 47.0), (0.0, L0, 44.0), (0.0, L0, 40.0),
        (0.0, L0, 35.0), (0.0, L0, 32.4),
        (0.0, _entr(31.0) + e, 31.0), (0.0, _entr(28.0) + e, 28.0), (0.0, _entr(25.0) + e, 25.0),
        (0.0, _entr(22.0) + e, 22.0), (0.0, L1, 17.2),
        (0.0, L1, 14.0), (0.0, L1, 10.0), (0.0, L1, 8.6), (0.0, L1, 4.0), (-1.0, L1, 2.2),
        (0.0, _esc_up(0.8) + e, 0.8), (0.0, _esc_up(-1.5) + e, -1.5), (0.0, _esc_up(-3.6) + e, -3.6),
        (0.0, -9.75, -4.6),
        (0.0, _esc_dn(-6.0) + e, -6.0), (0.0, _esc_dn(-10.0) + e, -10.0), (0.0, _esc_dn(-13.0) + e, -13.0),
        (2.0, L2, -15.0), (2.0, L2, -19.0),
        (10.0, L2, -19.0), (20.0, L2, -19.0), (20.0, L2, -13.2), (26.0, L2, -13.3), (34.0, L2, -13.4),
        (41.0, L2, -13.4), (41.0, L2, -15.5), (34.0, L2, -18.8), (26.0, L2, -19.0), (16.0, L2, -19.0),
        (4.0, L2, -19.0), (-10.0, L2, -19.0), (-24.0, L2, -19.0), (-33.0, L2, -19.2), (-40.0, L2, -19.6),
        (-41.0, L2, -21.0), (-41.0, _svc(-23.0) + e, -23.0), (-41.0, _svc(-26.0) + e, -26.0),
        (-41.0, _svc(-29.0) + e, -29.0), (-41.0, L3, -33.0), (-41.0, L3, -36.0),
        (-36.0, L3, -37.0), (-28.0, L3, -37.0), (-16.0, L3, -37.5), (-2.0, L3, -37.5),
        (8.0, L3, -36.0), (16.0, L3, -35.2), (21.0, L3, -35.0), (21.0, L3, -33.2), (26.5, L3, -31.5), (26.5, L3, -27.0), (20.0, L3, -26.4),
    ]
    return pts


if __name__ == "__main__":
    m = Map("ostervik_underground", "OSTERVIK UNDERGROUND")
    m.player_start = [0.0, 0.1, 56.0]
    m.player_yaw = 180.0
    m.walkable = [0.0, -13.0, 20.0, 60.0, 40.0, 92.0]
    street(m)
    ticket_hall(m)
    platform_hall(m)
    service_level(m)
    m.route = route()
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..",
                       "Assets", "Resources", "Story", "ostervik_underground.json")
    write(m, os.path.normpath(out))
