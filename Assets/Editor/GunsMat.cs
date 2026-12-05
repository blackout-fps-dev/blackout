using UnityEditor;
using UnityEngine;

// The CC0 weapon pack ships loose 2K texture maps next to each fbx and no material, so build one
// Standard material per weapon here: base colour, normal, and a packed metal/roughness map.
public static class GunsMat
{
    const string Dir = "Assets/Resources/Models/Guns";
    static readonly string[] Guns = { "M4A1", "Makarov", "Suomi_KP", "Shotgun", "Sniper", "Grease_Gun", "Knife" };

    [MenuItem("FPS/Build gun PBR materials")]
    public static void Run()
    {
        foreach (var g in Guns) Build(g);
        AssetDatabase.SaveAssets();
    }

    static Texture2D Find(string stem)
    {
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/" + stem + ".png");
        if (t == null) t = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/" + stem + ".jpg");
        return t;
    }

    static void Build(string g)
    {
        string matPath = Dir + "/" + g + "_Mat.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(matPath) != null) return;
        var baseTex = Find(g + "_Base_Color");
        var norm = Find(g + "_Normal");
        if (norm == null) norm = Find(g + "_Normal_DirectX");
        var met = Find(g + "_Metallic");
        var rou = Find(g + "_Roughness");
        if (baseTex == null)
        {
            Debug.LogWarning("GUNSMAT: no base colour for " + g);
            return;
        }
        var sh = Shader.Find("Standard");
        if (sh == null) { Debug.LogWarning("GUNSMAT: Standard shader missing"); return; }
        var m = new Material(sh);
        m.name = g + "_Mat";
        m.SetTexture("_MainTex", baseTex);
        m.SetColor("_Color", Color.white);
        if (norm != null)
        {
            var npath = AssetDatabase.GetAssetPath(norm);
            var nti = AssetImporter.GetAtPath(npath) as TextureImporter;
            if (nti != null && nti.textureType != TextureImporterType.NormalMap)
            {
                nti.textureType = TextureImporterType.NormalMap;
                nti.SaveAndReimport();
            }
            m.SetTexture("_BumpMap", norm);
            m.EnableKeyword("_NORMALMAP");
        }
        if (met != null && rou != null)
        {
            var packed = SoldierMat.Pack(met, rou, Dir + "/" + g + "_mg.png");
            if (packed != null)
            {
                m.SetTexture("_MetallicGlossMap", packed);
                m.EnableKeyword("_METALLICGLOSSMAP");
                m.SetFloat("_SmoothnessTextureChannel", 0f);
            }
        }
        m.SetFloat("_Glossiness", 1f);
        m.SetFloat("_Metallic", 1f);
        AssetDatabase.CreateAsset(m, matPath);
        Debug.Log("GUNSMAT: built " + matPath);
    }
}
