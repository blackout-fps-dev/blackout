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

# the builder asks for <id>/<id>.fbx and for the kit at Models/PH/<kit>.fbx, while the fetch script
# writes <id>/<id>_1k.fbx and puts the kit inside its own folder: hardlink the names it expects
models = os.path.join(root, "Models", "PH")
if os.path.isdir(models):
    for d in sorted(os.listdir(models)):
        full = os.path.join(models, d)
        if not os.path.isdir(full):
            continue
        want = os.path.join(full, d + ".fbx")
        if os.path.exists(want):
            continue
        src = None
        for f in sorted(os.listdir(full)):
            if f.lower().endswith(".fbx"):
                src = os.path.join(full, f)
                break
        if src is None:
            print("prep: no fbx in", d)
            continue
        try:
            os.link(src, want)
        except OSError:
            shutil.copyfile(src, want)
    kit = os.path.join(models, "modular_urban_apartments_facade.fbx")
    if not os.path.exists(kit):
        for f in sorted(os.listdir(os.path.join(models, "modular_urban_apartments_facade"))) if os.path.isdir(os.path.join(models, "modular_urban_apartments_facade")) else []:
            if f.lower().endswith(".fbx"):
                try:
                    os.link(os.path.join(models, "modular_urban_apartments_facade", f), kit)
                except OSError:
                    shutil.copyfile(os.path.join(models, "modular_urban_apartments_facade", f), kit)
                print("prep: kit linked as", os.path.basename(kit))
                break

print("prep: textures named and pruned")
