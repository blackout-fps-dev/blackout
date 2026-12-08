#!/usr/bin/env python3
"""Names the fetched Poly Haven textures the way BlackoutEgyptBlockBuilder asks for them.

The fetch script saves `<set>_diffuse_1k.jpg`; the builder asks for `<set>_diff_1k.jpg`. The fetch
script also saves an .exr and a .png of every map, which Unity does not need and which triple the
project size, so those go. Run it after fetch_assets.py and before the editor opens.
"""
import os, shutil, sys

root = sys.argv[1] if len(sys.argv) > 1 else "Assets/BlackoutCity"
tex = os.path.join(root, "Textures")
SETS = ("concrete", "asphalt_04", "concrete_pavement_02")

for d in SETS:
    p = os.path.join(tex, d)
    if not os.path.isdir(p):
        print("prep: missing texture set", d)
        continue
    for f in sorted(os.listdir(p)):
        src = os.path.join(p, f)
        low = f.lower()
        if low.endswith(".exr"):
            os.remove(src)
        elif low.endswith(".png"):
            os.remove(src)
        elif f.endswith("_diffuse_1k.jpg"):
            want = os.path.join(p, f.replace("_diffuse_1k.jpg", "_diff_1k.jpg"))
            if not os.path.exists(want):
                shutil.copyfile(src, want)

print("prep: textures named and pruned")
