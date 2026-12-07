// BLACKOUT — Egyptian street block builder (Unity 6, Built-in Render Pipeline)
// Menu: BLACKOUT > Build Test Street Block
// Requires the models/textures in Assets/BlackoutCity (already in this package).
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BlackoutBlockBuilder
{
    const string Root      = "Assets/BlackoutCity";
    const string Models    = Root + "/Models";
    const string Tex       = Root + "/Textures";
    const string MatDir    = Root + "/Materials";
    const string ScenePath = Root + "/Scenes/BlackoutTestBlock.unity";

    // ---------- layout constants (metres) ----------
    const float RoadTile   = 9f;    // Street_Asphalt_9x9
    const float RoadHalf   = 4.5f;
    const float SidewalkW  = 3f;
    const float Gap        = 0.9f;
    const float LampSpacing= 12f;
    const float SignY      = 4.3f;

    [MenuItem("BLACKOUT/Build Test Street Block")]
    public static void Build()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var mats = BuildMaterials();
        var root = new GameObject("BLACKOUT_StreetBlock").transform;

        BuildGround(root);
        BuildRoadAndSidewalks(root, mats);
        BuildBuildingRow(root, mats, +1);
        BuildBuildingRow(root, mats, -1);
        BuildStreetDetails(root, mats);
        BuildLighting(root);

        Directory.CreateDirectory(Path.Combine(Root, "Scenes"));
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[BLACKOUT] Street block built and saved to " + ScenePath);
    }

    // ---------------- materials ----------------
    static Dictionary<string, Material> BuildMaterials()
    {
        Directory.CreateDirectory(MatDir);
        var m = new Dictionary<string, Material>();

        m["brick"]     = Std("M_Brick",     "T_RedBrick",          new Color(1,1,1), 0.05f, 0.12f);
        m["brickPale"] = Std("M_BrickPale", "T_RedBrick_Pale",     new Color(1,1,1), 0.05f, 0.15f);
        m["trim"]      = Std("M_Trim",      "T_Trim",              new Color(1,1,1), 0.05f, 0.20f);
        m["trimDark"]  = Std("M_TrimDark",  "T_Trim_Dark",         new Color(1,1,1), 0.05f, 0.25f);
        m["concrete"]  = Std("M_Concrete",  "T_MetalConcrete",     new Color(0.75f,0.74f,0.72f), 0.02f, 0.10f);
        m["asphalt"]   = Std("M_Asphalt",   "T_Concrete_Asphalt",  new Color(0.55f,0.55f,0.55f), 0f, 0.08f);

        // dark, plain ground-floor band — replaces the pack's red-lit plinth material
        var dark = new Material(Shader.Find("Standard")) { name = "M_GroundFloorBand", color = new Color(0.06f,0.06f,0.07f) };
        dark.SetFloat("_Glossiness", 0.15f); dark.SetFloat("_Metallic", 0f);
        m["band"] = Save(dark, "M_GroundFloorBand");

        // windows: dark glass + faint warm emission (NOT the pack's MI_FakeInterior maps)
        var glass = new Material(Shader.Find("Standard")) { name = "M_Window", color = new Color(0.05f,0.06f,0.07f) };
        glass.SetFloat("_Glossiness", 0.85f); glass.SetFloat("_Metallic", 0.1f);
        glass.EnableKeyword("_EMISSION");
        glass.SetColor("_EmissionColor", new Color(1f, 0.86f, 0.62f) * 0.35f);
        m["glass"] = Save(glass, "M_Window");

        var interior = new Material(Shader.Find("Standard")) { name = "M_Interior", color = new Color(0.05f,0.05f,0.06f) };
        interior.SetFloat("_Glossiness", 0.1f);
        m["interior"] = Save(interior, "M_Interior");

        m["mashrabiya"] = Std("M_Mashrabiya", "mashrabiya_lattice", new Color(1,1,1), 0f, 0.2f);
        m["awningR"] = Std("M_AwningRed",   "awning_red",   Color.white, 0f, 0.3f);
        m["awningG"] = Std("M_AwningGreen", "awning_green", Color.white, 0f, 0.3f);
        m["awningB"] = Std("M_AwningBlue",  "awning_blue",  Color.white, 0f, 0.3f);
        m["wood"]  = Flat("M_Wood",  new Color(0.28f,0.18f,0.11f), 0.15f);
        m["metal"] = Flat("M_Metal", new Color(0.23f,0.24f,0.26f), 0.55f);
        m["lampHead"] = Emissive("M_LampHead", new Color(1f,0.95f,0.85f) * 2.2f);
        m["kiosk"] = Flat("M_Kiosk", new Color(0.14f,0.31f,0.43f), 0.1f);

        for (int i = 1; i <= 10; i++)
        {
            string f = Directory.GetFiles(Tex, string.Format("sign_{0:00}_*.png", i)).Length > 0
                ? Directory.GetFiles(Tex, string.Format("sign_{0:00}_*.png", i))[0] : null;
            if (f == null) continue;
            var mat = new Material(Shader.Find("Unlit/Texture")) { name = "M_Sign" + i };
            mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(f.Replace('\\','/'));
            m["sign" + i] = Save(mat, "M_Sign" + i);
        }
        AssetDatabase.Refresh();
        return m;
    }

    static Material Std(string name, string texBase, Color tint, float metallic, float smooth)
    {
        var mat = new Material(Shader.Find("Standard")) { name = name, color = tint };
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Glossiness", smooth);
        var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "/" + texBase + "_BaseColor.png");
        var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "/" + texBase + "_Normal.png");
        var orm    = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "/" + texBase + "_ORM.png");
        if (albedo) mat.mainTexture = albedo;
        if (normal) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
        if (orm)    { mat.SetTexture("_OcclusionMap", orm); mat.EnableKeyword("_OCCLUSIONMAP"); }
        return Save(mat, name);
    }

    static Material Flat(string name, Color c, float smooth)
    {
        var mat = new Material(Shader.Find("Standard")) { name = name, color = c };
        mat.SetFloat("_Glossiness", smooth);
        return Save(mat, name);
    }

    static Material Emissive(string name, Color emission)
    {
        var mat = new Material(Shader.Find("Standard")) { name = name, color = Color.white };
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", emission);
        return Save(mat, name);
    }

    static Material Save(Material m, string name)
    {
        string p = MatDir + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (existing) { EditorUtility.CopySerialized(m, existing); return existing; }
        AssetDatabase.CreateAsset(m, p);
        return m;
    }

    // ---------------- geometry ----------------
    static void BuildGround(Transform root)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Plane);
        g.name = "Ground";
        g.transform.SetParent(root);
        g.transform.localScale = new Vector3(60, 1, 60);   // 600 x 600 m
        g.GetComponent<Renderer>().sharedMaterial = Flat("M_Ground", new Color(0.06f,0.06f,0.07f), 0.05f);
    }

    static void BuildRoadAndSidewalks(Transform root, Dictionary<string, Material> mats)
    {
        var road = LoadModel("Street_Asphalt_9x9");
        var side = LoadModel("Sidewalk_NoCurb_3m");
        if (road == null || side == null) { Debug.LogError("[BLACKOUT] road/sidewalk models missing"); return; }

        var roadHolder = new GameObject("Road").transform; roadHolder.SetParent(root);
        for (int i = -8; i <= 8; i++)
        {
            var t = Object.Instantiate(road, roadHolder);
            t.transform.position = new Vector3(i * RoadTile, 0, 0);
            ApplyMats(t, mats);
        }
        for (int i = -3; i <= 3; i++)   // cross street at x = 42
        {
            var t = Object.Instantiate(road, roadHolder);
            t.transform.position = new Vector3(42, 0.001f, i * RoadTile);
            ApplyMats(t, mats);
        }

        var sideHolder = new GameObject("Sidewalks").transform; sideHolder.SetParent(root);
        for (int i = -14; i <= 14; i++)
            foreach (int sg in new[] { 1, -1 })
            {
                var s = Object.Instantiate(side, sideHolder);
                s.transform.position = new Vector3(i * 3f, 0.02f, sg * (RoadHalf + SidewalkW / 2f));
                if (sg < 0) s.transform.rotation = Quaternion.Euler(0, 180, 0);
                ApplyMats(s, mats);
            }
    }

    static void BuildBuildingRow(Transform root, Dictionary<string, Material> mats, int sg)
    {
        string[] models = { "Building_Small_1", "Building_Medium_2_001", "Building_Large_2" };
        float[] heights = sg > 0 ? new[] { 13f, 16f, 18f, 14f, 12f, 15f } : new[] { 15f, 12f, 17f, 14f, 16f, 13f };
        var holder = new GameObject(sg > 0 ? "RowNorth" : "RowSouth").transform; holder.SetParent(root);

        float x = -56f;
        for (int i = 0; i < 6; i++)
        {
            var prefab = LoadModel(models[i % models.Length]);
            if (prefab == null) continue;
            var b = Object.Instantiate(prefab, holder);
            b.transform.rotation = Quaternion.Euler(0, sg > 0 ? 180 : 0, 0);
            var rend = b.GetComponentInChildren<Renderer>();
            if (rend == null) continue;

            // scale to target height
            float h = rend.bounds.size.y;
            if (h > 0.01f) b.transform.localScale *= heights[i] / h;

            // recompute bounds in world after scaling/rotation
            var bounds = new Bounds(b.transform.position, Vector3.zero);
            foreach (var r in b.GetComponentsInChildren<Renderer>()) { bounds.Encapsulate(r.bounds); }
            float depth = bounds.size.z, width = bounds.size.x;

            b.transform.position = new Vector3(
                x + width / 2f,
                -bounds.min.y,
                sg * (RoadHalf + SidewalkW + depth / 2f + 0.1f));
            ApplyMats(b, mats);

            // dark band on the ground floor (hides the pack's red-lit plinth)
            var band = GameObject.CreatePrimitive(PrimitiveType.Cube);
            band.name = "GroundFloorBand";
            band.transform.SetParent(holder);
            band.transform.localScale = new Vector3(width * 0.98f, 2.3f, 0.15f);
            band.transform.position = new Vector3(b.transform.position.x, 1.15f, sg * (RoadHalf + SidewalkW - 0.06f));
            band.GetComponent<Renderer>().sharedMaterial = mats["band"];

            // shop sign
            var sign = GameObject.CreatePrimitive(PrimitiveType.Quad);
            sign.name = "ShopSign";
            sign.transform.SetParent(holder);
            sign.transform.localScale = new Vector3(4.2f, 1.05f, 1);
            sign.transform.position = new Vector3(b.transform.position.x, SignY, sg * (RoadHalf + SidewalkW - 0.08f));
            sign.transform.rotation = Quaternion.Euler(0, sg > 0 ? 180 : 0, 0);
            var key = "sign" + ((i + (sg > 0 ? 0 : 5)) % 10 + 1);
            if (mats.ContainsKey(key)) sign.GetComponent<Renderer>().sharedMaterial = mats[key];

            // balconies + mashrabiya
            for (int f = 0; f < 3; f++)
            {
                float y = 5.4f + f * 3.2f;
                var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slab.transform.SetParent(holder);
                slab.transform.localScale = new Vector3(2.2f, 0.14f, 0.95f);
                slab.transform.position = new Vector3(b.transform.position.x, y, sg * (RoadHalf + SidewalkW - 0.45f));
                slab.GetComponent<Renderer>().sharedMaterial = mats["wood"];

                var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rail.transform.SetParent(holder);
                rail.transform.localScale = new Vector3(2.2f, 0.8f, 0.06f);
                rail.transform.position = new Vector3(b.transform.position.x, y + 0.47f, sg * (RoadHalf + SidewalkW - 0.9f));
                rail.GetComponent<Renderer>().sharedMaterial = mats["mashrabiya"];
            }

            x += width + Gap;
        }
    }

    static void BuildStreetDetails(Transform root, Dictionary<string, Material> mats)
    {
        var holder = new GameObject("StreetDetail").transform; holder.SetParent(root);

        // straight poles with globe lamps (Egyptian street style)
        for (int i = 0; i < 10; i++)
            foreach (int sg in new[] { 1, -1 })
            {
                float px = -52 + i * LampSpacing, pz = sg * (RoadHalf + 0.75f);
                var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pole.transform.SetParent(holder);
                pole.transform.localScale = new Vector3(0.18f, 3.5f, 0.18f);
                pole.transform.position = new Vector3(px, 3.5f, pz);
                pole.GetComponent<Renderer>().sharedMaterial = mats["metal"];

                var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                head.transform.SetParent(holder);
                head.transform.localScale = Vector3.one * 0.44f;
                head.transform.position = new Vector3(px, 6.85f, pz - sg * 0.7f);
                head.GetComponent<Renderer>().sharedMaterial = mats["lampHead"];

                var lightGO = new GameObject("LampLight");
                lightGO.transform.SetParent(holder);
                lightGO.transform.position = new Vector3(px, 6.5f, pz - sg * 0.7f);
                var l = lightGO.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(1f, 0.94f, 0.85f);
                l.range = 18f; l.intensity = 2.2f; l.shadows = LightShadows.None;
            }

        // awnings
        for (int i = 0; i < 14; i++)
            foreach (int sg in new[] { 1, -1 })
            {
                float ax = -52 + i * 7.2f;
                if (Mathf.Abs(ax - 42f) < 6f) continue;
                var a = GameObject.CreatePrimitive(PrimitiveType.Cube);
                a.name = "Awning";
                a.transform.SetParent(holder);
                a.transform.localScale = new Vector3(3.0f, 0.08f, 1.25f);
                a.transform.position = new Vector3(ax, 3.15f, sg * (RoadHalf + SidewalkW - 0.62f));
                a.transform.rotation = Quaternion.Euler(sg * 12f, 0, 0);
                a.GetComponent<Renderer>().sharedMaterial = mats[new[] { "awningR", "awningG", "awningB" }[i % 3]];
            }

        // AC units on facades
        var ac = LoadModel("Prop_ACUnit");
        if (ac != null)
            for (int i = 0; i < 16; i++)
            {
                int sg = (i % 2 == 0) ? 1 : -1;
                var a = Object.Instantiate(ac, holder);
                a.transform.position = new Vector3(-50 + i * 6.5f, 5f + (i * 7) % 9, sg * (RoadHalf + SidewalkW - 0.25f));
                a.transform.rotation = Quaternion.Euler(0, sg > 0 ? 180 : 0, 0);
                ApplyMats(a, mats);
            }

        // dumpsters
        var dump = LoadModel("dumpster");
        if (dump != null)
            for (int i = 0; i < 5; i++)
            {
                int sg = (i % 2 == 0) ? 1 : -1;
                var d = Object.Instantiate(dump, holder);
                d.transform.position = new Vector3(-44 + i * 17, 0, sg * (RoadHalf + SidewalkW - 0.9f));
                d.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
            }

        // kiosks
        for (int i = 0; i < 3; i++)
        {
            int sg = (i % 2 == 0) ? 1 : -1;
            var k = GameObject.CreatePrimitive(PrimitiveType.Cube);
            k.name = "Kiosk";
            k.transform.SetParent(holder);
            k.transform.localScale = new Vector3(2.4f, 2.3f, 1.6f);
            k.transform.position = new Vector3(-30 + i * 26, 1.15f, sg * (RoadHalf + SidewalkW - 1.1f));
            k.GetComponent<Renderer>().sharedMaterial = mats["kiosk"];
        }
    }

    static void BuildLighting(Transform root)
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.10f, 0.14f, 0.22f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.027f, 0.05f, 0.10f);
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 60f;
        RenderSettings.fogEndDistance = 210f;

        var moonGO = new GameObject("MoonLight");
        moonGO.transform.SetParent(root);
        moonGO.transform.rotation = Quaternion.Euler(50, -35, 0);
        var moon = moonGO.AddComponent<Light>();
        moon.type = LightType.Directional;
        moon.color = new Color(0.66f, 0.74f, 1f);
        moon.intensity = 0.55f;
        moon.shadows = LightShadows.Soft;
    }

    // ---------------- helpers ----------------
    static GameObject LoadModel(string name)
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "/" + name + ".fbx");
        if (go == null) Debug.LogWarning("[BLACKOUT] model not found: " + name);
        return go;
    }

    // remap the pack's material names onto our own Standard materials
    static void ApplyMats(GameObject go, Dictionary<string, Material> mats)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var src = r.sharedMaterials;
            var dst = new Material[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                string n = src[i] != null ? src[i].name.ToLowerInvariant() : "";
                Material target;
                if (n.Contains("redbrick_pale")) target = mats["brickPale"];
                else if (n.Contains("redbrick")) target = mats["brick"];
                else if (n.Contains("trim_dark")) target = mats["trimDark"];
                else if (n.Contains("trim")) target = mats["trim"];
                else if (n.Contains("glass")) target = mats["glass"];
                else if (n.Contains("interior")) target = mats["interior"];
                else if (n.Contains("asphalt")) target = mats["asphalt"];
                else target = mats["concrete"];
                dst[i] = target;
            }
            r.sharedMaterials = dst;
        }
    }
}
