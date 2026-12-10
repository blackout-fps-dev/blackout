using UnityEditor;
using UnityEngine;

// The arms and rifle colour maps are the viewmodel's albedo, and that surface is the one that kept coming
// back white on the phone. Compression is the import setting that can turn a map which loads on the desktop
// into something a device cannot sample, and this project does not commit .meta files, so every build
// machine generates whatever it happens to pick. The settings the viewmodel needs are pinned here, on every
// build, and each one is printed so the build log says what the textures really became.
//
// The normal map is imported as a normal map and kept out of sRGB, because a normal map read as colour is
// worse than no normal map at all. The metallic/roughness and specular maps are data, so they are linear.
public static class HandsTextureImport
{
    const string Dir = "Assets/Resources/Hands/AK74M/textures/";

    static readonly string[] Base = { "arms_baseColor.png", "ak74m_baseColor.png" };
    static readonly string[] Normal = { "arms_normal.png", "ak74m_normal.png" };
    static readonly string[] Data = { "arms_metallicRoughness.png", "ak74m_metallicRoughness.png", "ak74m_specularf0.png" };

    public static void Run()
    {
        int n = 0;
        foreach (var f in Base) n += One(Dir + f, TextureImporterType.Default, true);
        foreach (var f in Normal) n += One(Dir + f, TextureImporterType.NormalMap, false);
        foreach (var f in Data) n += One(Dir + f, TextureImporterType.Default, false);
        Debug.Log("HANDSTEX: viewmodel maps pinned, " + n + " reimported");
    }

    static int One(string path, TextureImporterType type, bool srgb)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { Debug.LogWarning("HANDSTEX: no importer for " + path + " (file missing?)"); return 0; }
        bool dirty = false;
        if (ti.textureType != type) { ti.textureType = type; dirty = true; }
        if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
        if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
        if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; dirty = true; }
        if (ti.sRGBTexture != srgb) { ti.sRGBTexture = srgb; dirty = true; }
        if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; dirty = true; }
        if (dirty) ti.SaveAndReimport();
        Debug.Log("HANDSTEX: " + path + " type " + ti.textureType + " compression " + ti.textureCompression
            + " mips " + ti.mipmapEnabled + " npot " + ti.npotScale + " srgb " + ti.sRGBTexture
            + " max " + ti.maxTextureSize + (dirty ? " (changed)" : " (already set)"));
        return dirty ? 1 : 0;
    }
}
