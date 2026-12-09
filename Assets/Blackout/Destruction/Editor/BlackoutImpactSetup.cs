// BLACKOUT - editor: build the impact decal materials + ImpactSet asset from the PNGs in Decals/,
// and make sure the scene has a decal pool and a debris pool.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Blackout.Destruction.EditorTools
{
    public static class BlackoutImpactSetup
    {
        const string DecalDir = "Assets/Blackout/Destruction/Decals";
        const string MatDir = "Assets/Blackout/Destruction/Materials";
        const string SetPath = "Assets/Blackout/Destruction/ImpactSet.asset";

        [MenuItem("Blackout/Destruction/Create Impact Materials + Set")]
        public static void CreateAll()
        {
            if (!Directory.Exists(MatDir)) Directory.CreateDirectory(MatDir);

            var set = AssetDatabase.LoadAssetAtPath<BlackoutImpactSet>(SetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<BlackoutImpactSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }

            var concrete = Make("impact_concrete", "Decal_Impact_Concrete");
            var metal = Make("impact_metal", "Decal_Impact_Metal");
            var wood = Make("impact_wood", "Decal_Impact_Wood");
            var tile = Make("impact_tile", "Decal_Impact_Tile");
            var glass = Make("impact_glass", "Decal_Impact_Glass");

            set.entries = new[]
            {
                Entry(SurfaceType.Concrete, 0.18f, concrete),
                Entry(SurfaceType.Plaster,  0.16f, concrete),
                Entry(SurfaceType.Brick,    0.16f, concrete),
                Entry(SurfaceType.Metal,    0.14f, metal),
                Entry(SurfaceType.Wood,     0.15f, wood),
                Entry(SurfaceType.Tile,     0.14f, tile),
                Entry(SurfaceType.Glass,    0.20f, glass),
                Entry(SurfaceType.Sand,     0.18f, concrete),
                Entry(SurfaceType.Default,  0.16f, concrete),
            };
            EditorUtility.SetDirty(set);

            var pool = Object.FindObjectOfType<BlackoutDecalPool>();
            if (pool == null)
            {
                var go = new GameObject("Blackout_Decals");
                pool = go.AddComponent<BlackoutDecalPool>();
                Undo.RegisterCreatedObjectUndo(go, "Create decal pool");
            }
            pool.impactSet = set;
            EditorUtility.SetDirty(pool);

            EnsurePool<BlackoutDebrisPool>("Blackout_Debris");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Blackout] impact materials + set ready: " + SetPath);
        }

        static ImpactEntry Entry(SurfaceType s, float size, Material[] mats)
        {
            return new ImpactEntry { surface = s, size = size, decals = mats };
        }

        static Material[] Make(string texture, string materialName)
        {
            string texPath = DecalDir + "/" + texture + ".png";
            string nrmPath = DecalDir + "/" + texture + "_Normal.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null) { Debug.LogWarning("[Blackout] missing " + texPath); return new Material[0]; }

            var ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = true;
                ti.maxTextureSize = 256;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }

            string matPath = MatDir + "/" + materialName + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null)
            {
                m = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(m, matPath);
            }

            m.shader = Shader.Find("Standard");
            m.SetTexture("_MainTex", tex);
            m.SetColor("_Color", Color.white);

            // Rendering mode = Fade, set the same way the Standard shader inspector does
            m.SetFloat("_Mode", 2f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
            m.SetFloat("_Glossiness", 0.12f);
            m.SetFloat("_Metallic", 0f);

            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath);
            if (nrm != null)
            {
                var ni = AssetImporter.GetAtPath(nrmPath) as TextureImporter;
                if (ni != null) { ni.textureType = TextureImporterType.NormalMap; ni.SaveAndReimport(); }
                m.SetTexture("_BumpMap", nrm);
                m.SetFloat("_BumpScale", 0.8f);
                m.EnableKeyword("_NORMALMAP");
            }

            EditorUtility.SetDirty(m);
            return new[] { m };
        }

        static void EnsurePool<T>(string name) where T : Component
        {
            if (Object.FindObjectOfType<T>() != null) return;
            var go = new GameObject(name);
            go.AddComponent<T>();
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        }
    }
}
