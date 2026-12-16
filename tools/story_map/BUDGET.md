# Story map draw budget

What a map costs, measured from `Assets/Resources/Story/<id>.json` with
`tools/story_map/budget.py`. Nothing here is an engine measurement: no Unity runs in the tool
box, so these are the numbers the data implies through MapKit's own batching rule. The in-game
frame counter is what confirms them.

## The floor

**Build floor: Helio G88** (Mali-G52 MC2 at 1 GHz, 2xA75 at 2.0 GHz + 6xA55, 12 nm). Mohamed set
the target as "Snapdragon 6 and MediaTek G88 and above", so the weakest device is the budget, not
his phone.

- GFXBench 5.0 Aztec Ruins Normal Tier offscreen on a Helio G88: ~8.9-9.7 fps at 1080p
  (notebookcheck GPU/SoC pages, Helio G88 rows). Manhattan 3.1 offscreen: ~16 fps.
- Real games on the same chip for scale: PUBG Mobile Smooth ~39-46 fps, Diablo Immortal ~25-31,
  Genshin ~20-25 (notebookcheck game tables, unite4buy).

**Ceiling per map at 30 fps on G88:** 120 draw calls in view, 120k triangles in view, 4 live point
lights. Colliders are not a frame-time cost (static BoxColliders sit in the broadphase and are
never ticked); the 1,027 solid boxes in Raml Station are a build-time and memory figure, not a
per-frame one, and the earlier 800 line was the wrong shape of limit. His V70 FE (Dimensity 7360-Turbo, Mali-G615 MC2, 8 GB) has roughly three
times that headroom, so the same map should sit at about a third of the GPU load there.

## How the numbers are produced

- `MapKit.Box` turns one box into 6 quads: 24 verts, 12 tris.
- Boxes are batched into one mesh per (material key, `MapKit.Chunk` cell). A group is one draw call
  whenever its cell is inside the frustum, so the cell size sets the floor a map can reach.
- `budget.py` walks the map's own capture route at eye height (1.6 m) with the game's 65 degree
  vertical FOV and 20:9, counts the groups whose bounds survive the frustum, and assumes **no
  occlusion culling** - the worst case for that viewpoint. The 150 m far plane is the game's own
  (`FpsGame.cs`: `c.farClipPlane = 150f`, and `viewDist * 1.25` when the player changes view
  distance); a longer view distance in the settings raises every number here.

## Chunk 16 m -> 32 m (MapKit.Chunk)

Same geometry, same materials, only the batching cell changed.

| map | groups | in view 16 m (med/p90/max) | in view 32 m (med/p90/max) |
|---|---|---|---|
| alex_raml (Raml Station) | 3321 -> 1676 | 365 / 553 / 596 | **180 / 247 / 277** |
| ostervik_underground | 415 -> 242 | 126 / 320 / 371 | **63 / 163 / 205** |
| wadi_al_ramad | 274 -> 182 | 21 / 37 / 41 | **14 / 23 / 31** |

## The textured atlas (story/atlas)

`tools/story_map/build_atlas.py` packs the project's own texture set (`Assets/Resources/Tex`,
color+normal pairs) into two 2048x2048 sheets and publishes the rectangle each family occupies in
`Assets/Resources/Story/map_atlas.json`. `Blackout/MapAtlas` samples the sheet with the family's
rectangle carried in UV2, the tiling carried in UV0 and the tint in the vertex colour, so the whole
map rides one material.

| family | sheet | family | sheet |
|---|---|---|---|
| Concrete | Concrete034 | Asphalt | Asphalt031 |
| Concrete2 | Concrete031 | Wood | Concrete047A (no wood sheet exists - flagged) |
| Plaster | PaintedPlaster017 | Roof | Plaster003 |
| Brick | Bricks105 | TileFloor | Tiles074 |
| Metal | DiamondPlate009 | TileWall | Tiles138 |

Flat (no sheet in the set, they sample one white region): Glass, Dark, Leaf, Scorch. `Lamp#` heads
keep their own emissive material.

Each sheet is normalised so its mean luminance lands on 0.80, which is the brightness the old flat
path used, so a textured wall reads at the same overall brightness the flat colour did with the
sheet's detail on top.

Two things that had to be right and were not, first time:

- **Region Y is flipped.** Image rows run top-down, UV rows run bottom-up; the table is in UV space.
  Without the flip every wall sampled the empty part of the sheet and the map rendered near black.
- **Mip selection.** The folded UV jumps a whole region at every tile seam, so the hardware's own
  derivative asks for the top mip, which is the average of the sheet - mostly the empty space between
  regions. The shader takes derivatives of the unfolded tiling and samples with `tex2Dgrad`.

Import settings: colour sheet = plain sRGB, mips on, bilinear, clamp. Normal sheet = Texture Type
**Normal map**, sRGB off, mips on, bilinear, clamp. If the normal sheet cannot be imported that way,
set `_UseNormalMap` to 0 and the surface lights flat instead of lighting wrong.

## The flat-colour atlas (superseded)

A story map dresses itself with tinted keys (`Concrete#B5AE9E`), and every tint used to be its own
material - so a cell carried five or six of them. All tinted keys now share one material and one
256-texel strip, and each box samples the single texel holding its colour at a constant UV. Untinted
keys, any tinted key whose base carries a registered texture (BuildingMap's `Wall#B9AE95` over the
Wall texture), and `Lamp#` heads (emissive) keep their own material, so those maps are untouched. A
story map registers no textures at all, so it is fully atlased.

| map | groups | in view before (med/p90/max) | in view after (med/p90/max) |
|---|---|---|---|
| alex_raml | 1676 -> 248 | 180 / 247 / 277 | **20 / 25 / 33** |
| ostervik_underground | 242 -> 79 | 63 / 163 / 205 | **22 / 42 / 58** |
| wadi_al_ramad | 182 -> 97 | 14 / 23 / 31 | **5 / 9 / 12** |

Colour is unchanged by construction: the texel holds exactly the value the material carried (the same
tint scaled by the same 0.80), the material's own colour is white so the shader multiply returns it,
the UV is constant and the filter is Point, so no filtering or wrapping can touch it. A flat colour
had no tiling to lose. `budget.py` models the same rule (`ATLAS=0` reproduces the old figures).

## Per map, at 32 m

| map | boxes | solid | tris total | tris in view p90 | G88 verdict, before atlas | after atlas |
|---|---|---|---|---|---|---|
| alex_raml | 12,697 | 1,027 | 152,364 | 25k | 247 p90 vs 120: over, 2x | **25 p90: inside, 5x margin** |
| ostervik_underground | 998 | 496 | 11,976 | 8k | 163 p90: over at p90 | **42 p90: inside** |
| wadi_al_ramad | 536 | 339 | 6,432 | 1k | 23 p90: inside | **9 p90: inside** |

Triangles are not the problem anywhere (25k in view at worst). Draw calls are, and the reason is
material switches inside a cell: Raml Station carries 65 material keys over 668 cells at 16 m.

## What moves the draw-call count (and what does not)

Measured, same route, same data:

| lever | alex_raml in view (med/p90/max) | ostervik | wadi |
|---|---|---|---|
| 32 m, keys as they are (today) | 180 / 247 / 277 | 63 / 163 / 205 | 14 / 23 / 31 |
| 48 m, keys as they are | 97 / 147 / 179 | 44 / 115 / 149 | 12 / 19 / 27 |
| 64 m, keys as they are | 68 / 99 / 126 | 23 / 81 / 101 | 10 / 16 / 24 |
| 32 m, one atlas material | 10 / 13 / 15 | 5 / 11 / 19 | 4 / 8 / 10 |
| 16 m, one atlas material | 51 / 73 / 79 | 27 / 58 / 72 | 10 / 17 / 20 |

- **Cell size** is the cheap lever but it stops being usable before the budget is met: 64 m cells
  would put Raml Station at 99 p90, and a 64 m culling cell in a street 12 m wide pops whole blocks
  in and out of view.
- **A material atlas** (all map materials into one atlas, tint in vertex colour) is the lever that
  actually closes it: 13 p90 at 32 m on Raml Station. It needs the MapKit material path changed.
- **LOD for distant buildings does not help here.** Batching is per material per cell, so a
  simplified building still costs a group: LOD cuts triangles, and triangles are already 25k.
- **Occlusion culling** is the one build-side lever: a street canyon hides most frustum-positive
  cells. Baking it (Unity Umbra) typically removes 40-60% of them, which would take Raml Station
  from 247 to somewhere near the ceiling without touching the data.

Two things this file cannot measure and does not claim:

- **Fill rate.** A 1080p phone at 30 fps with a city of overdraw is the likelier 30 fps risk than
  120 draw calls. It needs a render-scale setting and the in-game counter.
- **Baked lighting.** The 8-light pool is the realtime ceiling as ordered; at the G88 floor the
  number is 4. The other authored lights (70 in Raml Station, 76 in Ostervik) are simply off.
  Making them read as lit needs a lightmap bake, an editor/build-side step, not data.
