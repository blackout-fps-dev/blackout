# BLACKOUT — grade variants on top of the BF3 Metro measurement

Three LUTs, one format (1024x32 PNG, 32 slices of 32x32, slice = blue left to right, x = red, y = green with green 0 on the bottom row; Texture Shape 3D, sRGB OFF, Clamp, Bilinear, no mips, no compression).

| file | what it is |
|---|---|
| BLACKOUT_LUT_MetroMeasured_32.png | the measured BF3 look (cyan). Same bytes as the earlier BLACKOUT_LUT_BF3Metro_32.png |
| BLACKOUT_LUT_MetroDarkWarmLean_32.png | darker + a little warm, still low chroma |
| BLACKOUT_LUT_MetroDarkWarm_32.png | darker + a full red lean |

## Measured on the same frame, same lighting stand-in
| metric | BF3 reference | measured | lean | full warm |
|---|---|---|---|---|
| shadow band hue / sat | 209 / 0.87 | 202 / 0.74 | 19 / 0.24 | 8 / 0.52 |
| mid band hue / sat | 198 / 0.73 | 199 / 0.69 | 27 / 0.24 | 22 / 0.46 |
| high band hue / sat | 196 / 0.41 | 197 / 0.43 | 38 / 0.18 | 33 / 0.30 |
| brightest 0.5% hue / sat | 196 / 0.22 | 191 / 0.30 | 43 / 0.14 | 36 / 0.23 |
| cool pixels % | 81.6 | 96.9 | 0.0 | 0.0 |
| warm pixels % | 0.45 | 0.0 | 90.0 | 80.3 |
| luminance p1 / median / p99 | 0.010 / 0.178 / 0.559 | 0.009 / 0.214 / 0.508 | 0.010 / 0.210 / 0.460 | 0.008 / 0.159 / 0.414 |
| lamp-to-shadow hue gap | 12.6 deg | 11.2 deg | 23.6 deg | 28.1 deg |

## Slider values per variant (PPv2 Color Grading)
| setting | measured | lean | full warm |
|---|---|---|---|
| Post-exposure | -0.35 | -0.55 | -0.65 |
| White Balance Temperature | -14 | +6 | +18 |
| White Balance Tint | +5 | +3 | +2 |
| Color Filter | 0.90 / 0.99 / 1.00 | 1.02 / 0.97 / 0.90 | 1.04 / 0.94 / 0.84 |
| Contrast | 14 | 16 | 18 |
| Saturation | -16 | -12 | -10 |
| Shadows (lift) | #7FC8EA @ 22 | #5C3A2A @ 16 | #5C1E0C @ 26 |
| Midtones (gamma) | #A9DCEC @ 18 | #8A6A50 @ 18 | #8C3C1A @ 22 |
| Highlights (gain) | #F4EFE2 @ 8 | #FFE2C0 @ 10 | #FFD9A8 @ 12 |
| Channel Mixer R out | +4 / -3 / -1 | +7 / -4 / -3 | +11 / -5 / -6 |
| Channel Mixer G out | -2 / +3 / -1 | -1 / +2 / -1 | -1 / +2 / -1 |
| Channel Mixer B out | -4 / +2 / +4 | -5 / +2 / +3 | -7 / +1 / +6 |
| Master curve | (0,0.020)(0.12,0.100)(0.50,0.505)(1,0.880) | (0,0.014)(0.12,0.088)(0.50,0.482)(1,0.862) | (0,0.010)(0.12,0.078)(0.50,0.455)(1,0.845) |

Bloom, vignette, grain, fog, ambient and light values do not change between variants.

## Where the warm variants break the reference
1. The reference's defining statistic inverts: 81.6% cool and 0.45% warm becomes 0% cool and 80-90% warm. That is not a darker BF3, it is a different film stock.
2. Shadow band rotates 209 deg to 19 deg (lean) or 8 deg (full), 190-201 deg. The darkest quarter of every surface stops being blue.
3. Highlight band rotates 196 deg to 38/33 deg. In the reference the lamp is 12.6 deg cooler than the shadows; here it is 23.6-28.1 deg warmer. Lamps still separate from the wall, so they still read as light sources, but the cool-ambient-against-warm-lamp contrast is gone and bloom has to carry it.
4. Sky and sea go warm. Moonlight is cool, so on a night exterior this reads as fire, dust or a burning city rather than night.
5. Tone structure survives: black crush, rolled highlights and the p99 range stay in the reference's family. The lean variant keeps the reference's median brightness (0.21 vs 0.18) and is darker only in the highlights; the full warm variant also pulls the median down (0.16), which is the real lean toward black.
