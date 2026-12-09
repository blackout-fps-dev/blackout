LIMINALPROPS - FREE TT-33 PISTOL - MOBILE BUILD
================================================
Prepared 2026-12-09 from the official free pack:
https://liminalprops.itch.io/free-animated-tt-33-pistol-hd-pbr-fps-weapon-with-arms

WHAT CHANGED FROM THE ORIGINAL
------------------------------
Only the texture resolution. Every image map was resized to a maximum of
1024 px per side (originals were 2048 / 4096) and re-encoded as JPEG q85.
Geometry, rig, skin weights, materials and all 8 animation clips are
byte-for-byte the originals.

  original TT33.glb  70,748,372 bytes (27 PNG maps, 66.1 MB of textures)
  this TT33_mobile.glb 7,439,672 bytes (27 JPEG maps, 7.2 MB of buffers)

FILES
-----
TT33_mobile.glb    glTF 2.0 binary, all 27 textures embedded, 8 named animations
Sound_Effects/     5 WAV Foley files + timings.csv (reload sync table)
LICENSE.txt        LiminalProps licence (commercial use OK, no reselling raw files)
CREDITS.txt        Source and licence summary, including the substitute note

CONTENTS
--------
8 animations: Equip, Idle, Fire, Aim_In, Aim_Idle, Aim_Fire, Aim_Out, Reload_Full
Meshes: full TT-33 (slide, barrel, frame, trigger, mag, hammer, sights...) plus
rigged first-person arms with gloves and sleeves (HandL/R, GloveL/R, SleeveL/R)
Skins: 2 (arms rig + weapon rig)
Triangles: 92,406    Vertices: 68,092    Materials: 14    Draw calls: 45

VALIDATION
----------
Khronos glTF Validator: 0 errors (34 warnings, all "tangent space will be
generated at runtime" and "unused TEXCOORD", present in the original file too).
Unity: import with the glTFast package (com.unity.cloud.gltfast).
