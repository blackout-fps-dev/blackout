#!/usr/bin/env python3
"""Pre-flight asset gate for the viewmodel build.

Runs before the build job and exits non-zero on the first problem it finds, naming the file and the
symbol. It exists because four builds in one night failed on asset assumptions nobody checked:
a missing socket, a texture that did not resolve, a clip that was not the one the code meant.

What it checks, and where each expectation comes from:
  * every non-empty modelKey in Assets/Scripts/WeaponCatalog.cs has its glb on disk
    (WeaponModels.cs loads Application.streamingAssetsPath + "/Weapons/" + id + ".glb")
  * that glb carries the sockets the code looks up by name: Socket_Muzzle and (Socket_Grip or
    Socket_Hand) - FPArmsRig.cs returns a problem and stops when either is missing
  * every primitive's material resolves, every baseColorTexture resolves to an image that is
    really a PNG or JPEG, and every accessor it points at is in range
  * the fixed inputs of FPArmsBuild.BuildAndroid exist: the scene, the soldier, the viewmodel gun,
    the three clips it copies from Assets/Mixamo/Clips, and the three AbuSelim fallbacks
  * each of those clips still has the take name and duration pinned in Tools/asset_expectations.json

No dependencies beyond the standard library: the runner has python3, the Unity image does not.

  python3 Tools/preflight_assets.py             # verify (this is what CI runs)
  python3 Tools/preflight_assets.py --update    # re-pin Tools/asset_expectations.json to the files on disk
"""
import json
import os
import re
import struct
import sys
import zlib

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MANIFEST = os.path.join(ROOT, "Tools", "asset_expectations.json")
DURATION_TOLERANCE = 0.02  # seconds; a re-encode moves the last key by a frame, a wrong clip moves it by more

problems = []
checks = 0


def fail(path, symbol, detail):
    rel = os.path.relpath(path, ROOT) if os.path.isabs(path) else path
    problems.append("FAIL %s: %s: %s" % (rel, symbol, detail))


def ok(what):
    global checks
    checks += 1
    return what


# ---------------------------------------------------------------- glTF

GLB_MAGIC = 0x46546C67
CHUNK_JSON = 0x4E4F534A
CHUNK_BIN = 0x004E4942
IMAGE_MAGIC = (b"\x89PNG\r\n\x1a\n", b"\xff\xd8\xff", b"RIFF")


def load_glb(path):
    data = open(path, "rb").read()
    if len(data) < 20:
        raise ValueError("file is %d bytes, too short to be a glb" % len(data))
    magic, version, length = struct.unpack("<III", data[:12])
    if magic != GLB_MAGIC:
        raise ValueError("not a glb (magic 0x%08x)" % magic)
    if length != len(data):
        raise ValueError("header says %d bytes, file is %d" % (length, len(data)))
    off = 12
    js = None
    binc = None
    while off + 8 <= len(data):
        clen, ctype = struct.unpack("<II", data[off:off + 8])
        off += 8
        chunk = data[off:off + clen]
        off += clen
        if ctype == CHUNK_JSON:
            js = json.loads(chunk.decode("utf-8"))
        elif ctype == CHUNK_BIN:
            binc = chunk
    if js is None:
        raise ValueError("no JSON chunk")
    return js, binc or b""


def glb_image_bytes(g, binc, index):
    img = g["images"][index]
    if "bufferView" in img:
        bv = g["bufferViews"][img["bufferView"]]
        start = bv.get("byteOffset", 0)
        end = start + bv["byteLength"]
        if end > len(binc):
            raise ValueError("image %d runs past the binary chunk" % index)
        return binc[start:end]
    uri = img.get("uri", "")
    if uri.startswith("data:"):
        import base64
        return base64.b64decode(uri.split(",", 1)[1])
    raise ValueError("image %d points at an external file (%r); the pack must be self-contained" % (index, uri))


def check_glb(path, required_any, required_all, label):
    """required_any: list of groups; each group needs at least one member present."""
    try:
        g, binc = load_glb(path)
    except Exception as exc:  # noqa: BLE001 - any parse failure is a gate failure
        fail(path, "glb", "cannot parse: %s" % exc)
        return
    nodes = g.get("nodes", [])
    names = {n.get("name") for n in nodes if n.get("name")}
    for group in required_any:
        if not any(s in names for s in group):
            fail(path, "socket", "none of %s is in the glb; it has %s"
                 % (" / ".join(group), ", ".join(sorted(n for n in names if n.startswith("Socket_"))) or "no Socket_* node at all"))
    for s in required_all:
        if s not in names:
            fail(path, "socket", "%s is missing" % s)

    materials = g.get("materials", [])
    textures = g.get("textures", [])
    images = g.get("images", [])
    accessors = g.get("accessors", [])
    meshes = g.get("meshes", [])
    if not meshes:
        fail(path, "mesh", "the glb has no mesh")
    prim_count = 0
    textured = 0
    for mi, mesh in enumerate(meshes):
        for pi, prim in enumerate(mesh.get("primitives", [])):
            prim_count += 1
            where = "mesh %d prim %d" % (mi, pi)
            for attr, acc in prim.get("attributes", {}).items():
                if acc >= len(accessors):
                    fail(path, where, "attribute %s points at accessor %d of %d" % (attr, acc, len(accessors)))
            if "indices" in prim and prim["indices"] >= len(accessors):
                fail(path, where, "indices point at accessor %d of %d" % (prim["indices"], len(accessors)))
            if "material" not in prim:
                continue
            midx = prim["material"]
            if midx >= len(materials):
                fail(path, where, "material %d of %d" % (midx, len(materials)))
                continue
            pbr = materials[midx].get("pbrMetallicRoughness", {})
            bct = pbr.get("baseColorTexture")
            if bct is None:
                continue
            textured += 1
            ti = bct.get("index")
            if ti is None or ti >= len(textures):
                fail(path, "%s: material %s" % (where, materials[midx].get("name")), "baseColorTexture index %s of %d" % (ti, len(textures)))
                continue
            src = textures[ti].get("source")
            if src is None or src >= len(images):
                fail(path, "%s: material %s" % (where, materials[midx].get("name")), "texture %d has no image" % ti)
                continue
            try:
                blob = glb_image_bytes(g, binc, src)
            except Exception as exc:  # noqa: BLE001
                fail(path, "%s: material %s" % (where, materials[midx].get("name")), str(exc))
                continue
            if not any(blob.startswith(m) for m in IMAGE_MAGIC):
                fail(path, "%s: material %s" % (where, materials[midx].get("name")),
                     "image %d is not a PNG/JPEG/WebP (starts %r)" % (src, blob[:8]))
    if prim_count == 0:
        fail(path, "mesh", "no primitives")
    if textured == 0:
        fail(path, "material", "no primitive has a baseColorTexture, so the weapon renders as flat colour")
    ok(label)


# ---------------------------------------------------------------- FBX

FBX_TICKS_PER_SECOND = 46186158000


class FbxNode:
    __slots__ = ("name", "props", "kids")

    def __init__(self, name, props):
        self.name = name
        self.props = props
        self.kids = []

    def first(self, name):
        for k in self.kids:
            if k.name == name:
                return k
        return None

    def walk(self, name):
        if self.name == name:
            yield self
        for k in self.kids:
            for hit in k.walk(name):
                yield hit


def _fbx_prop(f):
    t = f.read(1).decode("latin1")
    if t == "Y":
        return struct.unpack("<h", f.read(2))[0]
    if t == "C":
        return struct.unpack("<B", f.read(1))[0] != 0
    if t == "I":
        return struct.unpack("<i", f.read(4))[0]
    if t == "F":
        return struct.unpack("<f", f.read(4))[0]
    if t == "D":
        return struct.unpack("<d", f.read(8))[0]
    if t == "L":
        return struct.unpack("<q", f.read(8))[0]
    if t in "fdlib":
        n, enc, clen = struct.unpack("<III", f.read(12))
        raw = f.read(clen)
        if enc == 1:
            raw = zlib.decompress(raw)
        fmt = {"f": "f", "d": "d", "l": "q", "i": "i", "b": "B"}[t]
        return list(struct.unpack("<%d%s" % (n, fmt), raw))
    if t == "S":
        n = struct.unpack("<I", f.read(4))[0]
        return f.read(n).decode("utf-8", "replace")
    if t == "R":
        n = struct.unpack("<I", f.read(4))[0]
        return f.read(n)
    raise ValueError("unknown fbx property type %r" % t)


def _fbx_node(f, version):
    if version >= 7500:
        end, nprop, plen = struct.unpack("<QQQ", f.read(24))
        nlen = f.read(1)[0]
    else:
        end, nprop, plen = struct.unpack("<III", f.read(12))
        nlen = f.read(1)[0]
    if end == 0:
        return None
    name = f.read(nlen).decode("utf-8", "replace")
    props = [_fbx_prop(f) for _ in range(nprop)]
    node = FbxNode(name, props)
    while f.tell() < end:
        kid = _fbx_node(f, version)
        if kid is None:
            break
        node.kids.append(kid)
    f.seek(end)
    return node


def fbx_takes(path):
    """[(take name, seconds)] for every AnimStack in the file."""
    with open(path, "rb") as f:
        head = f.read(23)
        if not head.startswith(b"Kaydara FBX Binary"):
            raise ValueError("not a binary FBX (starts %r)" % head[:8])
        version = struct.unpack("<I", f.read(4))[0]
        root = FbxNode("ROOT", [])
        while True:
            try:
                node = _fbx_node(f, version)
            except Exception:  # noqa: BLE001 - a truncated tail is not a gate failure
                break
            if node is None:
                break
            root.kids.append(node)
    takes = []
    for stack in root.walk("AnimationStack"):
        name = ""
        for p in stack.props[1:]:
            if isinstance(p, str) and p:
                # FBX packs "AnimStack::Take" as one string, and Mixamo writes the class and the take
                # separated by \x00\x01 instead of "::". Take the last printable segment either way.
                # Mixamo writes "<take>\x00\x01AnimStack": the take first, the class word last.
                seg = [x.strip() for x in re.split(r"::|\x00\x01|\x00", p) if x.strip()]
                seg = [x for x in seg if x != "AnimStack"] or seg
                name = seg[0] if seg else ""
                name = "".join(ch for ch in name if 32 <= ord(ch) < 127)
                break
        seconds = None
        props70 = stack.first("Properties70")
        if props70 is not None:
            for p in props70.kids:
                if p.props and p.props[0] == "LocalStop" and len(p.props) >= 5:
                    seconds = float(p.props[4]) / FBX_TICKS_PER_SECOND
        takes.append((name, seconds))
    return takes


def check_clip(path, expect, label):
    if not os.path.isfile(path):
        fail(path, label, "the build loads this clip and the file is not there")
        return None
    try:
        takes = fbx_takes(path)
    except Exception as exc:  # noqa: BLE001
        fail(path, label, "cannot read the FBX: %s" % exc)
        return None
    if not takes:
        fail(path, label, "the FBX has no AnimationStack, so it imports as a model with no clip")
        return None
    name, seconds = max(takes, key=lambda t: (t[1] or 0.0))
    if seconds is None:
        fail(path, label, "take %r has no LocalStop, so its length cannot be read" % name)
        return None
    if expect is None:
        ok(label)
        return (name, seconds)
    want_name = expect.get("take")
    want_seconds = expect.get("seconds")
    if want_name and want_name != name:
        fail(path, label, "the take is %r, the pinned expectation is %r" % (name, want_name))
    if want_seconds is not None and abs(seconds - want_seconds) > DURATION_TOLERANCE:
        fail(path, label, "the take runs %.3f s, the pinned expectation is %.3f s" % (seconds, want_seconds))
    ok(label)
    return (name, seconds)


# ---------------------------------------------------------------- what the build uses

def model_keys():
    path = os.path.join(ROOT, "Assets/Scripts/WeaponCatalog.cs")
    text = open(path, encoding="utf-8").read()
    keys = []
    for m in re.finditer(r'id\s*=\s*"([^"]+)"[^;]*?modelKey\s*=\s*"([^"]*)"', text):
        keys.append((m.group(1), m.group(2)))
    return keys


def main():
    update = "--update" in sys.argv[1:]
    manifest = {}
    if os.path.isfile(MANIFEST):
        manifest = json.load(open(MANIFEST, encoding="utf-8"))
    elif not update:
        fail(MANIFEST, "manifest", "missing; run --update once and commit the result")
    pinned = manifest.setdefault("clips", {})
    repin = {}

    # 1. every weapon the catalog names
    weapons_dir = os.path.join(ROOT, "Assets/StreamingAssets/Weapons")
    keys = model_keys()
    if not keys:
        fail("Assets/Scripts/WeaponCatalog.cs", "modelKey", "no id/modelKey pair found; the parse is stale, fix the script")
    seen = set()
    for wid, key in keys:
        if not key:
            continue
        seen.add(key)
        path = os.path.join(weapons_dir, key + ".glb")
        if not os.path.isfile(path):
            fail(path, wid, "WeaponCatalog modelKey %r has no file" % key)
            continue
        check_glb(path, [("Socket_Grip", "Socket_Hand")], ["Socket_Muzzle"], "weapon " + key)
    for extra in sorted(os.listdir(weapons_dir)):
        if extra.endswith(".glb") and extra[:-4] not in seen:
            print("note: %s is on disk but no weapon in the catalog uses it" % extra)

    # 2. the viewmodel build's own inputs.
    # The scene is NOT checked: FPArmsBuild.BuildAndroid creates Assets/FPArmsTest/FPArmsTest.unity
    # itself with Directory.CreateDirectory + EditorSceneManager.SaveScene. It is an output, and
    # demanding it on disk would fail every good build from a clean checkout.
    gun = os.path.join(ROOT, "Assets/Resources/ViewmodelTest/gun_rifle_ak47_akm.glb")
    if not os.path.isfile(gun):
        fail(gun, "FPArmsBuild", 'Resources.Load<GameObject>("ViewmodelTest/gun_rifle_ak47_akm")')
    else:
        check_glb(gun, [("Socket_Grip", "Socket_Hand")], ["Socket_Muzzle"], "viewmodel gun")
    for rel, why in [
        ("Assets/Resources/Models/Soldier/swat_guy_clean.fbx", "the soldier the clips retarget onto"),
        ("Assets/Resources/Hands/TT33/TT33_mobile.glb", "the hands mesh"),
        ("Assets/Resources/Models/ArmsTpl/Arms.fbx", "the arms rig"),
    ]:
        p = os.path.join(ROOT, rel)
        if not os.path.isfile(p):
            fail(p, "build input", why)
        else:
            ok(rel)

    # 3. the clips the build copies, and the fallbacks it can drop to
    clips = [
        ("Assets/Mixamo/Clips/rifle_idle.fbx", "FPArmsBuild.Clip(rifle_idle)"),
        ("Assets/Mixamo/Clips/firing_rifle.fbx", "FPArmsBuild.Clip(firing_rifle)"),
        ("Assets/Mixamo/Clips/reload.fbx", "FPArmsBuild.Clip(reload)"),
        ("Assets/Resources/Models/Anim/AbuSelim/abu_aim_idle.fbx", "FPArmsBuild.RifleFallback(0)"),
        ("Assets/Resources/Models/Anim/AbuSelim/abu_shoot_rifle.fbx", "FPArmsBuild.RifleFallback(1)"),
        ("Assets/Resources/Models/Anim/AbuSelim/abu_reload.fbx", "FPArmsBuild.RifleFallback(2)"),
    ]
    for rel, label in clips:
        p = os.path.join(ROOT, rel)
        got = check_clip(p, None if update else pinned.get(rel), label)
        if got is not None:
            repin[rel] = {"take": got[0], "seconds": round(got[1], 3)}

    if update:
        pinned.update(repin)
        manifest["clips"] = dict(sorted(pinned.items()))
        with open(MANIFEST, "w", encoding="utf-8") as f:
            json.dump(manifest, f, indent=2, sort_keys=True)
            f.write("\n")
        print("re-pinned %d clips into %s" % (len(repin), os.path.relpath(MANIFEST, ROOT)))

    for line in problems:
        print(line)
    if problems:
        print("\nASSET GATE FAILED: %d problem(s) in %d checks" % (len(problems), checks))
        return 1
    print("ASSET GATE PASSED: %d checks, %d weapon glb, %d clips pinned"
          % (checks, len(seen), len(pinned)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
