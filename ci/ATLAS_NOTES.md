# The map atlas: what it is for, what it does today, and where to start

State at the end of the night of 16-17 Dec 2026: **the atlas is off by default**. `MapKit.AtlasEnabled`
is false, and the per-key materials are what ships. This note exists so the atlas can be picked up as
its own piece of work instead of being rediscovered.

## What it is meant to do

One material for the whole city instead of one per wall family. Every box carries, per vertex, its
world-space tiling in UV0, its family's rectangle in the sheet in UV1, and the key's tint in the vertex
colour. `Assets/Resources/Shaders/MapAtlas.shader` samples the sheet inside that rectangle. The sheet is
`Assets/Resources/Tex/MapAtlasColor.png` (2048x2048) and its normal counterpart, with the rectangles in
`Assets/Resources/Story/map_atlas.json`.

## What it actually does

Same map, same camera, same run settings:

| | renderers | submeshes | frame |
|---|---|---|---|
| atlas on | 307 | 30 | one flat colour, std 3.26, mean 223 |
| atlas off | 1,759 | 282 | a lit wall, a hard-edged shadow, a stone column with texture, std 77.32 |

The atlas path is not merely shading wrong: it loses most of the map's geometry. That is the first thing
to chase, and it is not a shader question.

## What was found and fixed on the way (all still in the tree)

1. **The sheet was being imported at 512.** `BuildScript.CompressTextures()` caps every texture under
   `Assets/Resources` at 512 and runs after `AtlasImport`. The log showed the same sheet landing 2048 at
   import and 512 forty seconds later. Both `CompressTextures` and `LeanPrep` now skip `mapatlas`.
   Verified: `SHOTS: env atlas: sheet MapAtlasColor 2048x2048`.
2. **The sheet was loaded under the quality preset's mip limit.** `FpsSettings.texLimit` sets
   `QualitySettings.globalTextureMipmapLimit`, so a 2048 sheet arrives as 1024 or 512 depending on the
   preset. `MapKit.LoadAtlas` now resets the limit around the load, and the env capture resets it for the
   frame and logs the change.
3. **The rectangle was declared as `float4 uv2_Region`.** Unity's surface compiler binds a second UV
   channel only to a field named `uv2_<sampler>`, so the rectangle arrived as zero and every surface
   sampled one texel. It is now `uv2_RegionTex` with an unused `_RegionTex` sampler to anchor the name.
4. **The sheet was unreadable**, so the pixel probe could only say "unreadable (UnityException)".
   `AtlasImport` now sets Read/Write and logs the size that actually landed.

## The measurement that matters, and where to start

With all four fixes in place the frame was still one flat colour. A one-run diagnostic shader that
painted `frac(uv0).xy` and `uv2` straight into the albedo produced **no pattern at all** - the same flat
grey - which means the atlas surfaces were not being drawn in that frame, so the remaining fault is in
the geometry path, not in the shading.

Start with `MapKit.Flush()` and the grouping above it:

- `AtlasGroups` reached 11,905 while the frame reported 307 renderers: the counter is per box, but the
  ratio is worth checking against the number of meshes actually created.
- `Flush()` only writes UV1 and vertex colours when `d.col.Count > 0`; if a group ever has vertices and
  no colours, that mesh gets no rectangle and no tint.
- The group key is `"atlas|" + cx + "|" + cz` where `cx = floor(x / Chunk)`: confirm the key is unique
  per chunk and that no second `Flush()` clears `md` before the meshes are created.

The env capture now prints the renderers and materials within 12 m of the lens
(`SHOTS: env surf <i> <name> <dist>m mat <material> shader <shader> inside yes/no`), which names
whatever fills a frame. That is the fastest way to see what the atlas path actually drew.

## How to turn it back on for one run

`MapKit.AtlasEnabled = true`, or put the word `atlas` in `Assets/Resources/Story/capture_flags.txt`.
The capture flags file needs no workflow input, which matters because `walk.yml` has none for it.
