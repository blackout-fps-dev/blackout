THE GRADE'S LUT

ACTIVE - this is the one the build loads:
  BLACKOUT_LUT_MetroDarkWarmLean_32.png
  MetroGrade.ApplyLut() loads it as "Grade/BLACKOUT_LUT_MetroDarkWarmLean_32".
  GradeImport.cs pins its import settings on every build (sRGB off, uncompressed, no mips,
  clamp, bilinear, alpha none, max size 1024) and prints what it became.

  Format: 1024x32 PNG, 32 slices of 32x32. Slice index is blue left to right, x is red,
  y is green with green 0 on the bottom row. Width must equal height squared, which is what
  the LDR grading path reads.

NOT ACTIVE - kept so the look can be switched back without a rebuild of the table:
  Assets/GradeAlternates/BLACKOUT_LUT_MetroMeasured_32.png    the measured BF3 cyan look
  Assets/GradeAlternates/BLACKOUT_LUT_MetroDarkWarm_32.png    darker with a full red lean
  plus the .cube form of each and the two grading specs (.md).

  They sit outside Resources on purpose: a LUT that is not loaded should not cost the
  build any bytes. To switch back, copy the strip into this folder and change the one path
  in MetroGrade.ApplyLut(), and the slider numbers from the spec table in
  BLACKOUT_BF3Metro_Grade_variants.md.
