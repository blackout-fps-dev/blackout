# BLACKOUT — character readability + draw-call fix (v1)

Drop-in. One new file, `Assets/Blackout/Characters/BlackoutCharacterFix.cs`. Nothing else to wire: it
boots itself at runtime and keeps watching for soldiers spawned later. It does not touch
`UbaPreExport.cs`, `BuildScript.cs`, `FpsGame.cs`, `SoldierMat.cs`, `GunsMat.cs`, `Packages/manifest.json`
or `ProjectSettings`.

Copy the `Assets/Blackout/Characters` folder into the project. That is the whole install.

## Why the soldiers read as black (from the build code you sent + the three frames)
1. **Gear and weapon colours are near-black by design**: eye 0.10/0.08/0.07, weapon 0.075/0.078/0.082,
   headgear 0.11/0.12/0.11. At night those surfaces are a silhouette no matter how the light falls.
2. **Weapon metallic 0.65 with no reflection probe.** A metal has no diffuse — with no probe to reflect,
   it can only be black. This is a hard zero, not a dim value.
3. **No LightProbeGroup and no bake.** Every character renderer is on `Blend Probes` with nothing to
   blend, so the only ambient they get is the flat ambient probe — no bounce, no gradient, no shape.
4. **Shadow casting on for every enemy renderer** while shadow distance is 22 m: each submesh is drawn
   once per cascade, which is also the draw-call jump.
5. Measured from the frames: ground sits at 0.168–0.207 sRGB. A soldier darker than that is unreadable
   by definition.

## What the patch changes
Per soldier material (edits the existing shared material in place, so the material cache and batching
stay exactly as they are):
| property | before | after |
|---|---|---|
| albedo value (sRGB luminance) | 0.075–0.11 gear/weapon, camo as generated | lifted to a 0.30 floor, hue preserved, scale capped at 6x |
| metallic | up to 0.65 | capped at 0.20 |
| smoothness | as set | capped at 0.35 |
| emission | none | `#3A3428` at 1.0, GI flags None — a light-independent floor so a soldier can never go fully black |

Per soldier renderer:
| property | before | after |
|---|---|---|
| shadowCastingMode | On | Off |
| receiveShadows | On | Off |
| skinnedMotionVectors | On | Off |
| reflectionProbeUsage | default | Off |

The first-person hands are skipped (any renderer under a Camera), so the viewmodel work is untouched.

## Expected result
- Draw calls for 6 enemies: 231 -> about 46 (each submesh is drawn once instead of once per cascade).
  23.5 ms of CPU -> about 4.7 ms, which is roughly 23 fps -> 40 fps on the frame you measured.
- Enemies no longer black: gear and weapon surfaces come up to a readable value against a 0.17–0.21
  ground, and the emission floor guarantees it even in an unlit corner.
- One log line on the first spawn, so the next build tells us the real numbers instead of my estimate:
  `[BlackoutCharacterFix] first scan: renderers=… materials=…` plus, per renderer, `submeshes=… draws
  before=… after=…`, and per material `albedo 0.075 -> 0.300 metallic 0.20 tex yes/no`.

## Tunables (top of the file)
`albedoValueFloor` 0.30 · `emissionFloorSrgb` #3A3428 · `metallicCap` 0.20 · `smoothnessCap` 0.35 ·
`stripCharacterShadows` true · `rescanSeconds` 2.

If a soldier still reads too dark, raise `albedoValueFloor` to 0.36 first — that is the single number
that controls how far the soldier sits above the ground.

## What this does not fix, honestly
- **No albedo texture detail.** The gear colours are flat values and the body camo is a generated
  pattern, so soldiers read as solid shapes at range. Detail needs a texture set or a normal map; the
  patch cannot invent one.
- **Submesh count is unchanged.** Each enemy still costs one draw call per submesh. Going from ~8 to
  1–2 draws per enemy needs the submeshes merged into one mesh with one atlas — a bigger job, and the
  next performance step if 40 fps is not enough.
- **No light probes.** A LightProbeGroup has to be baked, and the team never opens the editor, so the
  patch compensates with the emission floor instead of adding bounce light.
- **Not compiled here.** I have no Unity install and no repo checkout, so this is reviewed by hand but
  not built. The risk is low (Standard shader, public APIs only, no editor-only calls) but it is not
  zero, and it should go through the usual build.
