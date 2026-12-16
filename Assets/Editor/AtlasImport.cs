using UnityEditor;
using UnityEngine;

// THE TWO SHEETS HAVE TO BE IMPORTED AS WHAT THEY ARE. Neither ships a .meta, so Unity would import the
// normal sheet as a plain sRGB texture: the shader would then read colours where it expects vectors and
// the whole map lights wrong. Colour sheet: plain sRGB, mips, bilinear, clamp. Normal sheet: Texture Type
// Normal map, sRGB off, mips, bilinear, clamp. If the editor refuses the normal type the shader is told to
// light flat, which is wrong-looking but honest, instead of lighting wrong.
public static class AtlasImport
{
    const string Color = "Assets/Resources/Tex/MapAtlasColor.png";
    const string Normal = "Assets/Resources/Tex/MapAtlasNormal.png";

    public static string Run()
    {
        int done = 0;
        done += One(Color, false);
        bool normalOk = One(Normal, true) > 0;
        Debug.Log("ATLAS IMPORT colour " + (AssetImporter.GetAtPath(Color) != null ? "ok" : "missing")
                  + " normal " + (normalOk ? "normal map, sRGB off" : "FAILED, lighting flat"));
        return "atlas import " + done + " sheet(s), normal " + (normalOk ? "on" : "off");
    }

    static int One(string path, bool normalMap)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { Debug.LogWarning("ATLAS IMPORT no importer for " + path); return 0; }
        bool dirty = false;
        var want = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (ti.textureType != want) { ti.textureType = want; dirty = true; }
        if (ti.sRGBTexture == normalMap) { ti.sRGBTexture = !normalMap; dirty = true; }
        if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
        if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; dirty = true; }
        if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
        if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; dirty = true; }
        // THE SHEET HAS TO BE READABLE OR NOTHING CAN CHECK IT. The probe samples one pixel inside a
        // rectangle to tell a blank sheet from a wrong rectangle, and an unreadable texture turns that
        // check into "unreadable (UnityException)" - which is how two hours went by guessing.
        if (!ti.isReadable) { ti.isReadable = true; dirty = true; }
        if (dirty) ti.SaveAndReimport();
        // THE SIZE THAT ACTUALLY LANDED, not the one that was asked for: the atlas is loaded by the
        // shader at whatever the importer produced, so this line is the only honest number.
        var landed = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        // Prefixed SHOTS so it streams to the job console: the full editor log is redacted down to nothing
        // and a line that does not start with SHOTS never reaches anyone.
        Debug.Log("SHOTS: atlas import " + System.IO.Path.GetFileName(path) + " max " + ti.maxTextureSize
                  + " readable " + ti.isReadable
                  + " landed " + (landed != null ? landed.width + "x" + landed.height : "MISSING"));
        return 1;
    }
}
