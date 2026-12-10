// BLACKOUT — Egyptian street block builder (Unity 6, Built-in RP)
// Menu: BLACKOUT > Build Egyptian Street Block
// Builds a night street canyon from the Poly Haven CC0 modular facade kit + props,
// writes materials, saves a prefab and a scene. Safe to re-run.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class BlackoutEgyptBlockBuilder : EditorWindow
{
    const string Root       = "Assets/BlackoutCity";
    const string ModelDir   = Root + "/Models/PH";
    const string TexDir     = Root + "/Textures";
    const string MatDir     = Root + "/Materials";
    const string PrefabDir  = Root + "/Prefabs";
    const string SceneDir   = Root + "/Scenes";
    const string SignDir    = Root + "/Textures/Signs";

    static readonly string[] ArabicSigns = {
        "مطعم الأصيل","كشري التحرير","بقالة النور","صيدلية الشفاء","مخبز الفطير",
        "ورشة نجارة","حلاق الأسطى","كافيه النيل","عطارة ابن سينا","مكتبة المعارف",
        "جزارة الحاج","توكيل موبايل","ملابس رجالي","بصريات النصر"
    };

    static readonly string[] WallBays = {
        "wall_window_centered_large_01","wall_window_centered_large_02",
        "wall_window_centered_small_01","wall_window_centered_small_02",
        "wall_window_centered_double_01","wall_window_centered_double_02",
        "wall_window_offset_small_01","wall_window_offset_small_03"
    };
    static readonly string[] WallBaysTop = {
        "wall_window_centered_large_03","wall_window_centered_small_03",
        "wall_window_centered_double_03","wall_window_offset_small_05"
    };
    static readonly string[] GroundBays = {
        "wall_door_centered_large_01","wall_door_centered_small_01",
        "wall_door_offset_small_01","wall_door_window_small_01"
    };

    static readonly Color[] Tints = {
        Color.white, new Color(0.95f,0.90f,0.80f), new Color(0.89f,0.76f,0.53f),
        new Color(0.71f,0.35f,0.23f), new Color(0.82f,0.84f,0.83f),
        new Color(0.86f,0.79f,0.66f), new Color(0.78f,0.71f,0.56f)
    };

    // scene layout
    const float RoadWidth   = 9f;
    const float SidewalkW   = 3f;
    const float StreetMinX  = -40f;
    const float StreetMaxX  = 44f;
    const float PoleSpacing = 11f;

    Dictionary<string, GameObject> modules = new Dictionary<string, GameObject>();
    Dictionary<string, Material>   matCache = new Dictionary<string, Material>();
    Transform blockRoot;

    [MenuItem("BLACKOUT/Build Egyptian Street Block")]
    public static void Build()
    {
        var builder = CreateInstance<BlackoutEgyptBlockBuilder>();
        try { builder.Run(); }
        finally { DestroyImmediate(builder); }
    }

    // the build machine has no menu, so the same check runs from the build script and only logs
    public static void VerifyHeadless()
    {
        var builder = CreateInstance<BlackoutEgyptBlockBuilder>();
        try { builder.VerifyAssets(); }
        catch (System.Exception e) { Debug.LogError("[BLACKOUT] verify failed: " + e); }
        finally { DestroyImmediate(builder); }
    }

    [MenuItem("BLACKOUT/Verify Block Assets")]
    public static void Verify()
    {
        var builder = CreateInstance<BlackoutEgyptBlockBuilder>();
        try { builder.VerifyAssets(); }
        finally { DestroyImmediate(builder); }
    }

    public void VerifyAssets()
    {
        var missing = new List<string>();
        if (!LoadFacadeKit()) missing.Add(ModelDir + "/modular_urban_apartments_facade.fbx");
        else
        {
            string[] need = { "base_standard_01","dado_standard_standard_01","cornice_standard_standard_01",
                              "crown_standard_standard_01","wall_standard_corner_large_01" };
            foreach (var n in need) if (!modules.ContainsKey(n)) missing.Add("module " + n);
            foreach (var n in WallBays) if (!modules.ContainsKey(n)) missing.Add("module " + n);
            foreach (var n in WallBaysTop) if (!modules.ContainsKey(n)) missing.Add("module " + n);
            foreach (var n in GroundBays) if (!modules.ContainsKey(n)) missing.Add("module " + n);
        }
        string[] props = { "exterior_aircon_unit","rollershutter_door","metal_trash_can","trashbag","covered_car",
                           "plastic_monobloc_chair_01","concrete_road_barrier","portable_generator",
                           "standing_chalkboard_01","water_manhole_cover","planter_pot_clay","old_tyre","utility_box_01" };
        foreach (var id in props) if (Prop(id) == null) missing.Add("prop " + id);

        string[] tex = { "concrete/concrete_diff_1k.jpg","asphalt_04/asphalt_04_diff_1k.jpg",
                         "concrete_pavement_02/concrete_pavement_02_diff_1k.jpg",
                         "Signs/sign_01.png","Signs/awning_red.png" };
        foreach (var t in tex) if (LoadTex(TexDir + "/" + t) == null) missing.Add("texture " + t);

        if (missing.Count == 0) Debug.Log("[BLACKOUT] assets OK");
        else foreach (var m in missing) Debug.LogError("[BLACKOUT] missing: " + m);
        if (!Application.isBatchMode)
            EditorUtility.DisplayDialog("BLACKOUT verify",
                missing.Count == 0 ? "All assets present." : missing.Count + " missing - see Console.", "OK");
    }

    void Run()
    {
        Directory.CreateDirectory(MatDir);
        Directory.CreateDirectory(PrefabDir);
        Directory.CreateDirectory(SceneDir);
        // the three folders above are gitignored, so on a fresh checkout they are made here for the
        // first time and the AssetDatabase has never seen them. Saving a prefab or a scene into a
        // folder the database does not know fails without throwing, which is how the street block
        // ended up "not written" on a build machine while working by hand.
        AssetDatabase.Refresh();
        // Directory.CreateDirectory above makes the folders on disk, and the AssetDatabase can still
        // refuse to register an empty one: a prefab or a material saved into a folder the database
        // does not know fails without throwing, which is what has been failing every build since #70
        // with "BlackoutEgyptBlock.prefab was not written". AssetDatabase.CreateFolder registers the
        // folder properly, and the placeholder file keeps it from ever being empty again.
        foreach (var dir in new[] { MatDir, PrefabDir, SceneDir })
        {
            if (AssetDatabase.IsValidFolder(dir)) continue;
            if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets", "BlackoutCity");
            string leaf = dir.Substring(dir.LastIndexOf('/') + 1);
            string made = AssetDatabase.CreateFolder(Root, leaf);
            AssetDatabase.Refresh();
            Debug.Log("CITY: folder " + dir + " registered as " + (string.IsNullOrEmpty(made) ? "FAILED" : made));
            if (!AssetDatabase.IsValidFolder(dir)) Debug.LogError("CITY: " + dir + " still unknown to the AssetDatabase after creating it");
        }

        if (!LoadFacadeKit())
        {
            if (Application.isBatchMode)
                Debug.LogError("[BLACKOUT] facade kit missing at " + ModelDir + "/modular_urban_apartments_facade.fbx, the street block was not built");
            else
                EditorUtility.DisplayDialog("BLACKOUT",
                    "Facade kit not found at " + ModelDir + "/modular_urban_apartments_facade.fbx\n" +
                    "Copy the Poly Haven FBX files into Assets/BlackoutCity/Models/PH first.", "OK");
            return;
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        blockRoot = new GameObject("BlackoutEgyptBlock").transform;

        BuildGround();
        int buildings = BuildStreet();
        BuildPolesAndWires();
        BuildProps();
        BuildCars(RoadWidth * 0.5f + SidewalkW);
        BuildLighting();

        // the materials below are made in memory, and a prefab can only hold a reference to an asset:
        // save every one of them first, or the street reloads white in the player
        SaveMaterialsAsAssets();

        // prefab
        string prefabPath = PrefabDir + "/BlackoutEgyptBlock.prefab";
        var savedPrefab = PrefabUtility.SaveAsPrefabAsset(blockRoot.gameObject, prefabPath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        if (savedPrefab == null || !File.Exists(prefabPath))
            Debug.LogError("CITY: prefab save came back " + (savedPrefab == null ? "null" : "not null") +
                           " but " + prefabPath + " is not on disk");
        else
            Debug.Log("CITY: prefab written " + prefabPath + " (" + new FileInfo(prefabPath).Length + " bytes)");

        string scenePath = SceneDir + "/BlackoutEgyptBlock.unity";
        EditorSceneManager.SaveScene(scene, scenePath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[BLACKOUT] Built {buildings} buildings. Prefab: {prefabPath}  Scene: {scenePath}");
        if (!Application.isBatchMode)
            EditorUtility.DisplayDialog("BLACKOUT",
                $"Street block built.\n\nBuildings: {buildings}\nPrefab: {prefabPath}\nScene: {scenePath}", "OK");
    }

    // Every renderer in the block points at a material this builder made in memory. Saving them as
    // assets keeps the prefab's references alive across a reload, which is exactly what a player build
    // does. The name is sanitised because the cache keys carry '|' and colour text.
    void SaveMaterialsAsAssets()
    {
        var seen = new HashSet<Material>();
        int saved = 0;
        foreach (var r in blockRoot.GetComponentsInChildren<Renderer>(true))
        {
            foreach (var m in r.sharedMaterials)
            {
                if (m == null || !seen.Add(m) || AssetDatabase.Contains(m)) continue;
                string safe = System.Text.RegularExpressions.Regex.Replace(m.name, "[^A-Za-z0-9_]+", "_");
                AssetDatabase.CreateAsset(m, MatDir + "/" + safe + "_" + saved + ".mat");
                saved++;
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[BLACKOUT] saved " + saved + " materials as assets");
    }

    // The player loads the block out of Resources, so the prefab has to be copied there before the
    // export. Build Automation has no menu and no second editor process, so this runs from the build
    // hook, and a missing prefab throws on purpose: an APK without the street is worse than a build
    // that fails and says why.
    public static void PublishToResources()
    {
        const string src = PrefabDir + "/BlackoutEgyptBlock.prefab";
        const string dst = "Assets/Resources/Maps/BlackoutEgyptBlock.prefab";
        if (!File.Exists(src))
            throw new System.Exception("CITY: " + src + " was not written, refusing to build without the street block" +
                " (facade kit " + (File.Exists(ModelDir + "/modular_urban_apartments_facade.fbx") ? "present" : "MISSING") +
                ", Prefabs folder " + (AssetDatabase.IsValidFolder(PrefabDir) ? "ok" : "MISSING") + ")");
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Maps")) AssetDatabase.CreateFolder("Assets/Resources", "Maps");
        AssetDatabase.DeleteAsset(dst);
        if (!AssetDatabase.CopyAsset(src, dst))
            throw new System.Exception("CITY: could not copy " + src + " to " + dst);
        AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("CITY: street block published to " + dst);
    }

    // ---------------------------------------------------------------- loading
    bool LoadFacadeKit()
    {
        modules.Clear();
        string kitPath = ModelDir + "/modular_urban_apartments_facade.fbx";
        var kit = AssetDatabase.LoadAssetAtPath<GameObject>(kitPath);
        if (kit == null) return false;

        foreach (var t in kit.GetComponentsInChildren<Transform>(true))
        {
            if (t == kit.transform) continue;
            if (t.GetComponent<MeshRenderer>() == null) continue;
            if (modules.ContainsKey(t.name)) continue;
            modules[t.name] = t.gameObject;
        }
        Debug.Log($"[BLACKOUT] facade modules: {modules.Count}");
        return modules.Count > 20;
    }

    GameObject Prop(string id, string fbx = null)
    {
        string path = $"{ModelDir}/{id}/{(fbx ?? id)}.fbx";
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (go == null) { Debug.LogWarning("[BLACKOUT] missing model " + path); return null; }
        return go;
    }

    // ---------------------------------------------------------------- materials
    Material Mat(string key, string albedo, string normal = null, string ao = null, Color? tint = null, float smooth = 0.15f)
    {
        if (matCache.TryGetValue(key, out var cached)) return cached;

        var sh = Shader.Find("Standard");
        if (sh == null)
        {
            sh = Shader.Find("Diffuse");
            Debug.LogError("[BLACKOUT] Standard shader missing - is the project on Built-in RP? falling back to " +
                           (sh != null ? sh.name : "nothing"));
        }
        if (sh == null) sh = Shader.Find("Unlit/Color");
        var m = new Material(sh);
        var texA = LoadTex(albedo);
        if (texA != null) m.SetTexture("_MainTex", texA);
        var texN = LoadTex(normal);
        if (texN != null) { m.SetTexture("_BumpMap", texN); m.EnableKeyword("_NORMALMAP"); }
        var texO = LoadTex(ao);
        if (texO != null) { m.SetTexture("_OcclusionMap", texO); m.EnableKeyword("_OCCLUSIONMAP"); }
        m.SetFloat("_Glossiness", smooth);
        m.SetFloat("_Metallic", 0.02f);
        if (tint.HasValue) m.color = tint.Value;
        matCache[key] = m;
        return m;
    }

    Texture2D LoadTex(string file)
    {
        if (string.IsNullOrEmpty(file)) return null;
        string p = file.StartsWith("Assets/") ? file : TexDir + "/" + file;
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }

    Material TintedModuleMat(Material src, Color tint)
    {
        if (src == null) return null;
        string key = src.name + "|" + tint.ToString();
        if (matCache.TryGetValue(key, out var cached)) return cached;
        var m = new Material(src);
        m.color = tint;
        matCache[key] = m;
        return m;
    }

    // ---------------------------------------------------------------- geometry helpers
    GameObject PlaceModule(string name, Vector3 pos, Transform parent, Color? tint = null, float yRot = 0f)
    {
        if (!modules.TryGetValue(name, out var src))
        {
            Debug.LogWarning("[BLACKOUT] missing module " + name);
            return null;
        }
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
        if (inst == null) inst = Object.Instantiate(src);
        inst.transform.SetParent(parent, false);

        // normalise: 3 m wide modules, ground on y=0, centred on x/z
        var rs = inst.GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            bool wide = name.StartsWith("wall_") || name.StartsWith("base_") || name.StartsWith("dado_")
                     || name.StartsWith("cornice_") || name.StartsWith("crown_");
            if (wide && b.size.x > 0.05f)
            {
                float k = 3f / b.size.x;
                if (Mathf.Abs(k - 1f) > 0.01f) inst.transform.localScale *= k;
                b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            }
            Vector3 shift = new Vector3(b.center.x, b.min.y, b.center.z) - inst.transform.position;
            inst.transform.position -= shift;
        }
        inst.transform.localPosition = pos;
        inst.transform.localRotation = Quaternion.Euler(0f, yRot, 0f);

        if (tint.HasValue)
        {
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null) { mats[i] = TintedModuleMat(mats[i], tint.Value); }
                r.sharedMaterials = mats;
            }
        }
        return inst;
    }

    static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        // the collider stays: this block is a playable map now, and without it the player and the
        // squad fall straight through the road
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    // ---------------------------------------------------------------- ground / road
    void BuildGround()
    {
        var groundMat = Mat("M_Ground", "concrete/concrete_diff_1k.jpg", "concrete/concrete_nor_gl_1k.jpg", "concrete/concrete_arm_1k.jpg", new Color(0.12f,0.13f,0.15f), 0.1f);
        Box(blockRoot, "Ground", new Vector3(0,-0.12f,0), new Vector3(600,0.2f,600), groundMat);

        var roadMat = Mat("M_Road", "asphalt_04/asphalt_04_diff_1k.jpg", "asphalt_04/asphalt_04_nor_gl_1k.jpg", "asphalt_04/asphalt_04_arm_1k.jpg", new Color(0.85f,0.85f,0.88f), 0.08f);
        roadMat.mainTextureScale = new Vector2(12f, 2f);
        Box(blockRoot, "Road", new Vector3(2,-0.02f,0), new Vector3(StreetMaxX - StreetMinX + 40f, 0.04f, RoadWidth), roadMat);

        Box(blockRoot, "RoadCross", new Vector3(46,-0.02f,0), new Vector3(RoadWidth, 0.04f, 80f), roadMat);

        var walkMat = Mat("M_Sidewalk", "concrete_pavement_02/concrete_pavement_02_diff_1k.jpg",
            "concrete_pavement_02/concrete_pavement_02_nor_gl_1k.jpg",
            "concrete_pavement_02/concrete_pavement_02_arm_1k.jpg", new Color(0.72f,0.70f,0.66f), 0.12f);
        walkMat.mainTextureScale = new Vector2(10f, 1f);
        float zEdge = RoadWidth * 0.5f + SidewalkW * 0.5f;
        Box(blockRoot, "SidewalkN", new Vector3(2, 0.06f, -zEdge), new Vector3(StreetMaxX - StreetMinX + 40f, 0.12f, SidewalkW), walkMat);
        Box(blockRoot, "SidewalkS", new Vector3(2, 0.06f,  zEdge), new Vector3(StreetMaxX - StreetMinX + 40f, 0.12f, SidewalkW), walkMat);

        var kerbMat = Mat("M_Kerb", null, null, null, new Color(0.66f,0.64f,0.60f), 0.1f);
        Box(blockRoot, "KerbN", new Vector3(2, 0.08f, -(RoadWidth*0.5f+0.08f)), new Vector3(StreetMaxX - StreetMinX + 40f, 0.16f, 0.16f), kerbMat);
        Box(blockRoot, "KerbS", new Vector3(2, 0.08f,  (RoadWidth*0.5f+0.08f)), new Vector3(StreetMaxX - StreetMinX + 40f, 0.16f, 0.16f), kerbMat);
    }

    // ---------------------------------------------------------------- buildings
    // Random.InitState moves Unity's one global generator, and everything that runs after this street
    // would come out on this street's numbers. The seed stays, because the street has to be the same
    // every build; only the generator's state is put back when the street is done.
    int BuildStreet()
    {
        var prev = Random.state;
        try { return BuildStreetSeeded(); }
        finally { Random.state = prev; }
    }

    int BuildStreetSeeded()
    {
        float line = RoadWidth * 0.5f + SidewalkW;   // building line
        int count = 0;
        float x = StreetMinX;
        int seed = 20261208;
        Random.InitState(seed);

        while (x < StreetMaxX)
        {
            int bays   = Random.Range(3, 5);
            int floors = Random.Range(4, 7);
            BuildBuilding(x, bays, floors, -1f, line, count);
            BuildBuilding(x + Random.Range(0f, 1.6f), bays, floors, 1f, line, count + 100);
            count++;
            x += bays * 3f + (Random.value < 0.2f ? 2.2f : 0.35f);
        }
        BuildCornerWing(StreetMaxX + 1.5f, -1f, line);
        BuildCornerWing(StreetMaxX + 1.5f,  1f, line);
        return count * 2;
    }

    void BuildBuilding(float x0, int bays, int floors, float side, float line, int id)
    {
        var g = new GameObject($"Bldg_{id}_{(side>0?"S":"N")}").transform;
        g.SetParent(blockRoot, false);
        g.localPosition = new Vector3(x0, 0, side * line);
        g.localRotation = Quaternion.Euler(0, side > 0 ? 180f : 0f, 0f);

        float W = bays * 3f, H = floors * 3f;
        Color tint = Tints[Random.Range(0, Tints.Length)];

        // solid volume + roof
        var wallMat = Mat("M_WallBack", null, null, null, new Color(0.16f,0.13f,0.10f), 0.05f);
        Box(g, "Volume", new Vector3(W*0.5f, H*0.5f, -4.85f), new Vector3(W, H, 9f), wallMat);
        var roofMat = Mat("M_Roof", null, null, null, new Color(0.42f,0.40f,0.36f), 0.08f);
        Box(g, "Roof", new Vector3(W*0.5f, H+0.17f, -4.65f), new Vector3(W+0.3f, 0.35f, 9.3f), roofMat);
        Box(g, "Parapet", new Vector3(W*0.5f, H+0.75f, -0.1f), new Vector3(W+0.3f, 0.85f, 0.25f), roofMat);

        for (int b = 0; b < bays; b++)
        {
            float px = b*3f + 1.5f;

            PlaceModule("base_standard_01", new Vector3(px, 0f, 0f), g);
            PlaceModule("dado_standard_standard_01", new Vector3(px, 0.75f, 0f), g);
            PlaceModule(GroundBays[Random.Range(0, GroundBays.Length)], new Vector3(px, 1.25f, 0f), g, tint);

            // dark interior behind the opening so windows are not black holes
            var interior = Mat("M_Interior", null, null, null, new Color(0.10f,0.08f,0.06f), 0.02f);
            Box(g, "Interior", new Vector3(px, 2.4f, -0.3f), new Vector3(2.9f, 2.6f, 0.05f), interior);

            // roller shutter in front of some shops
            if (Random.value < 0.55f)
            {
                var sh = Prop("rollershutter_door");
                if (sh != null)
                {
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(sh);
                    inst.transform.SetParent(g, false);
                    inst.transform.localPosition = new Vector3(px, 1.35f, 0.18f);
                    inst.transform.localRotation = Quaternion.Euler(0, 180f, 0);
                }
            }

            // Arabic shop sign + light
            if (Random.value < 0.85f)
            {
                var signTex = LoadTex(SignDir + $"/sign_{(b + id) % 10 + 1:00}.png");
                if (signTex != null)
                {
                    var mat = new Material(Shader.Find("Unlit/Texture"));
                    mat.mainTexture = signTex;
                    var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    quad.name = "ShopSign";
                    quad.transform.SetParent(g, false);
                    quad.transform.localPosition = new Vector3(px, 3.95f, 0.16f);
                    quad.transform.localRotation = Quaternion.Euler(0, 180f, 0);
                    quad.transform.localScale = new Vector3(2.7f, 0.62f, 1f);
                    Object.DestroyImmediate(quad.GetComponent<Collider>());
                    quad.GetComponent<Renderer>().sharedMaterial = mat;

                    var l = new GameObject("ShopLight").AddComponent<Light>();
                    l.transform.SetParent(g, false);
                    l.transform.localPosition = new Vector3(px, 3.4f, 1.7f);
                    l.type = LightType.Point; l.range = 6f; l.intensity = 1.5f;
                    l.color = new Color(1f, 0.79f, 0.47f);
                    l.shadows = LightShadows.None;
                }
            }

            // awning
            if (Random.value < 0.4f)
            {
                var awTex = LoadTex(SignDir + "/awning_red.png");
                if (awTex != null)
                {
                    var awMat = Mat("M_Awning", null, null, null, Color.white, 0.1f);
                    if (awMat != null)
                    {
                        awMat.mainTexture = awTex;
                        var aw = Box(g, "Awning", new Vector3(px, 3.35f, 0.75f), new Vector3(2.8f, 0.05f, 1.35f), awMat);
                        aw.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
                    }
                }
            }
        }

        for (int f = 1; f < floors; f++)
        {
            float y = f * 3f;
            for (int b = 0; b < bays; b++)
            {
                float px = b*3f + 1.5f;
                string bay = (f == floors-1)
                    ? WallBaysTop[Random.Range(0, WallBaysTop.Length)]
                    : WallBays[Random.Range(0, WallBays.Length)];
                PlaceModule(bay, new Vector3(px, y, 0f), g, tint);

                // glass / lit interior plane behind the window
                bool lit = Random.value < 0.32f;
                var glassMat = Mat(lit ? "M_WindowLit" : "M_WindowDark", null, null, null,
                    lit ? new Color(1f, 0.83f, 0.58f) : new Color(0.09f, 0.11f, 0.16f), 0.6f);
                Box(g, "Glass", new Vector3(px, y + 1.5f, -0.28f), new Vector3(2.6f, 2.4f, 0.04f), glassMat);

                // AC unit
                if (Random.value < 0.35f)
                {
                    var ac = Prop("exterior_aircon_unit");
                    if (ac != null)
                    {
                        var inst = (GameObject)PrefabUtility.InstantiatePrefab(ac);
                        inst.transform.SetParent(g, false);
                        inst.transform.localPosition = new Vector3(px + (Random.value < 0.5f ? 1.0f : -1.0f), y + 0.55f, 0.32f);
                        inst.transform.localRotation = Quaternion.Euler(0, 180f, 0);
                    }
                }
            }

            var slabMat = Mat("M_Slab", null, null, null, new Color(0.48f,0.45f,0.41f), 0.1f);
            Box(g, "FloorSlab", new Vector3(W*0.5f, y, 0.06f), new Vector3(W, 0.18f, 0.3f), slabMat);
        }

        for (int b = 0; b < bays; b++)
        {
            float px = b*3f + 1.5f;
            PlaceModule("cornice_standard_standard_01", new Vector3(px, H + 0.1f, 0f), g);
            PlaceModule("crown_standard_standard_01", new Vector3(px, H + 0.2f, 0f), g);
        }

        // roof clutter: water tanks, dishes
        var tankMat = Mat("M_Tank", null, null, null, new Color(0.10f,0.10f,0.11f), 0.4f);
        for (int i = 0; i < 3; i++)
        {
            var tank = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tank.name = "WaterTank";
            tank.transform.SetParent(g, false);
            tank.transform.localPosition = new Vector3(1f + Random.value*(W-2f), H + 0.85f, -1.5f - Random.value*5f);
            tank.transform.localScale = new Vector3(0.84f, 0.475f, 0.84f);
            Object.DestroyImmediate(tank.GetComponent<Collider>());
            tank.GetComponent<Renderer>().sharedMaterial = tankMat;
        }
    }

    // ---------------------------------------------------------------- poles, wires
    void BuildPolesAndWires()
    {
        var poleMat = Mat("M_Pole", null, null, null, new Color(0.42f,0.39f,0.35f), 0.1f);
        var wireMat = Mat("M_Wire", null, null, null, new Color(0.05f,0.05f,0.05f), 0.2f);
        float line = RoadWidth*0.5f + SidewalkW;
        var wireParent = new GameObject("Wires").transform; wireParent.SetParent(blockRoot, false);

        for (float px = StreetMinX; px <= StreetMaxX; px += PoleSpacing)
        {
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "Pole";
            pole.transform.SetParent(blockRoot, false);
            pole.transform.localPosition = new Vector3(px, 3.7f, -(line + 0.35f));
            pole.transform.localScale = new Vector3(0.18f, 3.7f, 0.18f);
            Object.DestroyImmediate(pole.GetComponent<Collider>());
            pole.GetComponent<Renderer>().sharedMaterial = poleMat;

            Box(blockRoot, "PoleArm", new Vector3(px, 6.9f, -(line+0.35f)), new Vector3(1.5f, 0.08f, 0.08f), poleMat);

            var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lamp.name = "StreetLamp";
            lamp.transform.SetParent(blockRoot, false);
            lamp.transform.localPosition = new Vector3(px, 5.6f, -(line - 0.25f));
            lamp.transform.localScale = Vector3.one * 0.38f;
            Object.DestroyImmediate(lamp.GetComponent<Collider>());
            var lampMat = new Material(Shader.Find("Standard"));
            lampMat.color = new Color(1f, 0.94f, 0.82f);
            lampMat.EnableKeyword("_EMISSION");
            lampMat.SetColor("_EmissionColor", new Color(1f, 0.85f, 0.63f) * 3f);
            lamp.GetComponent<Renderer>().sharedMaterial = lampMat;

            var l = new GameObject("LampLight").AddComponent<Light>();
            l.transform.SetParent(blockRoot, false);
            l.transform.localPosition = new Vector3(px, 5.5f, -(line - 0.6f));
            l.type = LightType.Point; l.range = 26f; l.intensity = 3.5f;
            l.color = new Color(1f, 0.82f, 0.63f); l.shadows = LightShadows.None;

            // catenary wires to the next pole
            if (px + PoleSpacing <= StreetMaxX)
            {
                for (int i = 0; i < 3; i++)
                {
                    var go = new GameObject("Wire");
                    go.transform.SetParent(wireParent, false);
                    var lr = go.AddComponent<LineRenderer>();
                    lr.material = wireMat;
                    lr.widthMultiplier = 0.03f;
                    lr.positionCount = 9;
                    float y = 6.2f + i * 0.22f;
                    for (int s = 0; s < 9; s++)
                    {
                        float t = s / 8f;
                        float wx = Mathf.Lerp(px, px + PoleSpacing, t);
                        float wz = Mathf.Lerp(-(line+0.3f), -(line+0.3f), t);
                        float wy = y - Mathf.Sin(t * Mathf.PI) * 0.85f;
                        lr.SetPosition(s, new Vector3(wx, wy, wz));
                    }
                }
            }
        }
    }

    // ---------------------------------------------------------------- props
    void BuildProps()
    {
        float line = RoadWidth*0.5f + SidewalkW;
        string[] ids = { "plastic_monobloc_chair_01","metal_trash_can","trashbag","portable_generator",
                         "standing_chalkboard_01","planter_pot_clay","old_tyre","utility_box_01",
                         "concrete_road_barrier","water_manhole_cover","covered_car" };
        var parent = new GameObject("Props").transform; parent.SetParent(blockRoot, false);

        for (float x = StreetMinX; x <= StreetMaxX; x += 2.4f)
        {
            if (Random.value > 0.55f) continue;
            float side = Random.value < 0.5f ? -1f : 1f;
            string id = ids[Random.Range(0, ids.Length)];
            var src = Prop(id);
            if (src == null) continue;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = new Vector3(x, 0.1f, side * (line - 0.9f));
            inst.transform.localRotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
            inst.name = "Prop_" + id;
        }
    }

    // ---------------------------------------------------------------- corners
    // A perpendicular wing that wraps the block around the cross street.
    // The joint bay uses the kit's real corner modules so the two facades meet cleanly.
    void BuildCornerWing(float cornerX, float side, float line)
    {
        var g = new GameObject("CornerWing_" + (side > 0 ? "S" : "N")).transform;
        g.SetParent(blockRoot, false);
        g.localPosition = new Vector3(cornerX, 0f, side * line);
        g.localRotation = Quaternion.Euler(0f, side > 0 ? 90f : -90f, 0f);

        int bays   = 3;
        int floors = Random.Range(4, 7);
        float W = bays * 3f, H = floors * 3f;
        Color tint = Tints[Random.Range(0, Tints.Length)];

        var wallMat = Mat("M_WallBack", null, null, null, new Color(0.16f, 0.13f, 0.10f), 0.05f);
        Box(g, "Volume", new Vector3(W * 0.5f, H * 0.5f, -4.85f), new Vector3(W, H, 9f), wallMat);
        var roofMat = Mat("M_Roof", null, null, null, new Color(0.42f, 0.40f, 0.36f), 0.08f);
        Box(g, "Roof", new Vector3(W * 0.5f, H + 0.17f, -4.65f), new Vector3(W + 0.3f, 0.35f, 9.3f), roofMat);

        // corner bay at the joint, then normal bays running down the side street
        PlaceModule("base_standard_01", new Vector3(1.5f, 0f, 0f), g);
        PlaceModule("dado_standard_standard_01", new Vector3(1.5f, 0.75f, 0f), g);
        PlaceModule("wall_standard_corner_large_01", new Vector3(1.5f, 1.25f, 0f), g, tint);
        for (int b = 1; b < bays; b++)
        {
            float px = b * 3f + 1.5f;
            PlaceModule("base_standard_01", new Vector3(px, 0f, 0f), g);
            PlaceModule("dado_standard_standard_01", new Vector3(px, 0.75f, 0f), g);
            PlaceModule(GroundBays[Random.Range(0, GroundBays.Length)], new Vector3(px, 1.25f, 0f), g, tint);
        }

        for (int f = 1; f < floors; f++)
        {
            float y = f * 3f;
            PlaceModule("wall_standard_corner_large_01", new Vector3(1.5f, y, 0f), g, tint);
            for (int b = 1; b < bays; b++)
            {
                float px = b * 3f + 1.5f;
                string bay = (f == floors - 1)
                    ? WallBaysTop[Random.Range(0, WallBaysTop.Length)]
                    : WallBays[Random.Range(0, WallBays.Length)];
                PlaceModule(bay, new Vector3(px, y, 0f), g, tint);

                bool lit = Random.value < 0.32f;
                var glassMat = Mat(lit ? "M_WindowLit" : "M_WindowDark", null, null, null,
                    lit ? new Color(1f, 0.83f, 0.58f) : new Color(0.09f, 0.11f, 0.16f), 0.6f);
                Box(g, "Glass", new Vector3(px, y + 1.5f, -0.28f), new Vector3(2.6f, 2.4f, 0.04f), glassMat);
            }
            var slabMat = Mat("M_Slab", null, null, null, new Color(0.48f, 0.45f, 0.41f), 0.1f);
            Box(g, "FloorSlab", new Vector3(W * 0.5f, y, 0.06f), new Vector3(W, 0.18f, 0.3f), slabMat);
        }

        for (int b = 0; b < bays; b++)
        {
            float px = b * 3f + 1.5f;
            PlaceModule("cornice_standard_standard_01", new Vector3(px, H + 0.1f, 0f), g);
            PlaceModule("crown_standard_standard_01", new Vector3(px, H + 0.2f, 0f), g);
        }
    }

    // ---------------------------------------------------------------- cars
    void BuildCars(float line)
    {
        // an invented car, not a licensed model: the Poly Haven covered car is CC0, sits in the kit we
        // already ship, and a covered car on a corniche at night reads as a parked car
        var src = Prop("covered_car");
        if (src == null)
        {
            Debug.LogWarning("CITY: parked cars SKIPPED, covered_car is not in " + ModelDir + "/covered_car/");
            return;
        }
        var parent = new GameObject("Cars").transform; parent.SetParent(blockRoot, false);
        float[] xs = { -22f, -6f, 12f, 28f };
        for (int i = 0; i < xs.Length; i++)
        {
            float side = (i % 2 == 0) ? -1f : 1f;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = new Vector3(xs[i], 0f, side * (line - 2.1f));
            inst.transform.localRotation = Quaternion.Euler(0f, side > 0 ? -90f : 90f, 0f);
            inst.name = "ParkedCar_" + i;
        }
    }

    // ---------------------------------------------------------------- lighting
    void BuildLighting()
    {
        QualitySettings.pixelLightCount = 8;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.04f, 0.06f, 0.09f);
        RenderSettings.fogStartDistance = 60f;
        RenderSettings.fogEndDistance = 320f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.13f, 0.18f, 0.27f);
        RenderSettings.ambientEquatorColor = new Color(0.08f, 0.09f, 0.12f);
        RenderSettings.ambientGroundColor = new Color(0.03f, 0.03f, 0.04f);

        var moon = new GameObject("Moon").AddComponent<Light>();
        moon.transform.SetParent(blockRoot, false);
        moon.transform.rotation = Quaternion.Euler(48f, -140f, 0f);
        moon.type = LightType.Directional;
        moon.intensity = 0.55f;
        moon.color = new Color(0.62f, 0.71f, 0.84f);
        moon.shadows = LightShadows.Soft;
    }
}
