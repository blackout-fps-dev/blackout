#!/usr/bin/env python3
"""Prepares the Unity asset tree for BlackoutEgyptBlockBuilder.

  python3 fetch_assets.py <Project>/Assets/BlackoutCity          # fetch what is missing
  python3 fetch_assets.py <Project>/Assets/BlackoutCity --check   # verify only, no network

Offline-first: anything already on disk is never re-downloaded, and --check never
touches the network. If something is missing and there is no connection, the script
prints exactly which files are missing and exits 1 (so CI fails loudly instead of
building a half-empty street).
"""
import json, os, sys, urllib.request, urllib.error

OUT = sys.argv[1] if len(sys.argv) > 1 and not sys.argv[1].startswith("-") else "BlackoutCity"
CHECK_ONLY = "--check" in sys.argv
MODELS = os.path.join(OUT, "Models", "PH")
TEX = os.path.join(OUT, "Textures")

MODEL_IDS = {
 "modular_urban_apartments_facade": "2k", "modular_fire_escape": "1k", "exterior_aircon_unit": "1k",
 "rollershutter_door": "1k", "rollershutter_window_01": "1k", "street_lamp_01": "1k", "street_lamp_02": "1k",
 "modular_electric_cables": "1k", "modular_electricity_poles": "1k", "metal_trash_can": "1k", "trashbag": "1k",
 "covered_car": "1k", "plastic_monobloc_chair_01": "1k", "concrete_road_barrier": "1k", "portable_generator": "1k",
 "standing_chalkboard_01": "1k", "water_manhole_cover": "1k", "planter_pot_clay": "1k", "modular_pipes": "1k",
 "modular_airduct_circular_01": "1k", "modular_street_seating": "1k", "old_tyre": "1k", "utility_box_01": "1k",
 "fire_hydrant": "1k",
}
TEXTURE_SETS = ["concrete", "asphalt_04", "concrete_pavement_02"]
CAR_FBX = os.path.join(MODELS, "mercedes_560sel", "Mercedes Benz 560 SEL.fbx")

missing = []
def have_model(aid):
    d = os.path.join(MODELS, aid)
    if not os.path.isdir(d): return False
    return any(f.lower().endswith(".fbx") for f in os.listdir(d))

def have_tex(tid):
    d = os.path.join(TEX, tid)
    if not os.path.isdir(d): return False
    files = os.listdir(d)
    return any("diff" in f.lower() for f in files) and any("nor" in f.lower() for f in files)

def need():
    out = [("model", a) for a in MODEL_IDS if not have_model(a)]
    out += [("texture", t) for t in TEXTURE_SETS if not have_tex(t)]
    return out

if CHECK_ONLY:
    m = need()
    if m:
        print("MISSING (run without --check to download):")
        for kind, name in m: print("  %-8s %s" % (kind, name))
        sys.exit(1)
    print("assets OK - %d models, %d texture sets present" % (len(MODEL_IDS), len(TEXTURE_SETS)))
    if not os.path.exists(CAR_FBX):
        print("note: mercedes_560sel FBX not imported (optional; parked cars are skipped)")
    sys.exit(0)

todo = need()
if not todo:
    print("nothing to download - all assets already on disk")
    if not os.path.exists(CAR_FBX):
        print("note: mercedes_560sel FBX not imported (optional; parked cars are skipped)")
    sys.exit(0)

def get(u):
    r = urllib.request.Request(u, headers={"User-Agent": "Mozilla/5.0"})
    return urllib.request.urlopen(r, timeout=120).read()

try:
    get("https://api.polyhaven.com/files/concrete")
except Exception as e:
    print("ERROR: %d asset group(s) are missing and Poly Haven is unreachable (%s)." % (len(todo), e))
    print("Copy the prepared folder instead, or run this again with a connection. Missing:")
    for kind, name in todo: print("  %-8s %s" % (kind, name))
    sys.exit(1)

def walk(n, acc):
    if isinstance(n, dict):
        if "url" in n and isinstance(n["url"], str): acc.append(n["url"])
        for v in n.values(): walk(v, acc)
    elif isinstance(n, list):
        for v in n: walk(v, acc)

def dl(url, folder, target=None):
    fn = target or os.path.join(folder, url.split("?")[0].split("/")[-1])
    if os.path.exists(fn): return 0
    data = get(url); open(fn, "wb").write(data); return len(data)

total = 0
for kind, aid in todo:
    if kind == "model":
        d = os.path.join(MODELS, aid); os.makedirs(d, exist_ok=True)
        fj = json.loads(get("https://api.polyhaven.com/files/" + aid))
        blk = fj.get("fbx", {}).get(MODEL_IDS[aid]) or fj.get("fbx", {}).get("1k")
        if not blk: print("warn: no fbx for", aid); continue
        acc = []; walk(blk, acc)
        for u in acc: total += dl(u, d)
        print("model", aid)
    else:
        d = os.path.join(TEX, aid); os.makedirs(d, exist_ok=True)
        fj = json.loads(get("https://api.polyhaven.com/files/" + aid))
        # Poly Haven calls the albedo map "Diffuse"/"diff"; the builder looks for "<id>_diff_1k.*"
        for key, suffix in (("Diffuse", "diff"), ("diff", "diff"), ("nor_gl", "nor_gl"),
                            ("Rough", "rough"), ("arm", "arm"), ("AO", "ao")):
            blk = fj.get(key, {}).get("1k")
            if not blk: continue
            acc = []; walk(blk, acc)
            for u in acc:
                ext = os.path.splitext(u.split("?")[0])[1]
                total += dl(u, d, os.path.join(d, "%s_%s_1k%s" % (aid, suffix, ext)))
        print("textures", aid)

print("done - %.1f MB downloaded" % (total / 1e6))
