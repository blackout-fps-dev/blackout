using System.IO;
using UnityEditor;
using UnityEngine;

// Builds the PBR material for the CC0 soldier from the four texture maps that ship with it.
// The Standard shader wants metallic in R and smoothness in A of a single map, so the metal and
// roughness images are packed into one 1K texture at build time.
public static class SoldierMat
{
    const string Dir = "Assets/Resources/Models/Soldier";
    const string MatPath = Dir + "/SoldierBody.mat";
    const string PackedPath = Dir + "/soldier_mg.png";

    [MenuItem("FPS/Build soldier PBR material")]
    public static void Run()
    {
        // A cloud build starts with an empty Library: the first editor pass runs before the loose
        // texture maps are imported, so an existing material can be a half-built one. Rebuild it
        // unless it already carries the base colour map.
        // Older builds shipped a material with only the base colour and normal maps, so the metal
        // and roughness maps were imported and never used. A material is only finished when the
        // packed metallic-gloss map is on it as well.
        var existing = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (existing != null && existing.GetTexture("_MainTex") != null && existing.GetTexture("_MetallicGlossMap") != null)
        {
            Debug.Log("SOLDIERMAT: material already complete, keeping " + MatPath);
            return;
        }

        var baseTex = LoadTex(Dir + "/soldier-rigged_basecolor.jpg");
        var normTex = LoadTex(Dir + "/soldier-rigged_normal.jpg");
        var metTex = LoadTex(Dir + "/soldier-rigged_metallic-roughness_metallic.jpg");
        var rouTex = LoadTex(Dir + "/soldier-rigged_metallic-roughness_roughness.jpg");
        if (baseTex == null)
        {
            Debug.LogWarning("SOLDIERMAT: basecolor map missing on disk, keeping the generated camo");
            return;
        }
        SetNormal(normTex);
        var packed = (metTex != null && rouTex != null) ? Pack(metTex, rouTex, PackedPath) : null;

        var sh = Shader.Find("Standard");
        if (sh == null) { Debug.LogWarning("SOLDIERMAT: Standard shader missing"); return; }
        var m = new Material(sh);
        m.name = "SoldierBody";
        m.SetTexture("_MainTex", baseTex);
        m.SetColor("_Color", Color.white);
        if (normTex != null)
        {
            m.SetTexture("_BumpMap", normTex);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_BumpScale", 1f);
        }
        if (packed != null)
        {
            m.SetTexture("_MetallicGlossMap", packed);
            m.EnableKeyword("_METALLICGLOSSMAP");
            m.SetFloat("_SmoothnessTextureChannel", 0f);
        }
        m.SetFloat("_Glossiness", 1f);
        m.SetFloat("_Metallic", 1f);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        Debug.Log("SOLDIERMAT: packing metal/roughness into " + PackedPath + " = " + (packed != null));
        AssetDatabase.CreateAsset(m, MatPath);
        AssetDatabase.SaveAssets();
        Debug.Log("SOLDIERMAT: built " + MatPath);
    }

    // The asset database only knows a texture after it has been imported; on the first editor pass
    // in a fresh checkout the maps are still pending, so import them here and load again.
    // Unity's working directory is not the project root while the editor is still starting, so a
    // relative File.Exists check says the map is missing and the soldier falls back to generated
    // camo. Resolve against the project folder instead.
    static string Abs(string path)
    {
        if (Path.IsPathRooted(path)) return path;
        var root = Directory.GetParent(Application.dataPath).FullName;
        return Path.Combine(root, path);
    }

    static Texture2D LoadTex(string path)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (tex != null) return tex;
        if (!File.Exists(Abs(path))) return null;
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void SetNormal(Texture2D tex)
    {
        if (tex == null) return;
        var path = AssetDatabase.GetAssetPath(tex);
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null && ti.textureType != TextureImporterType.NormalMap)
        {
            ti.textureType = TextureImporterType.NormalMap;
            ti.SaveAndReimport();
        }
    }

    public static Texture2D Pack(Texture2D met, Texture2D rou, string outPath)
    {
        MakeReadable(met);
        MakeReadable(rou);
        met = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GetAssetPath(met));
        rou = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GetAssetPath(rou));
        if (met == null || rou == null) return null;

        int size = 1024;
        var srcM = met.GetPixels32();
        var srcR = rou.GetPixels32();
        int wm = met.width, wr = rou.width, hm = met.height, hr = rou.height;
        var res = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            int ym = y * hm / size, yr = y * hr / size;
            for (int x = 0; x < size; x++)
            {
                int xm = x * wm / size, xr = x * wr / size;
                byte metal = srcM[ym * wm + xm].r;
                byte rough = srcR[yr * wr + xr].r;
                res[y * size + x] = new Color32(metal, 0, 0, (byte)(255 - rough));
            }
        }
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.SetPixels32(res);
        tex.Apply(true);
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
        var ti2 = AssetImporter.GetAtPath(outPath) as TextureImporter;
        if (ti2 != null)
        {
            ti2.sRGBTexture = false;
            ti2.alphaSource = TextureImporterAlphaSource.FromInput;
            ti2.textureCompression = TextureImporterCompression.CompressedHQ;
            ti2.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
    }

    static void MakeReadable(Texture2D t)
    {
        if (t == null) return;
        var ti = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t)) as TextureImporter;
        if (ti != null && !ti.isReadable)
        {
            ti.isReadable = true;
            ti.SaveAndReimport();
        }
    }
}
