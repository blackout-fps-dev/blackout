"""OSTERVIK UNDERGROUND - chapter one of THE NORTHERN FRONTIER.

Three levels under the station, at the size a scene needs: 160 m of platform with the tunnels running
on past both ends of it, a ticket hall with three ways down, and a service level long enough to be a
walk rather than a corridor.

    python3 tools/story_map/build_ostervik.py

Levels, in metres: street 0, ticket hall -6.5, platform hall -13, service level -19.5. Each level's
ceiling is 3.6 m above its own floor.
"""

import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import Map, write  # noqa: E402

L0, L1, L2, L3 = 0.0, -6.5, -13.0, -19.5
C1, C2, C3 = L1 + 3.6, L2 + 3.6, L3 + 3.6
T = 0.5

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

# the map's own box, kept here because the route and the checks read it
MIN_X, MAXX = -110.0, 110.0
MIN_Z, MAXZ = -70.0, 92.0

# the four vertical connections, as (x0, x1, z_top, z_bottom) in plan
STAIR_A = (-7.0, 7.0, 44.0, 32.0)          # entrance, street -> ticket hall
STAIR_B = (-42.0, -36.0, 44.0, 32.0)       # second street entrance
ESC = (-9.0, 9.0, 4.0, -12.0)              # ticket hall -> platform hall
STAIR_E = (46.0, 52.0, 0.0, -12.0)         # ticket hall -> platform hall, east side
STAIR_W = (-52.0, -46.0, 0.0, -12.0)       # ticket hall -> platform hall, west side
STAIR_S = (-60.0, -52.0, -40.0, -52.0)     # platform hall -> service level


def floor_slab(m, x0, x1, z0, z1, top, key, holes=()):
    """A slab with rectangular holes, built as a grid of pieces around them."""
    xs = sorted(set([x0, x1] + [h[0] for h in holes] + [h[1] for h in holes]))
    zs = sorted(set([z0, z1] + [h[2] for h in holes] + [h[3] for h in holes]))
    for i in range(len(xs) - 1):
        for j in range(len(zs) - 1):
            ax, bx = xs[i], xs[i + 1]
            az, bz = zs[j], zs[j + 1]
            cx, cz = (ax + bx) * 0.5, (az + bz) * 0.5
            if any(h[0] - 0.01 <= cx <= h[1] + 0.01 and h[2] - 0.01 <= cz <= h[3] + 0.01 for h in holes):
                continue
            m.B(ax, bx, top - T, top, az, bz, key)


def stairs_down(m, x0, x1, z_top, z_bot, y_top, y_bot, n, key=CONC2, collide=True):
    """Stairs that descend as z decreases, from z_top (y_top) to z_bot (y_bot)."""
    dz = (z_bot - z_top) / n
    dy = (y_bot - y_top) / n
    for i in range(n):
        m.B(x0, x1, y_bot, y_top + dy * (i + 1), z_top + dz * i, z_top + dz * (i + 1), key, collide)


# ================================================================ street
def street(m):
    m.floor_at(0, L0, "Street")
    m.slab(-70, 70, 50, 92, CONC2, L0, 0.6)
    # the street the station opens onto
    m.B(-70, 70, 0.0, 0.12, 92, 104, "Asphalt#6E6A64")
    m.B(-70, 70, 0.0, 0.22, 91.6, 92.4, "Concrete#B9B3A6")
    for x in range(-60, 60, 12):
        m.B(x, x + 6, 0.12, 0.14, 97.6, 98.4, "Plaster#D8C46A", False)

    # the entrance pavilion: door on the street side, the stair mouth behind it
    m.B(-16, -15.6, L0, L0 + 4.0, 44, 58, CONC)
    m.B(15.6, 16, L0, L0 + 4.0, 44, 58, CONC)
    m.B(-16, -8, L0, L0 + 4.0, 57.6, 58, CONC)
    m.B(8, 16, L0, L0 + 4.0, 57.6, 58, CONC)
    m.B(-8, 8, L0 + 3.2, L0 + 4.0, 57.6, 58, CONC)
    m.B(-16, -7, L0, L0 + 4.0, 44, 44.4, CONC)
    m.B(7, 16, L0, L0 + 4.0, 44, 44.4, CONC)
    m.B(-7, 7, L0 + 3.4, L0 + 4.0, 44, 44.4, CONC)
    m.B(-15.6, -15.5, L0 + 0.3, L0 + 3.6, 45, 57.4, GLASS, False)
    m.B(15.5, 15.6, L0 + 0.3, L0 + 3.6, 45, 57.4, GLASS, False)
    m.B(-16.6, 16.6, L0 + 4.0, L0 + 4.6, 43.6, 58.4, "Concrete#B4AFA4")
    m.B(-8, 8, L0 + 4.6, L0 + 4.8, 46, 56, GLASS, False)
    m.B(-7.5, 7.5, L0 + 3.15, L0 + 3.75, 57.66, 57.72, SIGN_BLUE, False)
    m.B(-7.0, 7.0, L0 + 3.25, L0 + 3.65, 57.73, 57.76, LAMP_COLD, False)

    # The floor of the entrance porches. The plaza slab starts at z=50 and the first tread is at z=44,
    # so without this there is six metres of nothing between the street and the top of the stairs: a
    # body walking the capture route stepped off the plaza edge at z=50 and fell past the ticket hall.
    m.slab(-16, 16, 44, 50.2, CONC2, L0, 0.6)
    m.slab(-44, -34, 44, 50.2, CONC2, L0, 0.6)

    # the stair shaft down to the ticket hall, and the second entrance beside it
    for sx0, sx1, _zt, _zb in (STAIR_A, STAIR_B):
        m.B(sx0 - 0.4, sx0, L1, L0, _zb, _zt, TILE_DARK)
        m.B(sx1, sx1 + 0.4, L1, L0, _zb, _zt, TILE_DARK)
        # The treads are the look; the slope is what a body walks. A CharacterController does not
        # follow a flight of 0.27 m risers - it drops off each one - and a filmed walk cannot afford
        # 24 drops. The slope runs half a riser inside the treads, so the body is never more than
        # 0.135 m off the visible surface and the ends are a step the controller takes easily.
        n_steps = 24
        rise = (L0 - L1) / n_steps
        stairs_down(m, sx0, sx1, _zt, _zb, L0, L1, n_steps, collide=False)
        m.slope(sx0, sx1, _zt, _zb, L0 - rise * 0.5, L1 + rise * 0.5, "Concrete2#A8A49A")
        for hx in (sx0 + 0.2, sx1 - 0.2):
            m.B(hx - 0.06, hx + 0.06, L0 + 0.9, L0 + 1.0, _zb + 0.6, _zt - 0.4, STEEL, False)
    # the second entrance's own head house
    m.B(-44, -43.6, L0, L0 + 3.4, 44, 54, CONC)
    m.B(-34.4, -34, L0, L0 + 3.4, 44, 54, CONC)
    m.B(-44, -34, L0 + 3.4, L0 + 3.8, 43.6, 54.4, "Concrete#B4AFA4")
    m.B(-40, -38, L0, L0 + 3.4, 53.6, 54, CONC)
    m.B(-44, -41, L0, L0 + 3.4, 53.6, 54, CONC)
    m.B(-37, -34, L0, L0 + 3.4, 53.6, 54, CONC)
    m.B(-37, -34, L0, L0 + 3.4, 43.6, 44, CONC)
    m.B(-44, -37, L0, L0 + 3.4, 43.6, 44, CONC)

    # street furniture: lamps, cars, a shelter, barriers, a board
    for x in (-56, -20, 20, 56):
        m.lamp(x, 88, 8.0)
    m.car(-30, 96, 90, "Plaster#4A5560")
    m.car(34, 100, 90, "Plaster#6B3A2E")
    m.car(-8, 100, 90, "Plaster#3E5A46")
    m.B(24, 34, L0, L0 + 2.8, 78, 82, "Plaster#3E4A52")
    m.B(23.8, 34.2, L0 + 2.8, L0 + 3.1, 77.8, 82.2, "Concrete#B4AFA4", False)
    m.B(24.2, 33.8, L0 + 1.2, L0 + 2.2, 77.9, 78.0, LAMP_WARM, False)
    m.barrier(-24, -16, 74, 74.6)
    m.barrier(16, 24, 74, 74.6)
    m.B(-60, -46, L0, L0 + 3.2, 60, 60.3, "Plaster#7A2E22")
    m.B(-59.6, -46.4, L0 + 0.4, L0 + 2.8, 60.3, 60.34, "Plaster#E8E0CE", False)
    for x in (-64, 64):
        m.shrub(x, 62)
        m.shrub(x + 3, 66)

    m.rect(-70, 70, 50, 92, 5, "plaza")
    m.rect(-70, 70, 92, 104, 1, "street")
    m.rect(-16, 16, 44, 58, 2, "entrance")
    m.rect(-7, 7, 32, 44, 3, "stairs down")
    m.rect(-42, -36, 32, 44, 3, "second stairs")
    m.anchor("A1_ENTRANCE", "Station entrance, Ostervik", 0, L0, 58)


# ================================================================ ticket hall
def ticket_hall(m):
    m.floor_at(1, L1, "Ticket hall")
    holes = [(STAIR_A[0], STAIR_A[1], STAIR_A[3], STAIR_A[2]),
             (STAIR_B[0], STAIR_B[1], STAIR_B[3], STAIR_B[2]),
             (ESC[0], ESC[1], ESC[3], ESC[2]),
             (STAIR_E[0], STAIR_E[1], STAIR_E[3], STAIR_E[2]),
             (STAIR_W[0], STAIR_W[1], STAIR_W[3], STAIR_W[2])]
    floor_slab(m, -60, 60, -8, 44, L1, TILE_FLOOR, holes)
    floor_slab(m, -60, 60, -8, 44, C1, CONC_DARK, holes)

    # walls
    m.B(-60, -59.6, L1, C1, -8, 44, TILE_WALL)
    m.B(59.6, 60, L1, C1, -8, 44, TILE_WALL)
    m.B(-60, -16, L1, C1, 43.6, 44, TILE_WALL)
    m.B(16, 60, L1, C1, 43.6, 44, TILE_WALL)
    m.B(-60, -42.4, L1, C1, 43.6, 44, TILE_WALL)
    m.B(-35.6, 60, L1, C1, 43.6, 44, TILE_WALL)
    # the south wall, open where the escalator and the two side stairs go down
    for a, b in ((-60, STAIR_W[0]), (STAIR_W[1], ESC[0]), (ESC[1], STAIR_E[0]), (STAIR_E[1], 60)):
        m.B(a, b, L1, C1, -8, -7.6, TILE_WALL)
    for a, b in ((STAIR_W[0], STAIR_W[1]), (ESC[0], ESC[1]), (STAIR_E[0], STAIR_E[1])):
        m.B(a, b, L1 + 2.9, C1, -8, -7.6, TILE_WALL)

    # the barrier line, four banks with three ways through it
    for a, b in ((-56, -30), (-26, -10), (10, 26), (30, 56)):
        m.B(a, b, L1, L1 + 1.1, 25.8, 26.4, STEEL)
        m.B(a, b, L1 + 1.1, L1 + 1.2, 25.75, 26.45, STEEL_DARK, False)
    for x in (-56, -30, -26, -10, 10, 26, 30, 56):
        m.B(x - 0.14, x + 0.14, L1, L1 + 1.35, 25.7, 26.5, STEEL_DARK)

    # pillars in a grid, avoiding the escalator and stair mouths
    for px in (-48, -36, -24, -12, 12, 24, 36, 48):
        for pz in (-2, 8, 18, 32, 40):
            m.B(px - 0.55, px + 0.55, L1, C1, pz - 0.55, pz + 0.55, CONC)
            m.B(px - 0.65, px + 0.65, L1, L1 + 0.3, pz - 0.65, pz + 0.65, CONC_DARK, False)

    # ticket machines against the street wall, a kiosk island, shops down both flanks
    for i in range(7):
        m.B(-26 + i * 1.6, -24.9 + i * 1.6, L1, L1 + 1.9, 41.6, 42.8, "Plaster#0F5E8C")
        m.B(-25.9 + i * 1.6, -25.0 + i * 1.6, L1 + 1.1, L1 + 1.8, 41.5, 41.6, LAMP_COLD, False)
    m.B(-30, -20, L1, L1 + 1.15, 8, 12, "Plaster#1E6F8C")
    m.B(-30.2, -19.8, L1 + 1.15, L1 + 1.25, 7.8, 12.2, "Plaster#E9E0C6", False)
    m.B(-29.6, -20.4, L1 + 1.25, L1 + 2.9, 8.1, 8.3, GLASS, False)
    m.B(-29.8, -20.2, L1 + 2.9, L1 + 3.1, 7.9, 12.1, SIGN_BLUE, False)
    m.B(18, 34, L1, L1 + 1.2, 6, 10, "Plaster#7A2E22")
    m.B(17.8, 34.2, L1 + 1.2, L1 + 1.3, 5.8, 10.2, "Plaster#E9E0C6", False)
    for bx in (-46, -14, 14, 46):
        m.B(bx - 2.4, bx + 2.4, L1 + 0.45, L1 + 0.55, 16.4, 17.6, "Wood#6E5B3E")
        m.B(bx - 2.4, bx + 2.4, L1, L1 + 0.45, 16.5, 16.7, STEEL)
        m.B(bx - 2.4, bx + 2.4, L1, L1 + 0.45, 17.3, 17.5, STEEL)
    m.B(-59.4, -52, L1, L1 + 2.0, 2, 3.4, "Metal#5C6660")
    m.B(52, 59.4, L1, L1 + 2.0, 2, 3.4, "Metal#5C6660")

    # the escalator down to the platform hall
    esc_run(m, 0.0, L1, ESC[2], -4.0, 0.0, -3.25)
    esc_run(m, 0.0, -9.75, -4.0, L2, ESC[3], -3.25)
    m.B(ESC[0], ESC[1], -9.75 - 0.4, -9.75, -4.6, -3.4, CONC2)
    for sx in (ESC[0], ESC[1]):
        m.B(sx - 0.4, sx, L1, C1, ESC[2], -4.0, TILE_WALL)
        m.B(sx - 0.4, sx, L2, C1, -4.0, ESC[3], TILE_WALL)
    m.B(ESC[0], ESC[1], L2, C1, ESC[2], ESC[3], CONC_DARK, False)

    # the two side stairs, with the same slope collider the street stairs carry
    for sx0, sx1, zt, zb in (STAIR_E, STAIR_W):
        m.B(sx0 - 0.4, sx0, L2, L1, zb, zt, TILE_WALL)
        m.B(sx1, sx1 + 0.4, L2, L1, zb, zt, TILE_WALL)
        n_steps = 22
        rise = (L1 - L2) / n_steps
        stairs_down(m, sx0, sx1, zt, zb, L1, L2, n_steps, collide=False)
        m.slope(sx0, sx1, zt, zb, L1 - rise * 0.5, L2 + rise * 0.5, "Concrete2#A8A49A")
        m.B(sx0, sx1, C1 - 0.4, C1, zb, zt, CONC_DARK, False)

    # lights, signs
    for x in (-48, -32, -16, 16, 32, 48):
        for z in (0, 12, 24, 36):
            m.point(x, C1 - 0.4, z, 14, 0.85, (1.0, 0.92, 0.78))
            m.B(x - 1.6, x + 1.6, C1 - 0.16, C1 - 0.04, z - 0.3, z + 0.3, LAMP_WARM, False)
    m.B(-4, 4, C1 - 0.2, C1 - 0.05, 30, 32, LAMP_COLD, False)
    m.B(-8, -4, C1 - 0.9, C1 - 0.3, 20, 20.1, SIGN_GREEN, False)
    m.B(4, 8, C1 - 0.9, C1 - 0.3, 20, 20.1, SIGN_YELLOW, False)

    m.rect(-60, 60, -8, 44, 2, "ticket hall")
    m.rect(-9, 9, -8, 4, 3, "escalator")
    m.anchor("A2_TICKET_HALL", "Ticket hall, the barrier line", 0, L1, 20)
    m.spawn(-50, L1 + 0.1, 36)
    m.spawn(50, L1 + 0.1, 36)
    m.spawn(-30, L1 + 0.1, 4)
    m.spawn(30, L1 + 0.1, 4)
    m.spawn_in(0, L1 + 0.1, 38)
    m.grid(-58, 58, -6, 42, 7.0, L1 + 0.1)


def esc_run(m, xc, y0, z0, y1, z1, rise):
    n = 16
    dz = (z1 - z0) / n
    dy = (y1 - y0) / n
    for i in range(n):
        za, zb = z0 + dz * i, z0 + dz * (i + 1)
        ya, yb = y0 + dy * i, y0 + dy * (i + 1)
        m.B(xc - 3.4, xc + 3.4, min(ya, yb) - 0.45, max(ya, yb), min(za, zb), max(za, zb), CONC2)
        m.B(xc - 3.52, xc - 3.4, max(ya, yb), max(ya, yb) + 1.0, min(za, zb), max(za, zb), "Glass#2A3A44", False)
        m.B(xc + 3.4, xc + 3.52, max(ya, yb), max(ya, yb) + 1.0, min(za, zb), max(za, zb), "Glass#2A3A44", False)
        m.B(xc - 3.4, xc + 3.4, ya, ya + 0.06, za, za + abs(dz) * 0.5, STEEL_DARK, False)


# ================================================================ platform hall
def platform_hall(m):
    m.floor_at(2, L2, "Platforms")
    PLAT_A = (-30.0, -20.0)
    TRACK1 = (-38.0, -30.0)
    PLAT_B = (-48.0, -38.0)
    TRACK2 = (-58.0, -48.0)

    m.B(-80, 80, L2 - T, L2, PLAT_A[0], PLAT_A[1], TILE_FLOOR)
    # The concourse in front of the stair mouths. The flight ends at z=-12 and the platform slab
    # starts at z=-20, so this strip had nothing under it: a body that walked down either side stair
    # fell eight metres onto the track bed, and the capture route crosses it diagonally.
    m.B(-80, 80, L2 - T, L2, PLAT_A[1], -12.0, TILE_FLOOR)
    m.B(40, 80, L2 - T, L2, -24.0, -20.0, TILE_FLOOR)
    m.B(40, 80, L2 - 1.2 - T, L2 - 1.2, PLAT_A[0], -24.0, "TileFloor#9A9484")
    m.B(40, 80, L2 - 0.42, L2 - 0.38, PLAT_A[0], -24.0, WATER, False)
    m.B(-110, 110, L2 - 1.4 - T, L2 - 1.4, TRACK1[0], TRACK1[1], CONC_DARK)
    m.B(-80, STAIR_S[0], L2 - T, L2, PLAT_B[0], PLAT_B[1], TILE_FLOOR)
    m.B(STAIR_S[1], 80, L2 - T, L2, PLAT_B[0], PLAT_B[1], TILE_FLOOR)
    m.B(STAIR_S[0], STAIR_S[1], L2 - T, L2, PLAT_B[0], STAIR_S[3], TILE_FLOOR)
    m.B(-110, 110, L2 - 1.4 - T, L2 - 1.4, TRACK2[0], TRACK2[1], CONC_DARK)
    m.B(-110, 110, L2 - 1.4, L2 - 0.6, -70.0, -58.0, CONC_DARK)
    for a, b in ((-110, -80), (80, 110)):
        m.B(a, b, L2 - T, L2, -32.0, -30.0, CONC2)

    floor_slab(m, -110, 110, -70, -10, C2, CONC_DARK, holes=[
        (ESC[0], ESC[1], ESC[3], -8.0),
        (STAIR_E[0], STAIR_E[1], STAIR_E[3], -8.0),
        (STAIR_W[0], STAIR_W[1], STAIR_W[3], -8.0)])

    m.B(-110, -109.6, L2, C2, -70, -10, TILE_WALL)
    m.B(109.6, 110, L2, C2, -70, -10, TILE_WALL)
    m.B(-110, 110, L2, C2, -70, -69.6, TILE_WALL)
    for a, b in ((-110, STAIR_W[0]), (STAIR_W[1], ESC[0]), (ESC[1], STAIR_E[0]), (STAIR_E[1], 110)):
        m.B(a, b, L2, C2, -10, -9.6, TILE_WALL)


    for zc in (-34.0, -53.0):
        for x in range(-110, 110, 3):
            m.B(x, x + 2.4, L2 - 1.35, L2 - 1.2, zc - 1.2, zc + 1.2, "Wood#4A3E2E", False)
        for off in (-0.72, 0.72):
            m.B(-110, 110, L2 - 1.22, L2 - 1.08, zc + off - 0.06, zc + off + 0.06, "Metal#8A8F92", False)
        m.B(-110, 110, L2 - 1.3, L2 - 1.22, zc + 1.05, zc + 1.15, "Metal#6E5B3E", False)

    for x in range(-76, 80, 12):
        for zc in (-25.0, -43.0):
            m.B(x - 0.45, x + 0.45, L2, C2, zc - 0.45, zc + 0.45, CONC)
            m.B(x - 0.55, x + 0.55, L2, L2 + 0.25, zc - 0.55, zc + 0.55, CONC_DARK, False)
    for z in (-30.0, -38.0, -48.0):
        m.B(-80, 80, L2, L2 + 0.12, z - 0.3, z + 0.3, "Concrete#C8C2B4", False)
        m.B(-80, 80, L2 + 0.002, L2 + 0.006, z - 1.1, z - 0.75, "Plaster#D8B24A", False)
    m.B(40, 80, L2 + 0.95, L2 + 1.05, -24.1, -24.0, STEEL, False)
    for x in range(40, 81, 3):
        m.B(x - 0.05, x + 0.05, L2, L2 + 1.05, -24.1, -24.0, STEEL, False)

    for x in (-70, -58, -46, -34, -22, -10, 2, 14, 26, 38, 50, 62, 74):
        m.B(x - 1.9, x + 1.9, L2 + 0.42, L2 + 0.5, -22.4, -21.6, "Wood#6E5B3E")
        m.B(x - 1.9, x + 1.9, L2, L2 + 0.42, -22.3, -22.1, STEEL)
    m.B(-8, 8, L2, L2 + 2.7, -47.0, -44.6, "Plaster#3E4A52")
    m.B(-8.2, 8.2, L2 + 2.7, L2 + 3.0, -47.2, -44.4, "Concrete#B4AFA4", False)
    m.B(-7.2, 7.2, L2 + 1.2, L2 + 2.1, -44.7, -44.6, LAMP_WARM, False)
    for i in range(3):
        m.crate(-74 + i * 1.9, -45.0, 0.9, L2)
    m.B(62, 65.4, L2, L2 + 1.5, -46.0, -44.4, "Metal#5C6660")
    m.B(62.2, 65.2, L2 + 1.5, L2 + 1.6, -45.9, -44.5, STEEL_DARK, False)

    for x in (-64, -32, 0, 32, 64):
        m.B(x - 2.6, x + 2.6, C2 - 1.0, C2 - 0.35, -21.6, -21.5, SIGN_BLUE, False)
        m.B(x - 2.6, x + 2.6, C2 - 1.0, C2 - 0.35, -42.4, -42.3, SIGN_GREEN, False)
    for x in range(-104, 108, 12):
        m.B(x, x + 6.0, C2 - 0.14, C2 - 0.04, -22.6, -22.3, LAMP_COLD, False)
        m.B(x, x + 6.0, C2 - 0.14, C2 - 0.04, -41.4, -41.1, LAMP_COLD, False)
        m.point(x + 3.0, C2 - 0.5, -22.4, 15, 0.8, (0.85, 0.92, 1.0))
        m.point(x + 3.0, C2 - 0.5, -41.2, 14, 0.7, (0.85, 0.92, 1.0))
    for x in (52, 70):
        m.B(x, x + 1.2, C2 - 0.3, C2 - 0.14, -27.0, -26.8, LAMP_RED, False)
        m.point(x + 0.6, C2 - 0.4, -26.9, 12, 0.5, (1.0, 0.28, 0.2))
    for x in (-108, -96, 88, 100):
        m.B(x, x + 1.6, C2 - 0.3, C2 - 0.16, -34.5, -34.0, LAMP_WARM, False)
        m.point(x + 0.8, C2 - 0.5, -34.2, 12, 0.55, (1.0, 0.85, 0.62))

    # the landing in front of the service stair head: the platform slab is cut away for the stair
    # mouth from z=-40, so the two metres between the platform edge and the first tread had nothing
    # under them and a body walking to the stair stepped into a six metre drop
    m.B(STAIR_S[0], STAIR_S[1], L2 - T, L2, STAIR_S[2], PLAT_B[1], TILE_FLOOR)
    m.B(STAIR_S[0] - 0.4, STAIR_S[0], L3, L2, STAIR_S[3], STAIR_S[2], TILE_WALL)
    m.B(STAIR_S[1], STAIR_S[1] + 0.4, L3, L2, STAIR_S[3], STAIR_S[2], TILE_WALL)
    n_steps = 24
    rise = (L2 - L3) / n_steps
    stairs_down(m, STAIR_S[0], STAIR_S[1], STAIR_S[2], STAIR_S[3], L2, L3, n_steps, collide=False)
    m.slope(STAIR_S[0], STAIR_S[1], STAIR_S[2], STAIR_S[3], L2 - rise * 0.5, L3 + rise * 0.5, "Concrete2#A8A49A")
    m.B(STAIR_S[0], STAIR_S[1], C2 - 0.4, C2, STAIR_S[3], STAIR_S[2], CONC_DARK, False)

    m.rect(-80, 80, -30, -20, 2, "platform south")
    m.rect(-110, 110, -38, -30, 4, "track 1")
    m.rect(-80, 80, -48, -38, 2, "platform north")
    m.rect(-110, 110, -58, -48, 4, "track 2")
    m.rect(40, 80, -30, -24, 9, "flooded platform")
    m.rect(-110, -80, -38, -30, 3, "west tunnel")
    m.rect(80, 110, -38, -30, 3, "east tunnel")
    m.anchor("A3_PLATFORM", "Platform, Ostervik station", 0, L2, -25)
    m.anchor("A4_FLOOD", "The flooded platform", 66, L2, -22)
    m.spawn(-70, L2 + 0.1, -25)
    m.spawn(-20, L2 + 0.1, -25)
    m.spawn(30, L2 + 0.1, -25)
    m.spawn(70, L2 + 0.1, -43)
    m.spawn_in(-2, L2 + 0.1, -46)
    m.grid(-78, 78, -29, -21, 6.0, L2 + 0.1)
    m.grid(-78, 78, -47, -39, 6.0, L2 + 0.1)
    m.grid(41, 79, -23, -21, 5.0, L2 + 0.1)
    m.grid(-109, -81, -31.8, -30.2, 4.0, L2 + 0.1)
    m.grid(81, 109, -31.8, -30.2, 4.0, L2 + 0.1)


# ================================================================ service level
def service_level(m):
    m.floor_at(3, L3, "Services")
    m.B(-60, 44, L3 - T, L3, -62, -42, CONC2)
    floor_slab(m, -60, 44, -62, -42, C3, CONC_DARK, holes=[(-60.0, -52.0, -52.0, -40.0)])
    m.B(-60, 44, C3, C3 + T, -44, -42, CONC_DARK)
    m.B(-60, 44, L3, C3, -62.4, -62, CONC_DARK)
    m.B(-60, -59.6, L3, C3, -62, -42, CONC_DARK)
    m.B(43.6, 44, L3, C3, -62, -42, CONC_DARK)
    for a, b in ((-60, -58), (-54, -44), (-40, -22), (-18, -4), (0, 8), (12, 44)):
        m.B(a, b, L3, C3, -54.4, -54, CONC)
    for a, b in ((-58, -54), (-44, -40), (-22, -18), (-4, 0), (8, 12)):
        m.B(a, b, L3 + 2.6, C3, -54.4, -54, CONC)

    rooms = [(-50, -34, "transformer"), (-28, -14, "pump"), (-8, 4, "relay"), (8, 38, "signal")]
    for x0, x1, kind in rooms:
        m.B(x0 - 0.4, x0, L3, C3, -54, -42, CONC)
        m.B(x1, x1 + 0.4, L3, C3, -54, -42, CONC)
        m.B(x0, x1, L3, C3, -42.4, -42, CONC)
    for i in range(2):
        m.B(-48 + i * 6.4, -44 + i * 6.4, L3, L3 + 2.4, -50, -46, "Metal#4E5A4A")
        m.B(-47.8 + i * 6.4, -44.2 + i * 6.4, L3 + 2.4, L3 + 2.5, -49.8, -46.2, STEEL_DARK, False)
    m.B(-50, -49, L3, L3 + 2.0, -50, -44, "Metal#3E4346")
    m.point(-42, C3 - 0.5, -48, 13, 0.6, (0.9, 0.95, 0.8))
    for i in range(2):
        m.B(-26 + i * 6, -22 + i * 6, L3, L3 + 1.4, -50, -46, "Metal#5C6660")
    m.B(-18, -15, L3 - 0.6, L3, -50, -45, WATER, False)
    m.point(-21, C3 - 0.5, -48, 12, 0.55, (0.85, 0.9, 0.95))
    for i in range(4):
        m.B(-6 + i * 2.4, -4.6 + i * 2.4, L3, L3 + 2.1, -43.4, -42.6, "Metal#5C6660")
    m.point(0, C3 - 0.5, -47, 12, 0.5, (0.7, 0.9, 1.0))
    m.B(10, 24, L3, L3 + 0.95, -45.4, -43.2, "Metal#3E4346")
    m.B(10, 24, L3 + 0.95, L3 + 1.05, -45.5, -43.1, STEEL_DARK, False)
    for i in range(6):
        m.B(10.4 + i * 2.1, 11.9 + i * 2.1, L3 + 1.05, L3 + 1.75, -45.2, -45.15, "Lamp#7FD6FF", False)
    m.B(10, 24, L3 + 2.2, L3 + 3.4, -42.6, -42.5, SIGN_BLUE, False)
    for i in range(4):
        m.B(30, 32.4, L3, L3 + 2.1, -48.6 + i * 1.1, -47.8 + i * 1.1, "Metal#5C6660")
    m.point(17, C3 - 0.5, -48, 13, 0.8, (0.6, 0.85, 1.0))
    m.point(31, C3 - 0.5, -46, 11, 0.6, (1.0, 0.32, 0.24))
    m.B(24.4, 25.2, C3 - 0.3, C3 - 0.12, -46.4, -46.0, LAMP_RED, False)
    m.door(8.2, -54.2, 0.0, 2.2, 2.6, -92.0, L3)

    for z in (-61.2, -60.6, -60.0):
        m.B(-60, 44, C3 - 0.55, C3 - 0.3, z - 0.14, z + 0.14, "Metal#7A6A4E", False)
    m.B(-60, 44, C3 - 0.9, C3 - 0.75, -56.0, -55.7, "Metal#3E4346", False)
    for x in (-54, -30, -6, 18, 36):
        m.B(x, x + 2.2, C3 - 0.16, C3 - 0.04, -58.6, -58.4, LAMP_COLD, False)
        m.point(x + 1.1, C3 - 0.5, -58.5, 12, 0.6, (0.9, 0.94, 1.0))
    m.B(-34, -31, L3 - 0.6, L3, -61.6, -57.4, WATER, False)
    m.crate(-60, -60.6, 0.8, L3)
    m.crate(-62, -60.6, 0.8, L3)

    m.rect(-60, 44, -62, -54, 3, "service corridor")
    m.rect(8, 38, -54, -42, 7, "signal room")
    m.rect(-50, -34, -54, -42, 7, "transformer room")
    m.rect(-28, -14, -54, -42, 7, "pump room")
    m.rect(-8, 4, -54, -42, 7, "relay room")
    m.anchor("A5_SIGNAL_ROOM", "The signal room", 9.5, L3, -50)
    m.anchor("A6_SERVICE_TUNNEL", "Service corridor", -20, L3, -58)
    m.spawn(-46, L3 + 0.1, -58)
    m.spawn(-16, L3 + 0.1, -58)
    m.spawn(24, L3 + 0.1, -58)
    m.spawn_in(14, L3 + 0.1, -46)
    m.grid(-58, 42, -61, -55, 4.0, L3 + 0.1)
    m.grid(-56, 36, -53, -43, 4.0, L3 + 0.1)


def route():
    e = 0.05
    sa_z0, sa_z1 = STAIR_A[2], STAIR_A[3]

    def entr(z):
        return L0 + (z - sa_z0) / (sa_z1 - sa_z0) * (L1 - L0)

    def stair_e(z):
        return L1 + (z - STAIR_E[2]) / (STAIR_E[3] - STAIR_E[2]) * (L2 - L1)

    def svc(z):
        return L2 + (z - STAIR_S[2]) / (STAIR_S[3] - STAIR_S[2]) * (L3 - L2)

    return [
        (0.0, L0, 88.0), (0.0, L0, 78.0), (0.0, L0, 68.0), (0.0, L0, 60.0), (0.0, L0, 58.0),
        (0.0, L0, 52.0), (0.0, L0, 47.0),
        (0.0, entr(44.0) + e, 44.0), (0.0, entr(40.0) + e, 40.0), (0.0, entr(36.0) + e, 36.0),
        (0.0, L1, 32.0), (0.0, L1, 26.0), (0.0, L1, 20.0), (0.0, L1, 14.0),
        (10.0, L1, 13.0), (24.0, L1, 13.0), (40.0, L1, 13.0), (49.0, L1, 9.0), (49.0, L1, 0.0),
        (49.0, stair_e(-5.0) + e, -5.0), (49.0, stair_e(-9.0) + e, -9.0), (49.0, L2, -13.0),
        (60.0, L2, -20.5), (74.0, L2, -22.0), (78.0, L2, -26.0), (66.0, L2, -28.0),
        (50.0, L2, -27.0), (30.0, L2, -27.0), (10.0, L2, -27.0), (-10.0, L2, -27.0),
        (-28.0, L2, -27.0), (-40.0, L2, -30.0), (-50.0, L2, -34.0), (-56.0, L2, -38.0),
        (-56.0, svc(-42.0) + e, -42.0), (-56.0, svc(-46.0) + e, -46.0), (-56.0, svc(-50.0) + e, -50.0),
        (-56.0, L3, -53.0), (-56.0, L3, -58.0), (-38.0, L3, -58.0), (-20.0, L3, -58.0),
        (-4.0, L3, -57.5), (8.0, L3, -57.0), (10.0, L3, -55.0), (10.0, L3, -52.0), (14.0, L3, -47.0), (28.0, L3, -46.0),
    ]


if __name__ == "__main__":
    m = Map("ostervik_underground", "OSTERVIK UNDERGROUND")
    m.player_start = [0.0, 0.1, 88.0]
    m.player_yaw = 180.0
    m.walkable = [0.0, -7.5, 11.0, 220.0, 26.0, 162.0]
    street(m)
    ticket_hall(m)
    platform_hall(m)
    service_level(m)
    m.route = route()
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..",
                       "Assets", "Resources", "Story", "ostervik_underground.json")
    write(m, os.path.normpath(out))
