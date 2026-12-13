using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The car feel test, as a build.
//
// Unity Build Automation has no custom build method: it opens the project, runs one editor hook (the
// Pre-Export Method, which is UbaPreExport.Apply) and exports. Everything this prototype needs is
// therefore made here, before the export: the textures, the materials in Resources, the scene, and
// the player settings. The scene itself carries nothing but a CarGame component; the street and the
// car are built at start-up by that component.
//
// Enabled was true on the car-prototype branch, where the build made the car app instead of the FPS.
// The branch is merged into build-all for its code, not for its build: with the flag left true the
// two guards below would make every CI build the car test and ship it as the game, so it is off here
// and the FPS pre-export runs. Turn it on only on a branch that is meant to produce the car app.
public static class CarPrototypeBuild
{
    // ON THIS BRANCH ONLY. car-test-v1 exists to produce the CAR TEST app and nothing else: with this
    // true the two guards make the export skip the FPS preparation and build the car instead. Never merge
    // this line back into anim-v1 or main, or every CI build would ship the car test as the game.
    public const bool Enabled = true;

    const string ScenePath = "Assets/Scenes/CarTest.unity";
    const string MatDir = "Assets/Resources/CarMats";
    const string TexDir = "Assets/Resources/CarTex";
    const string TexSource = "Assets/Resources/Tex/";
    const string AppId = "com.sostawy.cartest";
    const string AppName = "CAR TEST";

    static readonly string[] RequiredMats =
    {
        "Ground", "Asphalt", "Sidewalk", "Line", "FacadeA", "FacadeB", "FacadeC",
        "Metal", "Paint", "Glass", "Tire", "Headlight", "Tail", "Lamp", "Parked", "Sky"
    };

    public static void Prepare()
    {
        Debug.Log("CARTEST: pre-export start, unity " + Application.unityVersion);
        Directory.CreateDirectory(MatDir);
        Directory.CreateDirectory(TexDir);
        MakeFacadeTextures();
        MakeMaterials();
        BuildScene();
        ApplySettings();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Verify();
        Debug.Log("CARTEST: pre-export done");
    }

    // ------------------------------------------------------------------ textures
    // One generated facade sheet per block variant: a grid of windows, some lit, so the street reads
    // as a city at night without shipping a single photograph. 8x8 cells over 3.2 m of wall is a
    // window every 40 cm of UV, which lines up with the 3.2 m tiling the mesh builder asks for.
    static void MakeFacadeTextures()
    {
        Facade("facadeA", new Color(0.16f, 0.15f, 0.17f), new Color(1f, 0.82f, 0.52f), 91);
        Facade("facadeB", new Color(0.20f, 0.18f, 0.16f), new Color(0.72f, 0.84f, 1f), 137);
        Facade("facadeC", new Color(0.12f, 0.14f, 0.16f), new Color(1f, 0.72f, 0.45f), 211);
    }

    static void Facade(string name, Color wall, Color lit, int seed)
    {
        string path = TexDir + "/" + name + ".png";
        if (File.Exists(path)) return;

        const int S = 512, cell = 64, pad = 16;
        var t = new Texture2D(S, S, TextureFormat.RGB24, false);
        var px = new Color[S * S];
        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                int cx = x / cell, cy = y / cell;
                int lx = x % cell, ly = y % cell;
                Color c = wall * (0.85f + 0.3f * Hash(cx, cy, seed));
                bool glass = lx >= pad && lx < cell - pad && ly >= pad && ly < cell - pad;
                if (glass)
                {
                    float h = Hash(cx, cy, seed + 7);
                    if (h > 0.42f) c = lit * (0.45f + 0.75f * Hash(cx, cy, seed + 13));
                    else c = new Color(0.02f, 0.025f, 0.035f);
                    // a sill under every window, and a frame down each side
                    if (ly < pad + 3) c *= 0.55f;
                    if (lx < pad + 2 || lx >= cell - pad - 2) c *= 0.6f;
                }
                else if (ly < 4) c *= 0.7f;     // floor slab line
                px[y * S + x] = c;
            }
        }
        t.SetPixels(px);
        t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);

        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null)
        {
            ti.textureType = TextureImporterType.Default;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.filterMode = FilterMode.Bilinear;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.SaveAndReimport();
        }
        Debug.Log("CARTEST: wrote " + path);
    }

    static float Hash(int a, int b, int seed)
    {
        unchecked
        {
            int h = a * 374761393 + b * 668265263 + seed * 1274126177;
            h = (h ^ (h >> 13)) * 1274126177;
            h = h ^ (h >> 16);
            return (h & 0x7FFFFFFF) / (float)0x7FFFFFFF;
        }
    }

    // ------------------------------------------------------------------ materials
    static void MakeMaterials()
    {
        Tex("Ground", TexSource + "Concrete034.color.jpg", 0.06f, Color.white);
        Tex("Asphalt", TexSource + "Asphalt031.color.jpg", 0.14f, Color.white);
        Tex("Sidewalk", TexSource + "Concrete034.color.jpg", 0.10f, new Color(0.8f, 0.8f, 0.82f));
        Tex("Metal", TexSource + "DiamondPlate009.color.jpg", 0.55f, new Color(0.55f, 0.56f, 0.6f));
        Flat("Paint", new Color(0.46f, 0.045f, 0.055f), 0.85f);
        Flat("Parked", new Color(0.16f, 0.17f, 0.2f), 0.7f);
        Flat("Glass", new Color(0.035f, 0.05f, 0.07f), 0.95f);
        Flat("Tire", new Color(0.025f, 0.025f, 0.03f), 0.12f);
        Glow("Headlight", new Color(1f, 0.96f, 0.88f), 4f);
        Glow("Tail", new Color(0.9f, 0.08f, 0.06f), 2.5f);
        Glow("Lamp", new Color(1f, 0.9f, 0.7f), 3f);
        Glow("Line", new Color(0.9f, 0.9f, 0.85f), 0.5f);

        for (int i = 0; i < 3; i++)
        {
            string n = "Facade" + (char)('A' + i);
            string path = MatDir + "/" + n + ".mat";
            if (File.Exists(path)) continue;
            var m = new Material(Shader.Find("Standard"));
            var tx = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/facade" + (char)('A' + i) + ".png");
            if (tx != null)
            {
                m.SetTexture("_MainTex", tx);
                m.SetTexture("_EmissionMap", tx);
            }
            m.SetFloat("_Glossiness", 0.2f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(1.25f, 1.1f, 0.9f));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            AssetDatabase.CreateAsset(m, path);
        }

        // the sky is the one the FPS build uses, so the two builds read as the same night
        string skyPath = MatDir + "/Sky.mat";
        if (!File.Exists(skyPath))
        {
            var sh = Shader.Find("Skybox/Panoramic");
            var hdr = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Sky/night.hdr");
            if (sh != null && hdr != null)
            {
                var m = new Material(sh);
                m.SetTexture("_MainTex", hdr);
                m.SetFloat("_Exposure", 1.1f);
                AssetDatabase.CreateAsset(m, skyPath);
            }
            else Debug.LogWarning("CARTEST: no sky - shader " + (sh != null) + ", texture " + (hdr != null));
        }
        AssetDatabase.SaveAssets();
    }

    static void Tex(string name, string source, float gloss, Color tint)
    {
        string path = MatDir + "/" + name + ".mat";
        if (File.Exists(path)) return;
        var m = new Material(Shader.Find("Standard"));
        var tx = AssetDatabase.LoadAssetAtPath<Texture2D>(source);
        if (tx != null) m.SetTexture("_MainTex", tx);
        else Debug.LogWarning("CARTEST: " + name + " has no texture at " + source);
        m.color = tint;
        m.SetFloat("_Glossiness", gloss);
        AssetDatabase.CreateAsset(m, path);
    }

    static void Flat(string name, Color c, float gloss)
    {
        string path = MatDir + "/" + name + ".mat";
        if (File.Exists(path)) return;
        var m = new Material(Shader.Find("Standard"));
        m.color = c;
        m.SetFloat("_Glossiness", gloss);
        m.SetFloat("_Metallic", name == "Paint" ? 0.35f : 0f);
        AssetDatabase.CreateAsset(m, path);
    }

    static void Glow(string name, Color c, float power)
    {
        string path = MatDir + "/" + name + ".mat";
        if (File.Exists(path)) return;
        var m = new Material(Shader.Find("Standard"));
        m.color = c;
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * power);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        AssetDatabase.CreateAsset(m, path);
    }

    // ------------------------------------------------------------------ scene
    static void BuildScene()
    {
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("CarGame");
        go.AddComponent<CarGame>();
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("CARTEST: scene written to " + ScenePath + ", " + new FileInfo(ScenePath).Length + " bytes");
    }

    // ------------------------------------------------------------------ player
    static void ApplySettings()
    {
        // The car gets its own package id on purpose: it installs beside BLACKOUT instead of over it,
        // so nothing he already has on the phone is replaced by a feel test.
        PlayerSettings.companyName = "Instinct";
        PlayerSettings.productName = AppName;
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, AppId);
        PlayerSettings.bundleVersion = "1";
        PlayerSettings.Android.bundleVersionCode = 1;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)26;
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)33;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[]
        {
            UnityEngine.Rendering.GraphicsDeviceType.Vulkan,
            UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3
        });
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
    }

    // ------------------------------------------------------------------ proof
    static void Verify()
    {
        var bad = new List<string>();

        if (!File.Exists(ScenePath)) bad.Add("the scene " + ScenePath + " was never written");
        else if (new FileInfo(ScenePath).Length < 2000) bad.Add("the scene is only " + new FileInfo(ScenePath).Length + " bytes");

        var scenes = EditorBuildSettings.scenes;
        if (scenes == null || scenes.Length != 1 || scenes[0].path != ScenePath)
            bad.Add("the build scene list is not exactly " + ScenePath);

        foreach (var m in RequiredMats)
            if (!File.Exists(MatDir + "/" + m + ".mat")) bad.Add("material " + m + " is missing");

        string appId = PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android);
        if (appId != AppId) bad.Add("application id is " + appId + ", wanted " + AppId);
        if (PlayerSettings.productName != AppName) bad.Add("product name is " + PlayerSettings.productName);
        if (PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64) bad.Add("architectures are " + PlayerSettings.Android.targetArchitectures);
        if ((int)PlayerSettings.Android.minSdkVersion != 26) bad.Add("minSdk is " + (int)PlayerSettings.Android.minSdkVersion);
        if ((int)PlayerSettings.Android.targetSdkVersion != 33) bad.Add("targetSdk is " + (int)PlayerSettings.Android.targetSdkVersion);
        if (PlayerSettings.defaultInterfaceOrientation != UIOrientation.LandscapeLeft) bad.Add("orientation is " + PlayerSettings.defaultInterfaceOrientation);

        if (bad.Count > 0)
            throw new System.Exception("CARTEST: pre-export left the project wrong: " + string.Join("; ", bad.ToArray()));

        Debug.Log("CARTEST: verified " + appId + " / " + AppName + ", ARM64, sdk 26-33, landscape, scene "
                  + new FileInfo(ScenePath).Length + " bytes, " + RequiredMats.Length + " materials");
    }
}
