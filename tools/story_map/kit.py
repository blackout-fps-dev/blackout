"""Geometry kit for the story maps.

The story maps are authored here and written out as one data file. The Unity side
(Assets/Scripts/Story/FrontierMap.cs) reads that file and hands every box to MapKit,
and the preview renderer (tools/story_map/preview) reads the same file. One source
of geometry means the walkthrough video and the map in the game cannot drift apart.

A box is [x0, x1, y0, y1, z0, z1] in metres, x east, z north, y up, which is exactly
what MapKit.B takes. A material key is a MapKit key: "Concrete", or "Plaster#6E6A63"
for a tinted one.
"""

import json
import math


class Map:
    def __init__(self, mid, name):
        self.id = mid
        self.name = name
        self.player_start = [0.0, 0.1, 0.0]
        self.player_yaw = 0.0
        self.walkable = [0.0, 0.0, 0.0, 100.0, 40.0, 100.0]
        self.boxes = []
        self.cars = []
        self.lamps = []
        self.points = []
        self.spawns = []
        self.interiors = []
        self.doors = []
        self.anchors = []
        self.rects = []
        self.grids = []
        self.waypoints = []          # hand-placed nodes, for a stair or a ramp the grids cannot express
        self.covers = []
        self.floors = [{"i": 0, "y": 0.0, "name": "Ground"}]
        self.props = []
        self.route = []
        self.floor = 0
        self.sky = None

    # ---------------------------------------------------------------- primitives
    def Rb(self, cx, cz, sx, sz, y0, y1, yaw, key, collide=True, render=True):
        """A box rotated about its own centre, yaw in degrees (Unity: +yaw turns x toward -z).
        The stored b is the box in its own frame; yaw is the only extra field."""
        hx, hz = sx * 0.5, sz * 0.5
        self.boxes.append({"b": [round(cx - hx, 3), round(cx + hx, 3), round(y0, 3), round(y1, 3),
                                 round(cz - hz, 3), round(cz + hz, 3)],
                           "k": key, "c": 1 if collide else 0, "r": 1 if render else 0,
                           "yaw": round(yaw, 2)})
        return self.boxes[-1]

    def B(self, x0, x1, y0, y1, z0, z1, key, collide=True, render=True):
        if x1 < x0:
            x0, x1 = x1, x0
        if y1 < y0:
            y0, y1 = y1, y0
        if z1 < z0:
            z0, z1 = z1, z0
        if x1 - x0 < 0.002 or y1 - y0 < 0.002 or z1 - z0 < 0.002:
            return
        self.boxes.append({"b": [round(v, 3) for v in (x0, x1, y0, y1, z0, z1)],
                           "k": key, "c": 1 if collide else 0, "r": 1 if render else 0})

    def slab(self, x0, x1, z0, z1, key, top=0.0, thick=0.4):
        self.B(x0, x1, top - thick, top, z0, z1, key)

    def wall(self, x0, x1, z0, z1, h, key="Concrete#9C9A94", y0=0.0):
        self.B(x0, x1, y0, y0 + h, z0, z1, key)

    def floor_at(self, i, y, name=None):
        self.floor = i
        while len(self.floors) <= i:
            self.floors.append({"i": len(self.floors), "y": 0.0, "name": None})
        self.floors[i] = {"i": i, "y": y, "name": name}

    def rect(self, x0, x1, z0, z1, kind, label=None):
        self.rects.append({"r": [round(v, 2) for v in (x0, x1, z0, z1)], "kind": kind,
                           "label": label, "floor": self.floor})

    def prop(self, name, x, y, z, yaw=0.0, scale=1.0):
        """A prefab placed by name: barricades, rubble, containers, burned cars. The data carries the
        name, the spot, the turn and the scale; the prefab itself lives at Resources/Story/Props/<name>."""
        self.props.append({"n": name, "p": [round(x, 3), round(y, 3), round(z, 3)],
                           "yaw": round(yaw, 2), "s": round(scale, 3)})

    def anchor(self, aid, name, x, y, z):
        self.anchors.append({"id": aid, "name": name, "p": [x, y, z]})

    def door(self, hx, hz, yaw, width=1.6, height=2.5, open_angle=-96.0, y0=0.0):
        self.doors.append({"x": hx, "z": hz, "yaw": yaw, "w": width, "h": height, "open": open_angle, "y": y0})

    def spawn(self, x, y, z):
        self.spawns.append({"x": x, "y": y, "z": z})

    def spawn_in(self, x, y, z):
        self.interiors.append({"x": x, "y": y, "z": z})

    def point(self, x, y, z, rng, intensity, rgb=(1.0, 0.85, 0.65)):
        self.points.append({"p": [x, y, z], "r": rng, "i": intensity, "c": list(rgb)})

    def wp(self, x, y, z):
        """One navigation node placed by hand: a stair flight needs a chain, and a grid is flat."""
        self.waypoints.append({"x": x, "y": y, "z": z})

    def grid(self, x0, x1, z0, z1, step=10.0, y=0.1):
        self.grids.append({"x0": x0, "x1": x1, "z0": z0, "z1": z1, "step": step, "y": y})

    def cover(self, x, z, y=0.1):
        self.covers.append({"x": x, "y": y, "z": z})

    # ---------------------------------------------------------------- kit pieces
    def building(self, x0, x1, z0, z1, h, key="Concrete#9C9A94", floor_h=3.2, windows=True):
        """A solid block with a window band per floor and a parapet."""
        self.B(x0, x1, 0.0, h, z0, z1, key)
        if windows:
            for y in _frange(floor_h * 0.45, h - 1.2, floor_h):
                self.B(x0 + 0.15, x1 - 0.15, y, y + 1.15, z0 - 0.06, z0, "Glass#22303C", False)
                self.B(x0 + 0.15, x1 - 0.15, y, y + 1.15, z1, z1 + 0.06, "Glass#22303C", False)
                self.B(x0 - 0.06, x0, y, y + 1.15, z0 + 0.15, z1 - 0.15, "Glass#22303C", False)
                self.B(x1, x1 + 0.06, y, y + 1.15, z0 + 0.15, z1 - 0.15, "Glass#22303C", False)
        self.B(x0 - 0.15, x1 + 0.15, h, h + 0.7, z0 - 0.15, z1 + 0.15, "Concrete#8A8578")

    def room(self, x0, x1, z0, z1, y, h, wall="Plaster#B9B2A4", thick=0.3, door_wall=None,
             door_at=0.5, door_w=1.6, door_h=2.5):
        """A room shell: floor slab, four walls, ceiling. door_wall is one of
        'n','s','e','w' and leaves a doorway plus a hinged door in that wall."""
        self.B(x0, x1, y - 0.25, y, z0, z1, "TileFloor#B7B0A2")
        self.B(x0, x1, y + h - 0.2, y + h, z0, z1, "Concrete#B4AFA4", False)
        self._wall_with_door(x0, x0 + thick, z0, z1, y, h, wall, door_wall == "w", z0, z1, door_at, door_w, door_h)
        self._wall_with_door(x1 - thick, x1, z0, z1, y, h, wall, door_wall == "e", z0, z1, door_at, door_w, door_h)
        self._wall_with_door(z0, z0 + thick, x0, x1, y, h, wall, door_wall == "s", x0, x1, door_at, door_w, door_h, along_x=True)
        self._wall_with_door(z1 - thick, z1, x0, x1, y, h, wall, door_wall == "n", x0, x1, door_at, door_w, door_h, along_x=True)

    def _wall_with_door(self, a0, a1, b0, b1, y, h, key, has_door, lo, hi, at, dw, dh, along_x=False):
        if not has_door:
            if along_x:
                self.B(a0, a1, y, y + h, b0, b1, key)
            else:
                self.B(b0, b1, y, y + h, a0, a1, key)
            return
        c = lo + (hi - lo) * at
        d0, d1 = c - dw * 0.5, c + dw * 0.5
        if along_x:
            self.B(a0, d0, y, y + h, b0, b1, key)
            self.B(d1, a1, y, y + h, b0, b1, key)
            self.B(d0, d1, y + dh, y + h, b0, b1, key)
            self.door(d0, (b0 + b1) * 0.5, 0.0, dw, dh, -96.0, y)
        else:
            self.B(b0, d0, y, y + h, a0, a1, key)
            self.B(d1, b1, y, y + h, a0, a1, key)
            self.B(b0, d1, y + dh, y + h, a0, a1, key)
            self.door((a0 + a1) * 0.5, d0, 90.0, dw, dh, -96.0, y)

    def stairs(self, x0, x1, z0, z1, y0, y1, n=14, key="Concrete#9C9A94"):
        dz = (z1 - z0) / n
        dy = (y1 - y0) / n
        for i in range(n):
            self.B(x0, x1, y0, y0 + dy * (i + 1), z0 + dz * i, z0 + dz * (i + 1), key)

    def ramp(self, x0, x1, z0, z1, y0, y1, key="Concrete#9C9A94"):
        """A ramp approximated in steps, so the writer stays a plain box list."""
        n = max(4, int(abs(y1 - y0) / 0.3))
        dz = (z1 - z0) / n
        dy = (y1 - y0) / n
        for i in range(n):
            self.B(x0, x1, min(y0 + dy * i, y0 + dy * (i + 1)) - 0.3,
                   max(y0 + dy * (i + 1), y0 + dy * i), z0 + dz * i, z0 + dz * (i + 1), key)

    def container(self, x, z, yaw, key="Metal#2E6B3F", y=0.0, length=6.0):
        c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
        hx, hz = length * 0.5, 1.22
        xs = [x + c * sx * hx - s * sz * hz for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        zs = [z + s * sx * hx + c * sz * hz for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        self.B(min(xs), max(xs), y, y + 2.6, min(zs), max(zs), key)

    def crate(self, x, z, s=0.9, y=0.0):
        self.B(x - s, x + s, y, y + s * 1.2, z - s, z + s, "Wood#7A5C3A")
        self.B(x - s - 0.03, x + s + 0.03, y + s * 1.2, y + s * 1.24, z - s - 0.03, z + s + 0.03, "Dark", False)

    def barrels(self, x, z, n=4, along_x=True, y=0.0):
        for i in range(n):
            ox = i * 1.1 if along_x else 0.0
            oz = 0.0 if along_x else i * 1.1
            self.B(x + ox - 0.4, x + ox + 0.4, y, y + 0.92, z + oz - 0.4, z + oz + 0.4, "Metal#8C6A2E")

    def sandbag_line(self, x0, x1, z, h=1.1, y=0.0):
        """Two courses of bags, offset, so it reads as a wall of bags not a box."""
        x = x0
        row = 0
        while x < x1:
            w = 0.62
            if row % 2 == 0:
                self.B(x, min(x + w, x1), y, y + 0.32, z - 0.24, z + 0.24, "Plaster#8E8367")
                self.B(x, min(x + w, x1), y + 0.32, y + 0.64, z - 0.24, z + 0.24, "Plaster#7E7358")
                self.B(x, min(x + w, x1), y + 0.64, y + 0.96, z - 0.24, z + 0.24, "Plaster#8E8367")
                self.B(x, min(x + w, x1), y + 0.96, y + h, z - 0.22, z + 0.22, "Plaster#7E7358")
            x += w
            row += 1

    def sandbag_ring(self, x, z, r=1.6, y=0.0):
        self.sandbag_line(x - r, x + r, z - r * 0.7, y=y)
        self.sandbag_line(x - r, x + r, z + r * 0.7, y=y)
        self.B(x - r, x - r + 0.5, y, y + 1.0, z - r * 0.7, z + r * 0.7, "Plaster#8E8367")
        self.B(x + r - 0.5, x + r, y, y + 1.0, z - r * 0.7, z + r * 0.7, "Plaster#8E8367")

    def barrier(self, x0, x1, z0, z1):
        self.B(x0, x1, 0.0, 0.95, z0, z1, "Concrete#B9B3A6")
        self.B(x0 + 0.1, x1 - 0.1, 0.95, 1.05, z0 + 0.08, z1 - 0.08, "Concrete#C8C2B4", False)

    def lamp(self, x, z, h=7.0):
        self.B(x - 0.16, x + 0.16, 0.0, 0.5, z - 0.16, z + 0.16, "Metal#3A3F42")
        self.B(x - 0.09, x + 0.09, 0.5, h, z - 0.09, z + 0.09, "Metal#3A3F42")
        self.B(x - 0.55, x + 0.55, h - 0.12, h + 0.04, z - 0.06, z + 0.06, "Metal#3A3F42", False)
        self.B(x - 0.5, x + 0.5, h - 0.26, h - 0.12, z - 0.24, z + 0.24, "Lamp#FFB45A", False)
        self.lamps.append({"x": x, "z": z, "h": h})

    def tower(self, x, z, h=9.0, deck=3.2):
        """A steel watchtower: four legs, a braced platform, a rail and a roof."""
        for sx in (-1, 1):
            for sz in (-1, 1):
                self.B(x + sx * deck * 0.5 - 0.09, x + sx * deck * 0.5 + 0.09, 0.0, h,
                       z + sz * deck * 0.5 - 0.09, z + sz * deck * 0.5 + 0.09, "Metal#4A4F52")
        for y in (h * 0.33, h * 0.66):
            self.B(x - deck * 0.5, x + deck * 0.5, y, y + 0.1, z - deck * 0.5 - 0.05, z - deck * 0.5 + 0.05, "Metal#4A4F52", False)
            self.B(x - deck * 0.5, x + deck * 0.5, y, y + 0.1, z + deck * 0.5 - 0.05, z + deck * 0.5 + 0.05, "Metal#4A4F52", False)
        self.B(x - deck * 0.5 - 0.2, x + deck * 0.5 + 0.2, h - 0.2, h, z - deck * 0.5 - 0.2, z + deck * 0.5 + 0.2, "Metal#3E4346")
        for sx, sz, ex, ez in ((-1, -1, 1, 1), (-1, 1, 1, -1)):
            pass
        for d in (-1, 1):
            self.B(x - deck * 0.5, x + deck * 0.5, h, h + 1.05, z + d * deck * 0.5 - 0.06, z + d * deck * 0.5 + 0.06, "Metal#4A4F52", False)
            self.B(x + d * deck * 0.5 - 0.06, x + d * deck * 0.5 + 0.06, h, h + 1.05, z - deck * 0.5, z + deck * 0.5, "Metal#4A4F52", False)
        self.B(x - deck * 0.6, x + deck * 0.6, h + 2.1, h + 2.3, z - deck * 0.6, z + deck * 0.6, "Metal#2E3336", False)

    def fence(self, x0, x1, z, h=2.2):
        x = x0
        while x <= x1 + 0.01:
            self.B(x - 0.07, x + 0.07, 0.0, h, z - 0.09, z + 0.09, "Metal#4A4F52")
            x += 3.0
        self.B(x0, x1, h - 0.12, h, z - 0.04, z + 0.04, "Metal#4A4F52", False)

    def shrub(self, x, z, s=1.0):
        self.B(x - 0.7 * s, x + 0.7 * s, 0.0, 0.75 * s, z - 0.7 * s, z + 0.7 * s, "Leaf#3E5233", False)

    def car(self, x, z, yaw, key="Plaster#5C6A72"):
        self.cars.append({"x": x, "z": z, "yaw": yaw, "k": key})

    def to_json(self):
        # every box carries the 16 m cell it sits in, and the file carries the index of those
        # cells: the seed for chunked loading (a cell is the unit MapKit already batches draw
        # calls by), and nothing reads it yet, so the game is unchanged.
        cells = {}
        for i, b in enumerate(self.boxes):
            x0, x1, _, _, z0, z1 = b["b"]
            cx = int(math.floor(((x0 + x1) * 0.5) / 16.0))
            cz = int(math.floor(((z0 + z1) * 0.5) / 16.0))
            b["cx"] = cx
            b["cz"] = cz
            cells.setdefault("%d,%d" % (cx, cz), []).append(i)
        return {
            "chunk": 16.0, "cells": cells, "sky": self.sky,
            "id": self.id, "name": self.name,
            "playerStart": self.player_start, "playerYaw": self.player_yaw,
            "walkable": self.walkable, "floors": self.floors,
            "boxes": self.boxes, "cars": self.cars, "lamps": self.lamps, "points": self.points,
            "spawns": self.spawns, "interiors": self.interiors, "doors": self.doors,
            "anchors": self.anchors, "rects": self.rects, "grids": self.grids, "covers": self.covers,
            "waypoints": self.waypoints,
            "props": self.props,
            "route": [{"p": list(p)} for p in self.route],
        }


def _frange(a, b, step):
    v = a
    while v < b - 1e-6:
        yield v
        v += step


def write(m, path):
    with open(path, "w") as f:
        json.dump(m.to_json(), f, separators=(",", ":"))
    print("wrote", path, "boxes", len(m.boxes), "doors", len(m.doors), "anchors", len(m.anchors))
