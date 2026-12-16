#!/usr/bin/env python3
"""Build the map atlas: one 2048 colour sheet and the matching normal sheet.

Every story map wall used to be a flat colour, because a texture per material key means a
material per key, and a material is a draw call. This packs the project's own texture set
(Assets/Resources/Tex, color+normal pairs) into two 2048x2048 sheets and publishes the
rectangle each family occupies, so all of them can share one material and one shader that
tiles inside its own rectangle.

    python3 tools/story_map/build_atlas.py

Writes:
    Assets/Resources/Tex/MapAtlasColor.png
    Assets/Resources/Tex/MapAtlasNormal.png
    Assets/Resources/Story/map_atlas.json      (the family -> rectangle table the game reads)

Each texture is fitted into a 512 cell preserving its aspect, with a 4 px edge-extended gutter
so mip levels do not bleed one family into the next. The rectangle is the fitted content, not
the cell, so a 2:1 brick sheet still tiles at the right proportions.
"""
import json, os
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
TEX = os.path.join(REPO, "Assets", "Resources", "Tex")
OUT_COLOR = os.path.join(TEX, "MapAtlasColor.png")
OUT_NORMAL = os.path.join(TEX, "MapAtlasNormal.png")
OUT_TABLE = os.path.join(REPO, "Assets", "Resources", "Story", "map_atlas.json")

SIZE, GRID, GUTTER = 2048, 4, 4
CELL = SIZE // GRID

# family -> the sheet in Assets/Resources/Tex. Wood has no wood sheet in the set: it borrows
# Concrete047A, which reads as rough weathered timber at street distance. Flagged, not hidden.
FAMILIES = [
    ("Concrete", "Concrete034"),
    ("Concrete2", "Concrete031"),
    ("Plaster", "PaintedPlaster017"),
    ("Brick", "Bricks105"),
    ("Metal", "DiamondPlate009"),
    ("Asphalt", "Asphalt031"),
    ("Wood", "Concrete047A"),
    ("Roof", "Plaster003"),
    ("TileFloor", "Tiles074"),
    ("TileWall", "Tiles138"),
]
# families that stay on the flat colour path: no sheet in the set, or they are not a surface
FLAT = ["Glass", "Dark", "Lamp", "Leaf", "Scorch"]


# Every family is normalised so its mean luminance lands on 0.80, which is the brightness the old
# flat-colour path used (the authored tint scaled by 0.80). A sheet multiplied by its key's tint then
# reads at the same overall brightness the flat colour did, with the sheet's detail on top, instead of
# the surface going half as bright as before. The factor is capped so a very dark sheet is not pushed
# into clipping.
TARGET_LUMA = 0.80
MAX_GAIN = 1.60


def normalise(im):
    px = im.load()
    w, h = im.size
    step = max(1, min(w, h) // 64)
    total = n = 0
    for y in range(0, h, step):
        for x in range(0, w, step):
            r, g, b = px[x, y]
            total += 0.2126 * r + 0.7152 * g + 0.0722 * b
            n += 1
    mean = (total / max(n, 1)) / 255.0
    gain = min(TARGET_LUMA / mean, MAX_GAIN) if mean > 0.02 else 1.0
    return im.point(lambda v: min(255, int(v * gain + 0.5))), gain


def fit(im, box):
    w, h = im.size
    s = min(box / w, box / h)
    return im.resize((max(1, int(w * s)), max(1, int(h * s))), Image.LANCZOS)


def gutter_paste(sheet, im, x, y):
    """Paste, then repeat the border pixels outward so mips do not pull in a neighbour."""
    sheet.paste(im, (x, y))
    w, h = im.size
    for i in range(GUTTER):
        # top and bottom rows
        sheet.paste(im.crop((0, 0, w, 1)).resize((w, 1)), (x, y - 1 - i))
        sheet.paste(im.crop((0, h - 1, w, h)).resize((w, 1)), (x, y + h + i))
        # left and right columns
        sheet.paste(im.crop((0, 0, 1, h)).resize((1, h)), (x - 1 - i, y))
        sheet.paste(im.crop((w - 1, 0, w, h)).resize((1, h)), (x + w + i, y))


def main():
    colour = Image.new("RGB", (SIZE, SIZE))
    normal = Image.new("RGB", (SIZE, SIZE))
    table = {}
    # one cell of plain white with a flat normal: the families that have no sheet in the set
    # (Glass, Dark, Leaf, Scorch) sample this, so they ride the same material and the same draw
    # group instead of needing a material of their own.
    fx, fy = (len(FAMILIES) % GRID) * CELL, (len(FAMILIES) // GRID) * CELL
    fw = fh = CELL - 2 * GUTTER
    white = Image.new("RGB", (fw, fh), (255, 255, 255))
    flat = Image.new("RGB", (fw, fh), (128, 128, 255))
    gutter_paste(colour, white, fx + GUTTER, fy + GUTTER)
    gutter_paste(normal, flat, fx + GUTTER, fy + GUTTER)
    table["Flat"] = dict(sheet="(built in)", x=round((fx + GUTTER) / SIZE, 6),
                         y=round((SIZE - (fy + GUTTER) - fh) / SIZE, 6),
                         w=round(fw / SIZE, 6), h=round(fh / SIZE, 6), px=[fx + GUTTER, fy + GUTTER, fw, fh])
    for i, (family, sheet_name) in enumerate(FAMILIES):
        cx, cy = (i % GRID) * CELL, (i // GRID) * CELL
        for sheet, kind, out in ((colour, "color", OUT_COLOR), (normal, "normal", OUT_NORMAL)):
            path = os.path.join(TEX, "%s.%s.jpg" % (sheet_name, kind))
            im = fit(Image.open(path).convert("RGB"), CELL - 2 * GUTTER)
            if kind == "color":
                im, gain = normalise(im)
            x = cx + (CELL - im.size[0]) // 2
            y = cy + (CELL - im.size[1]) // 2
            gutter_paste(sheet, im, x, y)
            if kind == "color":
                table[family] = dict(
                    sheet=sheet_name,
                    # image rows run top-down, UV rows run bottom-up: the table is in UV space
                    x=round(x / SIZE, 6), y=round((SIZE - y - im.size[1]) / SIZE, 6),
                    w=round(im.size[0] / SIZE, 6), h=round(im.size[1] / SIZE, 6),
                    px=[x, y, im.size[0], im.size[1]],
                )
    colour.save(OUT_COLOR, optimize=True)
    normal.save(OUT_NORMAL, optimize=True)
    data = dict(size=SIZE, grid=GRID, gutter=GUTTER, families=table, flat=FLAT,
                entries=[dict(name=k, **v) for k, v in table.items()],
                note="rects are normalised; uv2 carries (x, y, w, h) and the shader tiles inside it")
    with open(OUT_TABLE, "w", encoding="utf-8") as f:
        json.dump(data, f, indent=1, sort_keys=True)
    for k, v in table.items():
        print("%-10s <- %-18s px %s" % (k, v["sheet"], v["px"]))
    print("wrote", OUT_COLOR, OUT_NORMAL, OUT_TABLE)


if __name__ == "__main__":
    main()
