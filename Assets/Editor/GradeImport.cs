using UnityEditor;
using UnityEngine;

// The grade's LUT is a data strip, and this project does not commit .meta files, so every build machine
// picks its own import settings for it. Two of those settings break the look silently:
//  - sRGB on: the strip is a table, not a picture, and a gamma decode turns every value in it;
//  - any compression: a 1024x32 strip compressed to DXT is four texels of bleed per block, and the LUT is
//    sampled bilinearly across slices.
// Both are pinned here on every build and printed, so the build log says what the table really became.
public static class GradeImport
{
    const string Lut = "Assets/Resources/Grade/BLACKOUT_LUT_BF3Metro_32.png";

    public static void Run()
    {
        var ti = AssetImporter.GetAtPath(Lut) as TextureImporter;
        if (ti == null) { Debug.LogWarning("GRADEIMPORT: no importer for " + Lut + " (file missing?)"); return; }
        bool dirty = false;
        if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
        if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
        if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
        if (ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; }          // a table, not a picture
        if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; dirty = true; }
        if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
        if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; dirty = true; }
        if (ti.alphaSource != TextureImporterAlphaSource.None) { ti.alphaSource = TextureImporterAlphaSource.None; dirty = true; }
        if (ti.maxTextureSize < 1024) { ti.maxTextureSize = 1024; dirty = true; }   // 1024x32: the width must survive
        if (dirty) ti.SaveAndReimport();
        Debug.Log("GRADEIMPORT: " + Lut + " type " + ti.textureType + " compression " + ti.textureCompression
            + " mips " + ti.mipmapEnabled + " srgb " + ti.sRGBTexture + " wrap " + ti.wrapMode
            + " filter " + ti.filterMode + " max " + ti.maxTextureSize + (dirty ? " (changed)" : " (already set)"));
    }
}
