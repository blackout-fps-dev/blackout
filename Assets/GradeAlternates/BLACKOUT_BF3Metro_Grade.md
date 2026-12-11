# BLACKOUT — BF3 Operation Metro grade
Measured, not guessed. Source: 3 interior frames (r_010, r_030, r_050) + the 14-tile contact sheet.

## What the reference actually is
- Monochrome cyan-teal. 70–89% of pixels are cool (blue > red by 15%+); only 0.1–5% are warm, and those are the sodium lamps.
- Shadow band hue 203–227°, saturation 0.80–0.97. Mid band hue 194–203°, sat 0.64–0.97.
- Highlights are desaturated cyan-white: high band sat 0.40, brightest 0.5% sat 0.15, hue 185–202.
- Exposure is low and the black is crushed: p1 luminance 0.00–0.02, median 0.09–0.22, p99 0.34–0.57. Nothing in frame reaches white except lamps.

## Our frame after the grade vs the reference (same bands, measured)
| band | reference hue/sat | ours hue/sat |
|---|---|---|
| shadow | 208.9° / 0.87 | 200.1° / 0.77 |
| mid | 198.3° / 0.73 | 198.4° / 0.66 |
| high | 196.4° / 0.41 | 195.0° / 0.29 |
| luminance p1 / med / p99 | 0.010 / 0.178 / 0.559 | 0.006 / 0.223 / 0.532 |

## LUT file
`BLACKOUT_LUT_BF3Metro_32.png` — 1024x32 PNG, 32 slices of 32x32, slice index = blue (left to right), x = red, y = green with green 0 at the bottom row.
Import in Unity: Texture Type Default, **Texture Shape 3D** (32x32x32), **sRGB OFF**, Alpha Source None, Wrap Clamp, Filter Bilinear, Mip Maps off, Max Size 1024, Compression None.
`BLACKOUT_LUT_BF3Metro_32.cube` is the same table in portable form (32^3, red fastest) if the strip ever needs rebuilding in another tool.
The LUT is authored as a display-domain (0–1 sRGB) map. If it comes out wrong in HDR grading mode, switch Color Grading to LDR + Tonemapper None, or drop Contribution to 0.6.

## Post Processing Stack v2 — exact values
| setting | value |
|---|---|
| Color Grading → Grading Mode | High Definition Range |
| Tonemapping | ACES (Neutral is the fallback if ACES crushes) |
| Post-exposure | -0.35 |
| Contrast | 14 |
| Color Filter | 0.90 / 0.99 / 1.00 |
| Saturation | -16 |
| White Balance | Temperature -14, Tint +5 |
| Channel Mixer (percent) | R out +4 / -3 / -1 · G out -2 / +3 / -1 · B out -4 / +2 / +4 |
| Shadows wheel | #7FC8EA, 22 |
| Midtones wheel | #A9DCEC, 18 |
| Highlights wheel | #F4EFE2, 8 |
| Master curve points | (0.00, 0.020) (0.12, 0.100) (0.50, 0.505) (1.00, 0.880) |
| Lookup Texture | BLACKOUT_LUT_BF3Metro_32, contribution 1.0 |
| Bloom → Intensity | 0.55 |
| Bloom → Threshold | 0.95 |
| Bloom → Scatter | 0.70 |
| Bloom → Tint | #FFF3E2 |
| Bloom → Fast Mode / Anamorphic | on / off |
| Vignette → Intensity | 0.38 |
| Vignette → Smoothness | 0.42 |
| Vignette → Roundness | 1.0 |
| Vignette → Color | #05070A |
| Grain → Intensity / Size | 0.15 / 1.0, Colored off |
| Post Process Layer → Dithering | on (needed: the teal gradient bands on 8-bit) |

## Unity built-in lighting — exact values
| setting | value |
|---|---|
| Ambient Source | Trilight |
| Ambient Sky / Equator / Ground | #24333F / #182430 / #0A0E12 |
| Environment Reflections | Custom dark cubemap, intensity 0.30 |
| Fog | on, Exponential Squared, #2C4450 |
| Fog Density | 0.018 street, 0.032 metro interior |
| Camera Clear | Solid Color #101820, Far 140 |
| Moon directional | intensity 0.10, #6E8FA8, soft shadows 1024, distance 40 |
| Practical lamp point lights | intensity 1.6, range 7, #FFC98A, shadows off except one per room |
| Lamp emissive | 4.0 HDR on the lamp mesh only (this is what bloom picks up) |
| Pixel Light Count | 4 |
| Realtime GI / Baked GI | off / on, lightmaps only |

## Light shafts — not a PPSv2 effect
Cards, not volumetrics: one additive quad per shaft, soft vertical gradient with noise, Blend One One, ZWrite off, depth test on. 4–10 per room, fill-rate only, about 0.05 ms each. A real half-res radial blur is 0.7–1.1 ms at 720p on a mid Android and only worth it for a hero shot.

## Phone limits (22–38 FPS = 26–45 ms per frame, 720p render target)
| effect | cost | verdict |
|---|---|---|
| Bloom (PPSv2, fast mode) | 0.9–1.4 ms | keep |
| Color grading + LUT | 0.3–0.5 ms | keep |
| Vignette + grain + dither | 0.2 ms | keep |
| ACES tonemap | 0.15 ms | keep |
| SSAO | 1.6–3.0 ms | cut, bake AO into vertex colour / lightmaps |
| Screen-space reflections | 2.5–4.0 ms | cut, reflection probe + fake wet-road specular |
| Real volumetric shafts | 2.5–5.0 ms | cut, use cards |
| Motion blur | 0.6–1.0 ms | cut (also hurts readability at 22 fps) |
| Depth of field | 0.8–1.5 ms | cut |
| Contact shadows | 0.5–1.0 ms | cut |

Recommended post stack: about 1.6–2.2 ms at 720p, 5–8% of a 26 ms frame.
What cannot be matched at all: BF3 runs deferred with roughly twenty dynamic lights per room. On mobile cap at 4–6 realtime point lights per object and bake the rest. The look survives it because the reference is nearly monochrome — the colour comes from the grade, not from the lights.
