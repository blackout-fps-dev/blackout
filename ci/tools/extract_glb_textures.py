#!/usr/bin/env python3
"""Pull the textures out of a .glb so Unity can compress them.

WHY. com.unity.cloud.gltfast imports the images inside a .glb as Texture2D sub-assets of the model.
A sub-asset has no TextureImporter and no platform format, so it ships at full resolution as raw
RGBA - the 241 MB apk carried 289 MB of textures and almost all of it was five .glb/.gltf models
(TT33 108 MB, the ACR 81 MB, AK74M 58 MB, AK47 22 MB, scene.gltf 21 MB), while the loose PNGs were
already ASTC and small.

WHAT THIS DOES. For every .glb it rewrites, in place, only the image entries: the bytes move out to
PNG/JPEG files beside the model and the JSON gets a relative "uri" instead of a bufferView. glTF
allows that, glTFast loads external images by URI, and Unity then imports those files as ordinary
textures that the ASTC pass can reach. Buffer views are left alone, so mesh and animation indices do
not shift. Nothing is deleted: every image is written out and still referenced.

  python3 ci/tools/extract_glb_textures.py Assets/Resources

Safe by construction: a file that does not parse is left exactly as it was, and the caller can see
which ones were rewritten in the log.
"""
import json, os, struct, sys

GLB_MAGIC = b'glTF'
CHUNK_JSON = 0x4E4F534A
CHUNK_BIN = 0x004E4942


def read_glb(path):
    b = open(path, 'rb').read()
    if b[:4] != GLB_MAGIC:
        raise ValueError('not a glb')
    version, length = struct.unpack('<II', b[4:12])
    if version != 2:
        raise ValueError('glb version %d' % version)
    off = 12
    js = None
    binc = None
    while off < length:
        clen, ctype = struct.unpack('<II', b[off:off + 8])
        data = b[off + 8:off + 8 + clen]
        if ctype == CHUNK_JSON:
            js = json.loads(data.decode('utf-8'))
        elif ctype == CHUNK_BIN:
            binc = data
        off += 8 + clen + ((4 - clen % 4) % 4 if clen % 4 else 0)
    if js is None:
        raise ValueError('no json chunk')
    return js, binc


def write_glb(path, js, binc):
    jb = json.dumps(js, separators=(',', ':')).encode('utf-8')
    jb += b' ' * ((4 - len(jb) % 4) % 4)
    chunks = [struct.pack('<II', len(jb), CHUNK_JSON) + jb]
    if binc is not None:
        bb = binc + b'\x00' * ((4 - len(binc) % 4) % 4)
        chunks.append(struct.pack('<II', len(bb), CHUNK_BIN) + bb)
    body = b''.join(chunks)
    open(path, 'wb').write(struct.pack('<I', 0x46546C67) + struct.pack('<II', 2, 12 + len(body)) + body)


def extract(path):
    js, binc = read_glb(path)
    images = js.get('images') or []
    if not images:
        return 0
    base = os.path.dirname(path)
    stem = os.path.splitext(os.path.basename(path))[0]
    views = js.get('bufferViews') or []
    moved = 0
    for i, img in enumerate(images):
        if 'uri' in img or 'bufferView' not in img:
            continue
        bv = views[img['bufferView']]
        start = bv.get('byteOffset', 0)
        blob = binc[start:start + bv['byteLength']]
        mime = img.get('mimeType', 'image/png')
        ext = '.jpg' if 'jpeg' in mime else '.png'
        name = '%s_tex_%02d%s' % (stem, i, ext)
        out = os.path.join(base, name)
        open(out, 'wb').write(blob)
        img.pop('bufferView', None)
        img['uri'] = name
        moved += 1
    if moved:
        write_glb(path, js, binc)
    return moved


def main():
    roots = sys.argv[1:] or ['Assets/Resources']
    total_files = total_images = failed = 0
    for root in roots:
        for dirpath, _, files in os.walk(root):
            for f in files:
                if not f.lower().endswith('.glb'):
                    continue
                p = os.path.join(dirpath, f)
                try:
                    n = extract(p)
                    if n:
                        total_files += 1
                        total_images += n
                        print('GLBTEX %s: %d images out' % (p, n))
                except Exception as e:
                    failed += 1
                    print('GLBTEX %s: left alone (%s)' % (p, e))
    print('GLBTEX done: %d models, %d images externalised, %d left alone' % (total_files, total_images, failed))


if __name__ == '__main__':
    main()
