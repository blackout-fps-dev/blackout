using UnityEditor;
using UnityEngine;

// The grade's LUT is a data strip, and this project does not commit .meta files, so every build machine
// picks its own import settings for it. Two of those settings break the look silently:
//  - sRGB on: the strip is a table, not a picture, and a gamma decode turns every value in it;
//  - any compression: a 1024x32 strip compressed to DXT is four texels of bleed per block, and the LUT is
//    sampled bilinearly across slices.
// Both are pinned here on every build and printed, so the build log says what the table really became.
// The alternates are pinned too. They are not loaded, but a strip whose settings drift is a look that
// changes with no code change, and the point of keeping them is that switching back is one line.
public static class GradeImport
{
    // the strip MetroGrade.ApplyLut() loads
    const string Lut = "Assets/Resources/Grade/BLACKOUT_LUT_MetroDarkWarmLean_32.png";

    static readonly string[] Kept =
    {
        "Assets/GradeAlternates/BLACKOUT_LUT_MetroMeasured_32.png",
        "Assets/GradeAlternates/BLACKOUT_LUT_MetroDarkWarm_32.png",
    };

    public static void Run()
    {
        Pin(Lut, true);
        foreach (var a in Kept) Pin(a, false);
    }

    static void Pin(string path, bool loud)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null)
        {
            if (loud) Debug.LogWarning("GRADEIMPORT: no importer for " + path + " (file missing?)");
            else Debug.Log("GRADEIMPORT: alternate not in the tree: " + path);
            return;
        }
        bool dirty = false;
        if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
        if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
        if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
        if (ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; }          // a table, not a picture
        if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; dirty = true; }
        if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
        if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; dirty = true; }
        if (ti.alphaSource != TextureImporterAlphaSource.None) { ti.alphaSource = TextureImporterAlphaSource.None; dirty = true; }
        // 1024x32: the width has to survive, and the strip has to be readable so a build machine that
        // still hands back a halved copy can be rebuilt into a valid one at load (MetroGrade.ApplyLut).
        if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; dirty = true; }
        if (!ti.isReadable) { ti.isReadable = true; dirty = true; }
        if (dirty) ti.SaveAndReimport();
        Debug.Log("GRADEIMPORT: " + (loud ? "ACTIVE " : "kept ") + path + " type " + ti.textureType + " compression " + ti.textureCompression
            + " mips " + ti.mipmapEnabled + " srgb " + ti.sRGBTexture + " wrap " + ti.wrapMode
            + " filter " + ti.filterMode + " max " + ti.maxTextureSize + (dirty ? " (changed)" : " (already set)"));
    }
}
