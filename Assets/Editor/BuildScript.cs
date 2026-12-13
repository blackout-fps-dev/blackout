using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// Unity Build Automation entry point: BuildScript.BuildAndroid
public class BuildScript : UnityEditor.Build.IPreprocessBuildWithReport
{
    // this branch exists to photograph the street block and nothing else
    public const bool BlackoutCityOnly = true;
    public int callbackOrder { get { return 0; } }
    public void OnPreprocessBuild(BuildReport report)
    {
        if (CarPrototypeBuild.Enabled) { CarPrototypeBuild.Prepare(); return; }
        ApplySettings();
        // humanoid clips on the humanoid soldier, retargeted by Unity at play time; must follow the model pass in ApplySettings
        try { HayyHumanoid.Run(); } catch (System.Exception e) { Debug.LogWarning("HAYYHUMAN: " + e.Message); }
        // the two CC0 character packages: humanoid against their own mapping table, and the player's
        // body readable so the arm and head cut can run on it. After the model pass and after the
        // humanoid pass, because both rewrite import settings for the folders they own.
        try { TacticalImport.Run(); } catch (System.Exception e) { Debug.LogWarning("TACTICAL: " + e.Message); }
        // the soldier maps are embedded in the fbx: put the import result in the log, where it can be read
        try { SoldierTexCheck.Run(); } catch (System.Exception e) { Debug.LogWarning("SOLDIERTEX: " + e.Message); }
    }

    static void MakeMat(string name, Color c, float gloss)
    {
        var sh = Shader.Find("Standard");
        var m = new Material(sh);
        m.color = c;
        m.SetFloat("_Glossiness", gloss);
        AssetDatabase.CreateAsset(m, "Assets/Resources/FpsMats/" + name + ".mat");
    }

    static void MakeLamp(string name, Color c, float inten)
    {
        var m = new Material(Shader.Find("Standard"));
        m.color = c;
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * inten);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        AssetDatabase.CreateAsset(m, "Assets/Resources/FpsMats/" + name + ".mat");
    }

    // PBR-ish material from an ambientCG colour + normal map pair (CC0).
    static void MakeTex(string name, string src, float gloss)
    {
        string cp = "Assets/Resources/Tex/" + src + ".color.jpg", np = "Assets/Resources/Tex/" + src + ".normal.jpg";
        var ni = AssetImporter.GetAtPath(np) as TextureImporter;
        if (ni != null && ni.textureType != TextureImporterType.NormalMap) { ni.textureType = TextureImporterType.NormalMap; ni.SaveAndReimport(); }
        var m = new Material(Shader.Find("Standard"));
        var ct = AssetDatabase.LoadAssetAtPath<Texture2D>(cp);
        var nt = AssetDatabase.LoadAssetAtPath<Texture2D>(np);
        if (ct != null) m.SetTexture("_MainTex", ct);
        if (nt != null) { m.SetTexture("_BumpMap", nt); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f); }
        m.SetFloat("_Glossiness", gloss);
        AssetDatabase.CreateAsset(m, "Assets/Resources/FpsMats/" + name + ".mat");
    }

    // The Cloud Build target may still call the diagnostic entry point name.
    // THE ONE PLACE THE PACKAGE IS DECIDED. Every build method that needs a separate app on the phone sets
    // this before Prepare, and ApplySettings and the manifest template both read it, so the two can never
    // disagree - the five wrong rig-test packages came from exactly that disagreement.
    public static string AppId = "com.sostawy.fps";

    public static void BuildDiagnosticAndroid() { BuildAndroid(); }

    // THE FEEL TEST: the rig test's room, the model and its weapon, and the new motion layer, with nothing
    // else in the frame. A separate package, so it installs beside the game and he can flip between them.
    public static void BuildFeelTest()
    {
        AppId = "com.sostawy.feeltest";
        Prepare();
        Directory.CreateDirectory("Assets/Scenes");
        const string scenePath = "Assets/Scenes/FeelTest.unity";
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("FeelTest");
        go.AddComponent<FeelTest>();
        EditorSceneManager.SaveScene(scene, scenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
        Debug.Log("FEELTEST: package " + PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android)
                  + ", product " + PlayerSettings.productName);
        Directory.CreateDirectory("Builds");
        var options = new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            locationPathName = "Builds/FeelTest.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log("FEELTEST BUILD RESULT: " + report.summary.result + " size=" + report.summary.totalSize);
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    // THE PERF LAB: its own package, its own scene, and never merged into the game. He asked for the four
    // effects we called impossible to be tried and measured, not argued about: this apk carries them as
    // switches with a counter, so each one is a pair of numbers on his own phone. Nothing here is in the
    // game's build, and the game's build does not call this.
    // Puts a shader in ProjectSettings/GraphicsSettings.asset's always-included list, once. The lab build
    // calls this for every shader it finds by name, because a build keeps only the shaders something
    // references and the lab's materials are all made at runtime.
    static void IncludeShader(string name)
    {
        try
        {
            var sh = Shader.Find(name);
            if (sh == null) { Debug.LogWarning("PERFLAB: shader " + name + " not found, it cannot be included"); return; }
            var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gs == null || gs.Length == 0) { Debug.LogWarning("PERFLAB: no GraphicsSettings asset"); return; }
            var so = new SerializedObject(gs[0]);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            if (arr == null) { Debug.LogWarning("PERFLAB: no always-included list"); return; }
            for (int i = 0; i < arr.arraySize; i++)
                if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) return;
            arr.InsertArrayElementAtIndex(arr.arraySize);
            arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            Debug.Log("PERFLAB: included shader " + name);
        }
        catch (System.Exception e) { Debug.LogWarning("PERFLAB: include " + name + " failed: " + e.Message); }
    }

    public static void BuildPerfLab()
    {
        AppId = "com.sostawy.perflab";
        Prepare();
        // THE LAB'S SHADERS HAVE TO BE IN THE BUILD. A shader reached only through Shader.Find at runtime is
        // stripped out of a build where no material asset references it, and the lab builds every material
        // at runtime: without this the floor, the shafts and the reflection would draw as nothing and the
        // measurements would be of an empty room. Standard is not in Unity's default always-included list
        // either, and the wet stone is Standard with the gloss turned up.
        foreach (var sh in new[] { "Standard", "Sprites/Default", "Blackout/PerfLabShaft", "Blackout/PerfLabMirrorPlane", "Blackout/PerfLabBlur", "Blackout/PerfLabDof" })
            IncludeShader(sh);
        Directory.CreateDirectory("Assets/Scenes");
        const string scenePath = "Assets/Scenes/PerfLab.unity";
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("PerfLab");
        go.AddComponent<PerfLab>();
        EditorSceneManager.SaveScene(scene, scenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
        Debug.Log("PERFLAB: package " + PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android)
                  + ", product " + PlayerSettings.productName + ", scene " + scenePath);
        Directory.CreateDirectory("Builds");
        var options = new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            locationPathName = "Builds/PerfLab.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log("PERFLAB BUILD RESULT: " + report.summary.result + " size=" + report.summary.totalSize);
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    [InitializeOnLoadMethod]
    static void OnLoad()
    {
        // Cloud Build target here has no build method, it opens the project and exports.
        // So the scene, materials and player settings are prepared when the editor loads.
        // the car-prototype branch builds the feel test, not the FPS: its own scene, package and
        // settings, made by CarPrototypeBuild, and none of the FPS preparation below
        // THE VIEWMODEL CHECKS SET THIS. They build one scene with a camera, a soldier and a gun, and they
        // deliberately do not run the game's preparation - the same reason viewmodel-standalone never calls
        // BuildScript. Prepare() rewrites import settings across 282 textures and reads some of them with
        // GetPixels32, so in a session that only wants to render the viewmodel it is both irrelevant and
        // fatal: one texture without Read/Write and the editor exits before the check runs.
        if (System.Environment.GetEnvironmentVariable("FPARMS_SKIP_PREP") == "1")
        {
            Debug.Log("FPSPREP skipped: FPARMS_SKIP_PREP=1 (viewmodel check session)");
            return;
        }
        if (CarPrototypeBuild.Enabled)
        {
            try { CarPrototypeBuild.Prepare(); } catch (System.Exception e) { Debug.LogError("CARPREP failed: " + e); }
            return;
        }
        // A prep step that fails and lets the build continue produces a green APK that is quietly
        // missing content, which is worse than a build that stops. In batch mode the failure is fatal.
        try { Prepare(); }
        catch (System.Exception e)
        {
            Debug.LogError("FPSPREP failed: " + e);
            if (Application.isBatchMode) { EditorApplication.Exit(1); }
        }
    }

    public static void Prepare()
    {
        if (!File.Exists("Assets/Scenes/Fps.unity") || !File.Exists("Assets/Resources/FpsMats/Fx.mat") || !File.Exists("Assets/Resources/FpsMats/Concrete.mat") || !File.Exists("Assets/Resources/FpsMats/Sky.mat")) MakeAssets();
        ApplySettings();
        try { HayyHumanoid.Run(); } catch (System.Exception e) { Debug.LogWarning("HAYYHUMAN: " + e.Message); }
        // the two CC0 character packages: humanoid against their own mapping table, and the player's
        // body readable so the arm and head cut can run on it. After the model pass and after the
        // humanoid pass, because both rewrite import settings for the folders they own.
        try { TacticalImport.Run(); } catch (System.Exception e) { Debug.LogWarning("TACTICAL: " + e.Message); }
        // the soldier maps are embedded in the fbx: put the import result in the log, where it can be read
        try { SoldierTexCheck.Run(); } catch (System.Exception e) { Debug.LogWarning("SOLDIERTEX: " + e.Message); }
        // the night look from the BLACKOUT graphics pack: low ambient, a single directional light and
        // exponential fog. Guarded, because a graphics pass must never be able to fail the build.
        try { BlackoutNightSetup.SetupNight(); Debug.Log("GFX: night lighting applied"); }
        catch (System.Exception e) { Debug.LogWarning("GFX: night setup failed: " + e.Message); }
        // this branch exists to photograph the street block; the scene is built here so the capture
        // process finds it already on disk
        if (BlackoutCityOnly)
        {
            // the street is a map the player can pick now, so a block that did not build has to stop
            // the build instead of shipping an APK that opens on a scene without it
            // The street block is no longer built from here. Prepare() runs from OnLoad, which fires on
            // every domain reload, including the ones that happen while the project is still importing:
            // the AssetDatabase does not know the block's gitignored folders yet, the prefab is never
            // written, and the batch-mode Exit(1) kills the build before a later reload could get it
            // right. Build #69 only survived because it reached a third reload with a warm database.
            // BuildStreetBlock() runs it from the build method instead, where the database is ready.
        }
#if UNITY_POST_PROCESSING_STACK_V2
        try { BlackoutPostFXSetup.Run(); } catch (System.Exception e) { Debug.LogWarning("GFX: postfx resources: " + e.Message); }
#endif
        try { BlackoutHandsSetup.Run(); } catch (System.Exception e) { Debug.LogWarning("HANDS: setup failed: " + e.Message); }
        try { GunRigLog.Run(); } catch (System.Exception e) { Debug.LogWarning("MUZZLE: probe failed: " + e.Message); }
        // the strings table is loaded at runtime, so its completeness check only ever ran on the phone;
        // loading it here puts the same line in the build log where it can be read
        try { Loc.Load(); } catch (System.Exception e) { Debug.LogWarning("LocCheck: " + e.Message); }
        try { ExtractArmsClips(); } catch (System.Exception e) { Debug.LogWarning("ARMCLIPS: " + e.Message); }
        try { ExtractMixamoClips(); } catch (System.Exception e) { Debug.LogWarning("MIXCLIPS: " + e.Message); }
        // the viewmodel maps are the surface that kept coming back white on the phone, and this project
        // does not commit .meta files, so their import settings are whatever the build machine generates.
        // They are pinned here on every build, and the build log says what each one really became.
        try { HandsTextureImport.Run(); } catch (System.Exception e) { Debug.LogWarning("HANDSTEX: " + e.Message); }
        try { GradeImport.Run(); } catch (System.Exception e) { Debug.LogWarning("GRADEIMPORT: " + e.Message); }
        // THE VIEWMODEL'S SHADER IS REACHED ONLY BY Shader.Find, so nothing references it and the build may
        // strip it. This appends it to Always Included Shaders on whatever GraphicsSettings the machine
        // generated, and prints the list it ended up with.
        try { ShaderPin.Run(); } catch (System.Exception e) { Debug.LogWarning("SHADERPIN: " + e.Message); }
        try { BuildTemplateArmsAnimator(); } catch (System.Exception e) { Debug.LogWarning("TPLARMS: " + e.Message); }
        // the soldier's clips are not in the tree as assets: they are baked here from the Mixamo files
        // into Resources, where Models.cs looks for them by name
        try { SoldierAnim.Run(); } catch (System.Exception e) { Debug.LogWarning("SOLDIERANIM: " + e.Message); }
    }

    // The template arms are a finished viewmodel, but their animation only plays if the clip is wired as
    // an Animator state. Build that controller here, from the clips the fbx itself carries, so the player
    // build has a real animation instead of a bind pose.
    public static void BuildTemplateArmsAnimator()
    {
        const string fbx = "Assets/Resources/Models/ArmsTpl/Arms.fbx";
        const string dir = "Assets/Resources/Models/ArmsTpl";
        const string path = dir + "/ArmsIdle.controller";
        if (!File.Exists(fbx)) { Debug.Log("TPLARMS: no " + fbx); return; }
        AnimationClip idle = null, shoot = null, reload = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx))
        {
            var c = o as AnimationClip;
            if (c == null) continue;
            Debug.Log("TPLARMS: clip " + c.name);
            string n = c.name.ToLower();
            if (idle == null && n.Contains("assaultrifle_idle")) idle = c;
            else if (shoot == null && n.Contains("assaultrifle_shoot")) shoot = c;
            else if (reload == null && n.Contains("assaultrifle_reload")) reload = c;
        }
        if (idle == null) { Debug.Log("TPLARMS: no assault rifle idle clip in the fbx"); return; }
        // Rebuilt every time, not kept if it exists: the states are named now, and a controller left over
        // from an older pass would have the old unnamed states and the player would ask for names that
        // are not in it. It is a generated asset, so nothing is lost by replacing it.
        var existing = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(path);
        if (existing != null) AssetDatabase.DeleteAsset(path);
        var ac = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(path);
        var sm = ac.layers[0].stateMachine;
        // Named states and no transitions on purpose. The player enters each one by name, so there is
        // nothing to blend and nothing to get stuck in: AddMotion on its own left the shoot and reload
        // states unreachable, because a state with no transition is never entered.
        var idleState = sm.AddState("idle");
        idleState.motion = idle;
        sm.defaultState = idleState;
        if (shoot != null) { var s2 = sm.AddState("shoot"); s2.motion = shoot; }
        if (reload != null) { var s3 = sm.AddState("reload"); s3.motion = reload; }
        AssetDatabase.SaveAssets();
        Debug.Log("TPLARMS: controller written, states idle" + (shoot != null ? ", shoot" : "") +
                  (reload != null ? ", reload" : "") + " from " + idle.name);
    }

    // The PSX arms model carries its takes (finger_gun_idle, grab.L/R ...) inside the fbx, and
    // Resources does not hand out a model's sub-assets at runtime, so the authored grip pose was
    // unreachable: the hand came up in bind pose with no fingers found. Copy every clip out into its
    // own .anim asset under Resources, which both the capture pass and the player build can load.
    public static void ExtractArmsClips()
    {
        const string fbx = "Assets/Resources/Models/Arms/arms_rig.fbx";
        if (!File.Exists(fbx)) { Debug.Log("ARMCLIPS: no " + fbx); return; }
        var subs = AssetDatabase.LoadAllAssetsAtPath(fbx);
        int seen = 0, made = 0;
        foreach (var o in subs)
        {
            var c0 = o as AnimationClip;
            if (c0 == null) continue;
            seen++;
            Debug.Log("ARMCLIPS: sub clip " + c0.name);
        }
        foreach (var o in subs)
        {
            var c = o as AnimationClip;
            if (c == null || c.name.StartsWith("__preview__")) continue;
            const string dir = "Assets/Resources/Models/Arms/clips";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Resources/Models/Arms", "clips");
            string safe = c.name.Replace('|', '_').Replace('/', '_').Replace(':', '_');
            string path = dir + "/" + safe + ".anim";
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(path) != null) continue;
            var copy = Object.Instantiate(c);
            copy.name = safe;
            AssetDatabase.CreateAsset(copy, path);
            made++;
        }
        if (made > 0) AssetDatabase.SaveAssets();
        Debug.Log("ARMCLIPS: " + seen + " clips in the fbx, " + made + " written to Assets/Resources/Models/Arms/clips");
    }

    // The Mixamo rifle clips are fbx as well, so the arms ran into the same wall the PSX arms did: the
    // takes live inside the model file, Resources does not hand out a model's sub-assets at run time, and
    // HandsRetarget's load came back empty with the arms in bind pose. Copy the five takes into their own
    // .anim under Resources, named exactly what HandsRetarget asks for, and leave the fbx as the source.
    public static void ExtractMixamoClips()
    {
        const string dir = "Assets/Resources/Mixamo/anim";
        string[] want = { "fp_rifle_idle", "fp_rifle_walk", "fp_rifle_run", "fp_rifle_reload", "fp_rifle_fire" };
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Mixamo/anim"))
            AssetDatabase.CreateFolder("Assets/Resources/Mixamo", "anim");
        int made = 0;
        foreach (var want0 in want)
        {
            string fbx = "Assets/Resources/Mixamo/" + want0 + ".fbx";
            if (!File.Exists(fbx)) { Debug.Log("MIXCLIPS: no " + fbx); continue; }
            // THE CLIP IS ONLY THERE IF THE FBX WAS IMPORTED WITH ITS ANIMATION. Every one of the five read
            // "no clip inside" in the 0.1042 build log, so the retarget loaded 0/5 and the arms stood still.
            // The importer is asked for the animation before the assets are read, and only when it is off, so
            // a project that already has it right is not reimported on every build.
            var mi = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (mi != null && (!mi.importAnimation || mi.animationType == ModelImporterAnimationType.None))
            {
                mi.importAnimation = true;
                if (mi.animationType == ModelImporterAnimationType.None) mi.animationType = ModelImporterAnimationType.Generic;
                mi.SaveAndReimport();
                Debug.Log("MIXCLIPS: " + fbx + " reimported with animation (was off)");
            }
            AnimationClip src = null;
            AnimationClip preview = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx))
            {
                var c = o as AnimationClip;
                if (c == null) continue;
                // a take may be the only clip, or the file may carry just the preview take: the preview is
                // still the animation, so it is the fallback rather than something to throw away
                if (c.name.StartsWith("__preview__")) { if (preview == null) preview = c; continue; }
                // a take may be named after the file (fp_rifle_idle) or prefixed with it (fp_rifle_idle|...)
                if (src == null || c.name == want0 || c.name.EndsWith("|" + want0)) src = c;
            }
            if (src == null) src = preview;
            if (src == null) { Debug.Log("MIXCLIPS: no clip inside " + fbx); continue; }
            string path = dir + "/" + want0 + ".anim";
            // rewritten every build, not kept if it exists: the fbx is the source, and a clip left over
            // from an older fbx would load under the right name with the wrong animation in it
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(path) != null) AssetDatabase.DeleteAsset(path);
            var copy = Object.Instantiate(src);
            copy.name = want0;
            AssetDatabase.CreateAsset(copy, path);
            // read back by the name the runtime asks for: the whole point of the copy is that
            // HandsRetarget finds it under the exact literal, so the build log says it did
            var back = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (back == null || back.name != want0)
                Debug.LogWarning("MIXCLIPS: " + path + " reads back as "
                    + (back == null ? "nothing" : back.name) + ", not " + want0);
            made++;
            Debug.Log("MIXCLIPS: " + want0 + " from " + src.name + " " + src.length.ToString("F2") + "s");
        }
        if (made > 0) AssetDatabase.SaveAssets();
        Debug.Log("MIXCLIPS: " + made + "/5 written to " + dir);
    }

    static void MakeAssets()
    {
        // Materials are real assets in Resources so the Standard shader is packed into the player.
        Directory.CreateDirectory("Assets/Resources/FpsMats");
        MakeMat("Grey", new Color(0.55f, 0.56f, 0.58f), 0.1f);
        MakeMat("Dark", new Color(0.22f, 0.23f, 0.25f), 0.1f);
        MakeMat("Crate", new Color(0.62f, 0.47f, 0.30f), 0.05f);
        MakeMat("Red", new Color(0.78f, 0.12f, 0.10f), 0.2f);
        MakeMat("Skin", new Color(0.85f, 0.70f, 0.58f), 0.1f);
        MakeMat("Gun", new Color(0.10f, 0.10f, 0.11f), 0.6f);
        MakeMat("Fx", new Color(1f, 0.85f, 0.4f), 0f);
        MakeMat("Wood", new Color(0.35f, 0.24f, 0.14f), 0.15f);
        MakeMat("Leaf", new Color(0.18f, 0.34f, 0.14f), 0.05f);
        MakeMat("Glass", new Color(0.10f, 0.14f, 0.18f), 0.9f);
        MakeMat("Car1", new Color(0.55f, 0.08f, 0.08f), 0.8f);
        MakeMat("Car2", new Color(0.75f, 0.76f, 0.78f), 0.8f);
        MakeMat("Car3", new Color(0.10f, 0.14f, 0.30f), 0.8f);
        MakeLamp("Lamp", new Color(1f, 0.95f, 0.82f), 2.2f);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        MakeTex("TileWall", "Tiles138", 0.55f);
        MakeTex("TileFloor", "Tiles074", 0.6f);
        MakeTex("Concrete", "Concrete034", 0.1f);
        MakeTex("Concrete2", "Concrete047A", 0.1f);
        MakeTex("Plaster", "PaintedPlaster017", 0.1f);
        MakeTex("Plaster2", "Plaster003", 0.1f);
        MakeTex("Brick", "Bricks105", 0.1f);
        MakeTex("Asphalt", "Asphalt031", 0.15f);
        MakeTex("Metal", "DiamondPlate009", 0.55f);
        MakeTex("Roof", "Concrete031", 0.1f);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        try { SetupModels(); } catch (System.Exception e) { Debug.LogError("FPSMODELS failed: " + e); }
        try
        {
            var hdr = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Sky/night.hdr");
            var sh = Shader.Find("Skybox/Panoramic");
            if (hdr != null && sh != null)
            {
                var sm = new Material(sh); sm.SetTexture("_MainTex", hdr); sm.SetFloat("_Exposure", 1.0f);
                AssetDatabase.CreateAsset(sm, "Assets/Resources/FpsMats/Sky.mat");
            }
        }
        catch (System.Exception e) { Debug.LogError("FPSSKY failed: " + e); }
        AssetDatabase.SaveAssets();

        // The scene is built here, so the script binding is made by the editor
        // (no hand-written MonoBehaviour reference that can point at nothing).
        const string scenePath = "Assets/Scenes/Fps.unity";
        Directory.CreateDirectory("Assets/Scenes");
        // THE LIGHTING SETTINGS ARE AN ASSET AND THE SCENE IS BUILT HERE, so this is the place they are set:
        // realtime GI off and baked GI on, which is what the grade spec asks for. It is not an editor-only
        // step - it is this file, which the build runs. The world itself is made at runtime and has no
        // lightmaps to bake, so what this buys is that no realtime GI probes are ever created for it.
        try
        {
            // LightingSettings is a UnityEngine.Object but NOT a ScriptableObject, so CreateInstance<T> rejects
            // it at compile time; it is constructed directly, which is the documented way to make one.
            var ls = new LightingSettings();
            ls.name = "BlackoutLighting";
            ls.realtimeGI = false;
            ls.bakedGI = true;
            const string lsPath = "Assets/Scenes/BlackoutLighting.lighting";
            AssetDatabase.DeleteAsset(lsPath);
            AssetDatabase.CreateAsset(ls, lsPath);
            Lightmapping.lightingSettings = ls;
            Debug.Log("LIGHTING: realtime GI " + ls.realtimeGI + ", baked GI " + ls.bakedGI + ", settings at " + lsPath);
        }
        catch (System.Exception e) { Debug.LogWarning("LIGHTING: settings not set: " + e.Message); }
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("FpsGame");
        go.AddComponent<FpsGame>();
        EditorSceneManager.SaveScene(scene, scenePath);
        SetupTitleSceneOrder();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    static void QMat(string name, string basePath, string normPath, Color tint, float gloss, string emitPath)
    {
        var m = new Material(Shader.Find("Standard"));
        if (basePath != null) m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(basePath));
        if (normPath != null) { m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normPath)); m.EnableKeyword("_NORMALMAP"); }
        m.color = tint; m.SetFloat("_Glossiness", gloss);
        if (emitPath != null)
        {
            m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(emitPath)); m.SetColor("_EmissionColor", new Color(0.85f, 0.8f, 0.7f));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        AssetDatabase.CreateAsset(m, "Assets/Resources/FpsMats/Q_" + name + ".mat");
    }

    static void SetupModels()
    {
        // Model import: meshes readable (runtime measures and orients them), animation only on the clip library.
        foreach (var f in Directory.GetFiles("Assets/Resources/Models", "*.fbx", SearchOption.AllDirectories))
        {
            string path = f.Replace('\\', '/');
            var mi = AssetImporter.GetAtPath(path) as ModelImporter; if (mi == null) continue;
            bool anim = path.Contains("/Anim/");
            mi.isReadable = !path.Contains("/Char/") && !anim;
            // The man you play is cut open at load: PlayerBody removes the triangles weighted to his arms
            // and his head so the camera at 1.62 m is not inside his own body. That cut reads the mesh, and
            // every /Char/ model is imported unreadable, so on the phone the cut never ran and the fallback
            // left the shoulder and the neck where the camera sits: his own body across the frame. One
            // character mesh kept readable is a few hundred kilobytes; a body in front of the lens is the
            // whole picture.
            if (path.EndsWith("/Char/Superhero_Male_FullBody.fbx")) mi.isReadable = true;
            mi.importAnimation = anim;
            mi.importBlendShapes = false; mi.importCameras = false; mi.importLights = false;
            if (path.Contains("/Char/") || anim) mi.animationType = ModelImporterAnimationType.Generic;
            // Karim's own mesh is a humanoid character, not a prop: the avatar has to be built from its
            // own bone names or it cannot carry the soldier's humanoid clips at all, and it stands in
            // bind pose with no other symptom. This sits after the rule above because the mesh must not
            // be swept into the Generic branch.
            if (path.Contains("/Karim/"))
            {
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            }
            mi.SaveAndReimport();
        }
        foreach (var f in Directory.GetFiles("Assets/Resources/Models/BldTex", "*Normal.png"))
        {
            var ti = AssetImporter.GetAtPath(f.Replace('\\', '/')) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
        }
        foreach (var f in Directory.GetFiles("Assets/Resources/Models/Char", "*Normal.png"))
        {
            var ti = AssetImporter.GetAtPath(f.Replace('\\', '/')) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
        }
        // Karim's normal map is named like the rest of its set, not *Normal, so the rule above misses it
        foreach (var f in Directory.GetFiles("Assets/Resources/Models/Karim", "*_Normal.png"))
        {
            var ti = AssetImporter.GetAtPath(f.Replace('\\', '/')) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
        }
        AssetDatabase.Refresh();
        var body = new Material(Shader.Find("Standard"));
        body.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Models/Char/T_Superhero_Male_Dark.png"));
        body.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Models/Char/T_Superhero_Male_Normal.png")); body.EnableKeyword("_NORMALMAP");
        body.SetFloat("_Glossiness", 0.25f);
        AssetDatabase.CreateAsset(body, "Assets/Resources/FpsMats/CharBody.mat");
        var eyes = new Material(Shader.Find("Standard"));
        eyes.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Models/Char/T_Eye_Brown.png")); eyes.SetFloat("_Glossiness", 0.8f);
        AssetDatabase.CreateAsset(eyes, "Assets/Resources/FpsMats/CharEyes.mat");
        var brow = new Material(Shader.Find("Standard")); brow.color = new Color(0.08f, 0.06f, 0.05f); brow.SetFloat("_Glossiness", 0.1f);
        AssetDatabase.CreateAsset(brow, "Assets/Resources/FpsMats/CharBrow.mat");
        string T = "Assets/Resources/Models/BldTex/";
        QMat("RedBrick", T + "T_RedBrick_BaseColor.png", T + "T_RedBrick_Normal.png", Color.white, 0.1f, null);
        QMat("RedBrick_Pale", T + "T_RedBrick_BaseColor.png", T + "T_RedBrick_Normal.png", new Color(0.92f, 0.85f, 0.78f), 0.1f, null);
        QMat("Trim", T + "T_Trim_BaseColor.png", T + "T_Trim_Normal.png", Color.white, 0.15f, null);
        QMat("Trim_Dark", T + "T_Trim_BaseColor.png", T + "T_Trim_Normal.png", new Color(0.28f, 0.28f, 0.32f), 0.2f, null);
        QMat("Trim_Green", T + "T_Trim_BaseColor.png", T + "T_Trim_Normal.png", new Color(0.30f, 0.52f, 0.40f), 0.2f, null);
        QMat("Trim_MetalConcrete", T + "T_MetalConcrete_BaseColor.png", T + "T_MetalConcrete_Normal.png", Color.white, 0.3f, null);
        QMat("Concrete", T + "T_Concrete_BaseColor.png", T + "T_Concrete_Normal.png", Color.white, 0.1f, null);
        QMat("InteriorWall", T + "T_Concrete_BaseColor.png", T + "T_Concrete_Normal.png", new Color(0.9f, 0.84f, 0.72f), 0.1f, null);
        QMat("InteriorFloor", T + "T_MarbleFloor_BaseColor.png", null, Color.white, 0.4f, null);
        QMat("Asphalt", T + "T_Concrete_Asphalt_BaseColor.png", null, Color.white, 0.1f, null);
        QMat("Glass", null, null, new Color(0.07f, 0.10f, 0.14f), 0.95f, null);
        string L1 = T + "T_lit_interior_1.png", L2 = T + "T_lit_interior_2.png", D1 = T + "T_dark_interior.png";
        QMat("FakeInterior", L2, null, Color.white, 0.2f, L2);
        QMat("FakeInterior_1", L1, null, Color.white, 0.2f, L1);
        QMat("FakeInterior_2", L2, null, Color.white, 0.2f, L2);
        QMat("FakeInterior_3", D1, null, Color.white, 0.2f, null);
        QMat("FakeInterior_4", L1, null, new Color(1f, 0.9f, 0.75f), 0.2f, L1);
        AssetDatabase.SaveAssets();
    }

    // The approved BLACKOUT title is its own scene and runs before the game scene. The scene asset is
    // generated here, the same way Fps.unity is: no .unity file is committed, so the editor makes it on
    // the build machine the first time it is missing, and the scene list is written in this one place.
    static void SetupTitleSceneOrder()
    {
        const string titlePath = BlackoutTitleScreen.TitleScene;
        if (!File.Exists(titlePath))
        {
            Directory.CreateDirectory("Assets/Scenes");
            var previous = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var title = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                var root = new GameObject("BLACKOUT Title");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, title);
                root.AddComponent<BlackoutTitleScreen>();
                if (!EditorSceneManager.SaveScene(title, titlePath))
                    throw new IOException("Could not save BLACKOUT title scene");
            }
            finally
            {
                EditorSceneManager.CloseScene(title, true);
                if (previous.IsValid() && previous.isLoaded)
                    UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);
            }
        }
        EditorBuildSettings.scenes = new[] {
            new EditorBuildSettingsScene(titlePath, true),
            new EditorBuildSettingsScene(BlackoutTitleScreen.GameScene, true)
        };
    }

    static void ApplySettings()
    {
        SetupTitleSceneOrder();
        PlayerSettings.companyName = "Instinct";
        // One commit can build two feel variants. They get separate package ids so both can sit on
        // the phone at once and he can flip between them instead of reinstalling to compare; the
        // game inside is the same code, only FeelConfig's gravity differs.
        string appId = AppId, product = "BLACKOUT";
        if (FeelConfig.Variant != null && FeelConfig.Variant != "ours")
        {
            appId += "." + FeelConfig.Variant;
            product += " " + FeelConfig.Variant;
        }
        PlayerSettings.productName = product;
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, appId);
        Debug.Log("FEEL: variant " + FeelConfig.Variant + " gravity " + FeelConfig.Gravity + " package " + appId);
        // The version the player reads on the start screen comes from here, so it moves with the build
        // instead of being a constant somebody has to remember to edit. CircleCI sets CIRCLE_BUILD_NUM.
        string ciBuild = System.Environment.GetEnvironmentVariable("CIRCLE_BUILD_NUM");
        // GitLab names the same two things differently. Reading both means the build names itself
        // whichever CI runs it, instead of falling back to 0/local and leaving the start screen
        // unable to say which apk the player is looking at.
        if (string.IsNullOrEmpty(ciBuild)) ciBuild = System.Environment.GetEnvironmentVariable("CI_PIPELINE_IID");
        if (string.IsNullOrEmpty(ciBuild)) ciBuild = "0";
        int ciNum = 0; int.TryParse(ciBuild, out ciNum);
        PlayerSettings.bundleVersion = "0." + ciBuild;
        PlayerSettings.Android.bundleVersionCode = Mathf.Max(1, ciNum);
        // and the commit, so the start screen can name the apk it is running and we can tell which
        // build he is looking at without guessing
        try
        {
            string sha = System.Environment.GetEnvironmentVariable("CIRCLE_SHA1");
            if (string.IsNullOrEmpty(sha)) sha = System.Environment.GetEnvironmentVariable("CI_COMMIT_SHORT_SHA");
            if (string.IsNullOrEmpty(sha)) sha = "local";
            if (sha.Length > 7) sha = sha.Substring(0, 7);
            System.IO.Directory.CreateDirectory("Assets/Resources");
            System.IO.File.WriteAllText("Assets/Resources/buildinfo.txt", sha);
            AssetDatabase.ImportAsset("Assets/Resources/buildinfo.txt");
            Debug.Log("BUILD: stamp " + ciBuild + " " + sha);
        }
        catch (System.Exception e) { Debug.LogWarning("BUILD: no stamp: " + e.Message); }
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        // ARM64 alone, and on Android that means IL2CPP: the 32-bit apk was refused by the phone
        // ("app isn't compatible with your phone"), so the architecture stopped being optional.
        // IL2CPP ran the 8 GB runner out of memory four times at the same lump. That was Bee's C++
        // compile stage, not il2cpp's code conversion, so CI pins Unity to two cores with taskset and
        // this script serialises the conversion with --jobs=1. Managed stripping at High cuts the
        // generated C++ in the first place. Build time is the price and a build that finishes is worth it.
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetIl2CppCompilerConfiguration(UnityEditor.Build.NamedBuildTarget.Android, Il2CppCompilerConfiguration.Release);
        PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.Android, ManagedStrippingLevel.High);
        PlayerSettings.SetAdditionalIl2CppArgs("--jobs=1");
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)26;
        // Same value the proven football build uses (Android 16 page-size rules).
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)33;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[]
        {
            UnityEngine.Rendering.GraphicsDeviceType.Vulkan,
            UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3
        });

        ApplySplash();
        ConfigureSigning();
        AppIcon.Run();
        // before SaveAssets, so the compressed settings are the ones the build reads
        CompressTextures();
        AssetDatabase.SaveAssets();
        EnsureVibratePermission();
        // the CC0 soldier ships as an fbx plus four loose texture maps: build its PBR material here
        SoldierMat.Run();
        GunsMat.Run();
    }

    // The app opens on a black window while Unity starts and loads the first scene. That window is
    // the engine, not the game, and on a phone it is seconds long - he reads it as the game being
    // broken and has said so twice. The Unity splash is the one thing drawn during that time, so it
    // is the one place a logo can be on screen before the game itself draws: put our mark and our
    // background on it instead of leaving a black frame with Unity's.
    static void ApplySplash()
    {
        // ONE WORDMARK, and it is the title screen's. The engine splash used to carry our mark for
        // three seconds before the game drew its own a second later, which on the phone read as the
        // logo coming up twice. The engine splash itself stays on, because it covers the black window
        // while the engine loads and he has already called that window a broken game twice; but it
        // now carries only our background colour and no logo at all, ours or Unity's. The game's own
        // boot and splash screens show the bar and the tagline without the word, so BLACKOUT is drawn
        // once, on the title. The brand png is still the master for the launcher icons and is not
        // touched here.
        try
        {
            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.018f, 0.020f, 0.026f);
            try { PlayerSettings.SplashScreen.showUnityLogo = false; } catch (System.Exception e) { Debug.LogWarning("SPLASH: cannot hide the Unity mark: " + e.Message); }
            PlayerSettings.SplashScreen.logos = new PlayerSettings.SplashScreenLogo[0];
            // read it back and say what actually took: an empty array is the whole point of this
            var back = PlayerSettings.SplashScreen.logos;
            Debug.Log("SPLASH: engine splash on, our background, no logo (logos=" + (back == null ? "null" : back.Length.ToString()) + ", unityLogo=" + PlayerSettings.SplashScreen.showUnityLogo + ")");
        }
        catch (System.Exception e) { Debug.LogWarning("SPLASH: " + e.Message); }
    }

    // The logo has to be a real sprite asset: PlayerSettings cannot serialise one built in memory,
    // which is the trap the launcher icon fell into. The mark is the game's own wordmark now, chosen
    // together with the icon, so the system splash on Android 12 and the frames after it carry one
    // brand instead of the wordmark followed by the old helmet. The helmet stays only as the
    // launcher icon's fallback.
    // Not called today: the engine splash carries no logo at all now. Kept because it is the only
    // path that can put a sprite on the engine splash, and that is the day someone wants one again.
    static Sprite SplashLogo()
    {
        const string src = "Assets/Branding/logo_transparent_2560x960.png", dst = "Assets/AppIcons/splash_logo.png";
        if (!File.Exists(src)) return null;
        Directory.CreateDirectory("Assets/AppIcons");
        // copied on every build, not only when missing: a splash_logo left behind by an older run
        // would keep the old mark on the splash while everything else had already moved on
        File.Copy(src, dst, true);
        AssetDatabase.ImportAsset(dst);
        var ti = AssetImporter.GetAtPath(dst) as TextureImporter;
        if (ti != null && (ti.textureType != TextureImporterType.Sprite || !ti.alphaIsTransparency))
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(dst);
    }

    // One signing key, used by every build, forever: an apk signed with a different key cannot be
    // installed over the one already on the phone. When a release key is configured it lives in the CI
    // secrets and never in the tree, because a keystore in the repository is a keystore anyone can sign
    // with. There is no release key today - it was lost with the GitHub account, and nothing has been
    // published to Play yet - so the build falls back to Unity's debug key rather than refusing to
    // build at all. That key installs and plays; it cannot become the Play upload key later, which is a
    // decision for the day there is something to upload.
    const string KeyAlias = "blackout";

    static void ConfigureSigning()
    {
        string b64 = System.Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_B64");
        string storePass = System.Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PASS");
        string aliasPass = System.Environment.GetEnvironmentVariable("ANDROID_KEY_ALIAS_PASS");

        if (string.IsNullOrEmpty(b64) || string.IsNullOrEmpty(storePass) || string.IsNullOrEmpty(aliasPass))
        {
            UseDebugKey("no release keystore configured");
            return;
        }

        byte[] key;
        try { key = System.Convert.FromBase64String(b64); }
        catch (System.FormatException)
        {
            // a value that is not base64 is not a keystore. Decoding it threw and took the whole build
            // with it, which is how the first run of this pipeline died, so it falls back instead.
            UseDebugKey("no release keystore configured");
            Debug.LogWarning("SIGNING: ANDROID_KEYSTORE_B64 is set but is not valid base64, ignored");
            return;
        }

        // inside the project, not in /tmp: Unity's Android build reads the keystore path from the
        // project and refused a file outside it ("Unable to sign the application; keystore file not
        // found"). The file is written at build time only and git ignores it.
        string dir = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "ci/android");
        System.IO.Directory.CreateDirectory(dir);
        string path = System.IO.Path.Combine(dir, "blackout-release.keystore");
        System.IO.File.WriteAllBytes(path, key);
        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = path;
        PlayerSettings.Android.keystorePass = storePass;
        PlayerSettings.Android.keyaliasName = KeyAlias;
        PlayerSettings.Android.keyaliasPass = aliasPass;
        Debug.Log("SIGNING: keystore from the secrets, " + new System.IO.FileInfo(path).Length + " bytes, alias " + KeyAlias + " package " + PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android));
    }

    // The debug key path: no custom keystore, and an apk rather than an aab, because an aab does not
    // install on a phone by hand and the phone is how this build gets played.
    static void UseDebugKey(string why)
    {
        PlayerSettings.Android.useCustomKeystore = false;
        EditorUserBuildSettings.buildAppBundle = false;
        Debug.Log("FPSPREP signing: debug keystore (" + why + ")");
    }

    // Everything under Resources ships in the apk whether or not a scene points at it, and these were
    // arriving on the phone uncompressed: 305 MB of assets became a 130 MB apk, and the GPU paid for the
    // same thing again at run time. ASTC is compressed in hardware, so one pass here cuts the download
    // and the memory at once. Six-by-six blocks at 512 is the mobile default and the difference on a
    // phone screen is small; normals also get marked as normal maps, because a bump map imported as a
    // colour texture is both wrong on screen and bigger than it needs to be.
    static void CompressTextures()
    {
        string[] roots = { "Assets/Resources", "Assets/BlackoutCity" };
        var paths = new System.Collections.Generic.List<string>();
        foreach (var root in roots)
        {
            if (!Directory.Exists(root)) continue;
            foreach (var f in Directory.GetFiles(root, "*.*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".tga" || ext == ".psd")
                    paths.Add(f.Replace('\\', '/'));
            }
        }

        int done = 0, normals = 0, ui = 0, failed = 0;
        long sourceBytes = 0;
        foreach (var path in paths)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;
            try
            {
                string low = path.ToLowerInvariant();
                bool isNormal = low.Contains("_normal") || low.Contains("_bump");
                bool isUi = low.Contains("/ui/") || low.Contains("/icons/") || low.Contains("/branding/");
                int max = isUi ? 256 : 512;

                if (isNormal && ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    normals++;
                }
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.maxTextureSize = max;

                var android = ti.GetPlatformTextureSettings("Android");
                android.overridden = true;
                android.maxTextureSize = max;
                // UI art carries thin lines and small type, and 6x6 blocks turn both to mush at the size
                // it is drawn: the icons and the HUD get 4x4, which is the same block family at half the
                // block width. Everything else stays 6x6, where the difference is not visible on a phone.
                android.format = isUi ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
                android.compressionQuality = 50;
                ti.SetPlatformTextureSettings(android);

                ti.SaveAndReimport();
                sourceBytes += new FileInfo(path).Length;
                done++;
                if (isUi) ui++;
            }
            catch (System.Exception ex)
            {
                failed++;
                Debug.LogWarning("FPSPREP texture " + path + ": " + ex.Message);
            }
        }

        Debug.Log("FPSPREP textures: " + done + " of " + paths.Count + " set to ASTC (6x6 at 512, ui 4x4 at 256)" +
                  " (normals marked " + normals + ", ui " + ui + ", failed " + failed +
                  "), source " + (sourceBytes / 1048576) + " MB");
    }

    // Haptics need android.permission.VIBRATE. Unity's default manifest does not carry it, so the
    // editor's own template is copied in and the one line added; everything else stays byte for byte.
    static void EnsureVibratePermission()
    {
        try
        {
            string root = System.IO.Path.GetDirectoryName(EditorApplication.applicationPath);
            string[] cands =
            {
                root + "/Data/PlaybackEngines/AndroidPlayer/Apk/AndroidManifest.xml",
                root + "/PlaybackEngines/AndroidPlayer/Apk/AndroidManifest.xml",
                EditorApplication.applicationContentsPath + "/PlaybackEngines/AndroidPlayer/Apk/AndroidManifest.xml"
            };
            string tpl = null;
            foreach (var c in cands) if (System.IO.File.Exists(c)) { tpl = c; break; }
            if (tpl == null) { Debug.LogWarning("VIBRATE: Unity manifest template not found, permission not added"); return; }
            string xml = System.IO.File.ReadAllText(tpl);
            if (!xml.Contains("android.permission.VIBRATE"))
            {
                int close = xml.LastIndexOf("</manifest>");
                if (close < 0) { Debug.LogWarning("VIBRATE: template has no closing manifest tag"); return; }
                xml = xml.Insert(close, "  <uses-permission android:name=\"android.permission.VIBRATE\" />\n");
            }
            // the package comes from the same one place the player settings do, so a test build cannot end up
            // with the game's package and overwrite BLACKOUT on his phone
            xml = xml.Replace("package=\"com.unity3d.player\"", "package=\"" + AppId + "\"");
            Directory.CreateDirectory("Assets/Plugins/Android");
            System.IO.File.WriteAllText("Assets/Plugins/Android/AndroidManifest.xml", xml);
            AssetDatabase.Refresh();
            Debug.Log("VIBRATE: manifest written from " + tpl);
        }
        catch (System.Exception e) { Debug.LogWarning("VIBRATE: " + e.Message); }
    }

    // Probe only: no APK, a few seconds of the car beat, so a failure costs minutes not a build.
    public static void ProbeOnly()
    {
        Prepare();
        Directory.CreateDirectory("Builds");
        CaptureShots();
        EditorApplication.Exit(0);
    }

    // Built from the build method, not from OnLoad: by the time Unity runs -executeMethod the project
    // has finished importing, so the folders are registered and the prefab actually gets written.
    public static void BuildStreetBlock()
    {
        if (!BlackoutCityOnly) return;
        BlackoutEgyptBlockBuilder.VerifyHeadless();
        BlackoutEgyptBlockBuilder.Build();
        BlackoutEgyptBlockBuilder.PublishToResources();
        Debug.Log("CITY: egyptian street block built and published into Resources");
    }

    public static void BuildAndroid()
    {
        Prepare();
        BuildStreetBlock();
        Directory.CreateDirectory("Builds");
        var options = new BuildPlayerOptions
        {
            scenes = new[] { BlackoutTitleScreen.TitleScene, BlackoutTitleScreen.GameScene },
            locationPathName = "Builds/FpsPrototype.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log("BUILD RESULT: " + report.summary.result + " size=" + report.summary.totalSize);
        if (report.summary.result == BuildResult.Succeeded) { CheckVibrate(); CaptureShots(); }
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    // The build for trying a fix, not for measuring one. A second entry point beside BuildAndroid:
    // the release job keeps IL2CPP Release + High stripping and nothing here touches it.
    //
    // Mono was the first thing to try and it cannot be done. Unity's Android Mono backend has no
    // ARM64 at all (the 6.x manual lists Mono support as "Android Armv7", and the Player settings
    // page says ARM64 is enabled only with IL2CPP). Asked for Mono + ARM64 anyway, the editor takes
    // the setting and then fails the build with "Target architecture not specified" - or, with ARMv7
    // also ticked, exits 0 and quietly ships an armeabi-v7a apk. This phone is arm64-only, so a Mono
    // apk either does not build or does not install.
    //
    // What is left that costs build time without changing the code under test:
    //   - the C++ compiler at Debug instead of Release: that is Bee's clang stage, the stage that ran
    //     the 8 GB runner out of memory four times and the largest block of the 32 minute script step
    //   - Minimal managed stripping instead of High, less IL2CPP conversion work to do
    //   - a Development player, which skips the release packaging pass
    // A frame rate, a freeze duration or any other timing read off this apk belongs to this apk and
    // must never be quoted as the release build's. That is the whole reason the release job stays.
    public static void BuildAndroidDev()
    {
        Prepare();
        BuildStreetBlock();
        // after Prepare, because ApplySettings writes the release values back
        PlayerSettings.SetIl2CppCompilerConfiguration(UnityEditor.Build.NamedBuildTarget.Android, Il2CppCompilerConfiguration.Debug);
        PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.Android, ManagedStrippingLevel.Minimal);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        Debug.Log("BUILD: dev variant backend=" + PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android)
            + " stripping=" + PlayerSettings.GetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.Android)
            + " arch=" + PlayerSettings.Android.targetArchitectures + " development=on");
        const string scenePath = "Assets/Scenes/Fps.unity";
        Directory.CreateDirectory("Builds");
        var options = new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            locationPathName = "Builds/FpsPrototype-dev.apk",
            target = BuildTarget.Android,
            options = BuildOptions.Development
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log("BUILD RESULT: " + report.summary.result + " size=" + report.summary.totalSize);
        // no capture pass here: it is a second editor launch, and this build exists to be quick
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    // The permission only counts if it is in the manifest Unity actually merged, so the build says
    // out loud whether it found it. The editor image ships no template to copy, so this also catches
    // the case where the gradle step quietly did nothing.
    public static void CheckVibrate()
    {
        try
        {
            var hits = new System.Collections.Generic.List<string>();
            foreach (var dir in new[] { "Temp", "Assets/Plugins/Android", "Library" })
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var f in Directory.GetFiles(dir, "AndroidManifest.xml", SearchOption.AllDirectories))
                {
                    if (File.ReadAllText(f).Contains("android.permission.VIBRATE")) hits.Add(f);
                }
            }
            if (hits.Count > 0) Debug.Log("VIBRATE: merged manifest carries the permission (" + hits[0] + ")");
            else Debug.LogWarning("VIBRATE: no merged manifest carries the permission, haptics stay silent");
        }
        catch (System.Exception e) { Debug.LogWarning("VIBRATE: check failed " + e.Message); }
    }

    // Real screenshots from inside the game, taken by a second editor process. The build itself runs
    // with -nographics, where a camera cannot render at all, and the workflow file cannot be edited
    // with this token, so the only route is to open a copy of the project under a virtual display.
    // Best effort only: it runs after the APK is finished, under a hard timeout, and never fails the
    // build. The links it prints are read from the job log.
    // The capture runs as its own CI step now: it is a second editor process, and two editor runs
    // inside the build step cannot both fit that step's timeout. An inline call only happens when the
    // job asks for it with BLACKOUT_CAPTURE_INLINE=1.
    public static void CaptureShots()
    {
        if (System.Environment.GetEnvironmentVariable("BLACKOUT_CAPTURE_INLINE") != "1")
        {
            Debug.Log("SHOTS: inline capture off, the capture step runs it");
            return;
        }
        RunCapture();
    }

    // Entry point for the capture step: this process does nothing but the capture.
    public static void CaptureOnly() { RunCapture(); }

    static void RunCapture()
    {
        try
        {
            double mins = (System.DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMinutes;
            if (mins > 100)
            {
                Debug.Log("SHOTS: skipped, " + mins.ToString("F0") + " min into the job, not enough time left");
                return;
            }
            string unity = "/opt/unity/Editor/Unity";
            if (!File.Exists(unity)) { Debug.Log("SHOTS: no editor at " + unity); return; }
            if (!Sh("which xvfb-run").Contains("xvfb-run")) { Debug.Log("SHOTS: xvfb-run is not installed, cannot render headless"); return; }
            const string dst = "/tmp/fpscap";
            // The project's own path, not a guess. The CI image keeps the repo at /root/project while
            // this file said /project, so the capture editor died before it opened anything
            // ("Couldn't set project path to: /root/project/project"): no frames, no clip, and a
            // capture log with nothing in it but the engine banner. The build step never had this
            // problem because it passes $PWD; the capture step and these two paths did.
            string proj = Path.GetDirectoryName(Application.dataPath);
            const string capLog = "/tmp/capture.log";
            if (!Directory.Exists(dst + "/Assets"))
            {
                Debug.Log("SHOTS: copying the project to " + dst);
                Sh("cp -a \"" + proj + "\" " + dst);
            }
            if (!Directory.Exists(dst + "/Assets")) { Debug.Log("SHOTS: project copy failed"); return; }
            // no -quit: the capture is driven by EditorApplication.update and exits the editor itself
            // when the last frame is out. -quit would end the process the moment Run() returned.
            // which passes the capture runs is the job's choice, not this file's. city films the street
            // block on its own; trailer starts the game and runs the stills and then the trailer clip in
            // one editor process; all runs both. Every pass writes Shots/vid/f0000.jpg inside the copy,
            // so each one is copied out to its own folder before the next starts.
            string mode = System.Environment.GetEnvironmentVariable("BLACKOUT_CAPTURE");
            if (string.IsNullOrEmpty(mode)) mode = "city";
            // A job is one editor process: pass, map, route, seconds, output tag. BLACKOUT_CAPTURE_PASSES
            // is map:route:secs,... and each entry becomes its own process and its own folder, so eight
            // passes are eight clips and one failure does not take the others with it.
            var jobs = new System.Collections.Generic.List<string[]>();
            string plist = System.Environment.GetEnvironmentVariable("BLACKOUT_CAPTURE_PASSES");
            if (!string.IsNullOrEmpty(plist))
            {
                foreach (var raw in plist.Split(','))
                {
                    var f = raw.Trim().Split(':');
                    if (f.Length < 3) { Debug.Log("SHOTS: bad pass '" + raw.Trim() + "', want map:route:secs"); continue; }
                    jobs.Add(new string[] { "trailer", f[0].Trim(), f[1].Trim(), f[2].Trim(), (f[0].Trim() + "_" + f[1].Trim()).ToLowerInvariant() });
                }
                // the stills are the frames that answer "did the hands change", so a full run keeps them
                if (mode == "all") jobs.Add(new string[] { "trailer", "", "", "", "" });
                Debug.Log("SHOTS: " + jobs.Count + " capture passes from BLACKOUT_CAPTURE_PASSES");
            }
            else
            {
                var passes = new System.Collections.Generic.List<string>();
                if (mode == "all") { passes.Add("city"); passes.Add("trailer"); }
                else passes.Add(mode);
                foreach (var one in passes) jobs.Add(new string[] { one, "", "", "", "" });
            }
            foreach (var job in jobs)
            {
                string pass = job[0];
                string tag = job[4];
                double spent = (System.DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMinutes;
                if (spent > 300) { Debug.Log("SHOTS: " + pass + " skipped, " + spent.ToString("F0") + " min into the job"); continue; }
                // "hands" is the viewmodel proof: it renders the arms holding the game's own weapon
                // models and needs no apk, no map and no game. It is the same second-editor route.
                bool hands = pass == "hands";
                string env = hands ? "BLACKOUT_HANDS=1 " : (pass == "city" ? "BLACKOUT_CITY=1 " : "BLACKOUT_TRAILER=1 ");
                if (tag.Length > 0)
                    env += "BLACKOUT_CAPTURE_MAP=" + job[1] + " BLACKOUT_CAPTURE_ROUTE=" + job[2]
                        + " BLACKOUT_CAPTURE_SECS=" + job[3] + " BLACKOUT_CAPTURE_PASS=" + tag + " ";
                Debug.Log("SHOTS: capture pass " + pass);
                string method = hands ? "HandsProof.Run" : "ShotCapture.Run";
                string cmd = env + "timeout 2400 xvfb-run -a " + unity + " -batchmode -force-glcore -projectPath " + dst
                    + " -executeMethod " + method + " -logFile " + capLog;
                Debug.Log("SHOTS: starting " + cmd);
                Debug.Log(Sh(cmd));
                // the capture process writes its frames inside the project copy, so the clip frames have
                // to be brought back out where the workflow can encode them
                string sub = tag.Length > 0 ? "Builds/" + tag : (pass == "city" ? "Builds/cityframes" : "Builds/vidframes");
                try
                {
                    const string srcVid = "/tmp/fpscap/Shots/vid";
                    // a tagged pass writes into its own folder under Shots/vid, so the frames of one pass
                    // can never be mixed into another's clip
                    string srcTag = tag.Length > 0 ? srcVid + "/" + tag : srcVid;
                    if (Directory.Exists(srcTag))
                    {
                        Directory.CreateDirectory(sub);
                        var files = Directory.GetFiles(srcTag, "*.png");
                        System.Array.Sort(files);
                        foreach (var f in files) File.Copy(f, sub + "/" + Path.GetFileName(f), true);
                        Debug.Log("SHOTS: " + pass + " wrote " + files.Length + " frames, copied to " + sub);
                        try { Directory.Delete(srcVid, true); } catch { }
                    }
                    else Debug.Log("SHOTS: " + pass + " wrote no video frames");
                }
                catch (System.Exception e) { Debug.LogWarning("SHOTS: " + pass + " frame copy failed " + e.Message); }
                string log = "";
                try { log = File.ReadAllText(capLog); } catch { }
                foreach (var line in log.Split('\n'))
                    if (line.Contains("SHOTS:") || line.Contains("SHOTLINK") || line.Contains("SHOT ") || line.Contains("SHOTB64 ")
                        || line.Contains("ARMS:") || line.Contains("SOLDIER") || line.Contains("ANIMCHECK") || line.Contains("VIEWMODEL:")
                        || line.Contains("FEETBONES") || line.Contains("GROUNDSPAWN") || line.Contains("ENHTIME")
                        || line.Contains("ENHANCE") || line.Contains("GRENADE") || line.Contains("TRAILER:")
                        || line.Contains("HANDS:") || line.Contains("HANDS PROOF") || line.Contains("CITY:") || line.Contains("[BLACKOUT]") || line.Contains("HAYYHUMAN") || line.Contains("HUMANGUN")) Debug.Log("[" + pass + "] " + line.Trim());
                // when nothing above matched, the editor died before it could say anything: the tail of
                // its own log is the only thing that explains why
                var all = log.Split('\n');
                int from = Mathf.Max(0, all.Length - 60);
                Debug.Log("SHOTS: " + pass + " capture.log tail, " + all.Length + " lines");
                for (int i = from; i < all.Length; i++) Debug.Log("[tail] " + all[i].Trim());
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("SHOTS: skipped: " + e.Message);
        }
    }

    static string Sh(string cmd)
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo("bash", "-lc " + Quote(cmd));
            psi.RedirectStandardOutput = true; psi.RedirectStandardError = true; psi.UseShellExecute = false;
            var p = System.Diagnostics.Process.Start(psi);
            string outp = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            p.WaitForExit(1000000);
            return outp;
        }
        catch (System.Exception e) { return "SH: " + e.Message; }
    }

    static string Quote(string s) { return "'" + s.Replace("'", "'\\''") + "'"; }
}
