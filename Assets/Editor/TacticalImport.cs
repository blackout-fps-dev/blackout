using System.IO;
using UnityEditor;
using UnityEngine;

// The two CC0 character packages: the tactical soldier, which is the body the player wears from now
// on, and the civilian, which is staged here for the enemy pass and wired to nothing yet.
//
// Both ship as fbx with the standard Mixamo bone set but without the mixamorig prefix, and with
// Spine01/Spine02 where the older packs have Spine1/Spine2. Unity's auto-map is a guess on names like
// those, and a guess that misses one slot produces an avatar that is not human: every humanoid clip
// then plays nothing, the body stands in bind pose, and there is no other symptom. So the mapping is
// set here from the table each package ships with.
//
// Both are imported Humanoid because the game's clip library is humanoid and Unity retargets a
// humanoid clip onto any valid humanoid avatar at play time. That is the same road the SWAT soldier,
// Karim and the Quantum bodies take.
//
// The player's own body is imported readable. PlayerBody removes the triangles weighted to his arms
// and his head, because the camera sits at 1.62 m inside a 1.80 m man: that cut reads the mesh, and
// the model it replaced was imported unreadable, so the cut silently did nothing and his own
// shoulders and the inside of his head were across the frame. The second level does not need it.
public static class TacticalImport
{
    const string Dir = "Assets/Resources/Models/Tactical";
    const string CivDir = "Assets/Resources/Models/Civilian";
    const string MatPath = "Assets/Resources/FpsMats/TacticalBody.mat";
    const string PackedPath = Dir + "/TacticalMetallicGloss.asset";

    // the package's own mapping table, bone name in the file -> Unity humanoid slot
    static readonly string[][] Map =
    {
        new[]{"Hips","Hips"},
        new[]{"Spine","Spine"}, new[]{"Spine01","Chest"}, new[]{"Spine02","UpperChest"},
        new[]{"neck","Neck"}, new[]{"Head","Head"},
        new[]{"LeftShoulder","LeftShoulder"}, new[]{"LeftArm","LeftUpperArm"}, new[]{"LeftForeArm","LeftLowerArm"}, new[]{"LeftHand","LeftHand"},
        new[]{"RightShoulder","RightShoulder"}, new[]{"RightArm","RightUpperArm"}, new[]{"RightForeArm","RightLowerArm"}, new[]{"RightHand","RightHand"},
        new[]{"LeftUpLeg","LeftUpperLeg"}, new[]{"LeftLeg","LeftLowerLeg"}, new[]{"LeftFoot","LeftFoot"}, new[]{"LeftToeBase","LeftToes"},
        new[]{"RightUpLeg","RightUpperLeg"}, new[]{"RightLeg","RightLowerLeg"}, new[]{"RightFoot","RightFoot"}, new[]{"RightToeBase","RightToes"},
    };

    [MenuItem("FPS/Import tactical characters")]
    public static void Run()
    {
        int ok = 0;
        if (Import(Dir + "/Soldier_Tactical_LOD0.fbx", true, true)) ok++;
        if (Import(Dir + "/Soldier_Tactical_LOD1.fbx", false, false)) ok++;
        if (Import(CivDir + "/Civilian_LOD0.fbx", true, true)) ok++;
        if (Import(CivDir + "/Civilian_LOD1.fbx", false, false)) ok++;
        Debug.Log("TACTICAL: " + ok + " of 4 character fbx imported humanoid");

        // the body material is only built for the soldier: the civilian is staged, not wired
        try { MakeMaterial(); } catch (System.Exception e) { Debug.LogWarning("TACTICAL material: " + e.Message); }
        AssetDatabase.SaveAssets();
    }

    static bool Import(string path, bool readable, bool animation)
    {
        if (!File.Exists(path)) { Debug.LogWarning("TACTICAL: missing " + path); return false; }
        var mi = AssetImporter.GetAtPath(path) as ModelImporter;
        if (mi == null) { Debug.LogWarning("TACTICAL: no ModelImporter for " + path); return false; }

        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        var hd = mi.humanDescription;
        var bones = new HumanBone[Map.Length];
        for (int i = 0; i < Map.Length; i++)
        {
            bones[i] = new HumanBone();
            bones[i].boneName = Map[i][0];
            bones[i].humanName = Map[i][1];
            var lim = new HumanLimit();
            lim.useDefaultValues = true;
            bones[i].limit = lim;
        }
        hd.human = bones;
        mi.humanDescription = hd;
        mi.isReadable = readable;
        mi.importAnimation = animation;
        mi.importBlendShapes = false;
        mi.importCameras = false;
        mi.importLights = false;
        mi.SaveAndReimport();

        // read back what the importer actually produced. A model whose avatar is missing, invalid or
        // not human cannot carry a humanoid clip, and the only visible sign is a body that never moves.
        Avatar av = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path)) { var a = o as Avatar; if (a != null) { av = a; break; } }
        int meshes = 0, tris = 0;
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (go != null)
        {
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null) { meshes++; tris += mf.sharedMesh.triangles.Length / 3; }
            foreach (var sk in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (sk.sharedMesh != null) { meshes++; tris += sk.sharedMesh.triangles.Length / 3; }
        }
        bool human = av != null && av.isValid && av.isHuman;
        string line = "TACTICAL " + Path.GetFileName(path) + ": avatar=" + (av != null ? (human ? "human" : (av.isValid ? "valid but not human" : "invalid")) : "none")
                    + " meshes=" + meshes + " tris=" + tris + " readable=" + readable;
        if (human) Debug.Log(line);
        else Debug.LogError(line + " - the mapping did not produce a usable humanoid avatar");
        return human;
    }

    // The package's own surface: base colour, normal, and its metallic and roughness maps. Standard
    // wants metallic and smoothness packed into one texture (metal in R, smoothness in A), so they are
    // read and packed here once instead of being shipped and ignored. If any of that fails the
    // material still exists with sane constants, because a body with no material is invisible.
    static void MakeMaterial()
    {
        // the corrected package ships the base colour as PNG, not JPG: same name, same 2048 set, and the
        // skin mask is the only thing that changed in it
        string basePath = Dir + "/soldier-rigged_basecolor.png";
        string normPath = Dir + "/soldier-rigged_normal.jpg";
        string metalPath = Dir + "/soldier-rigged_metallic-roughness_metallic.jpg";
        string roughPath = Dir + "/soldier-rigged_metallic-roughness_roughness.jpg";

        var nti = AssetImporter.GetAtPath(normPath) as TextureImporter;
        if (nti != null && nti.textureType != TextureImporterType.NormalMap)
        {
            nti.textureType = TextureImporterType.NormalMap;
            nti.SaveAndReimport();
        }

        var sh = Shader.Find("Standard");
        if (sh == null) { Debug.LogWarning("TACTICAL material: no Standard shader"); return; }
        var m = new Material(sh);
        m.name = "TacticalBody";
        var basec = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath);
        if (basec != null) m.SetTexture("_MainTex", basec);
        var norm = AssetDatabase.LoadAssetAtPath<Texture2D>(normPath);
        if (norm != null) { m.SetTexture("_BumpMap", norm); m.EnableKeyword("_NORMALMAP"); }

        Texture2D packed = Pack(metalPath, roughPath);
        if (packed != null)
        {
            AssetDatabase.DeleteAsset(PackedPath);
            AssetDatabase.CreateAsset(packed, PackedPath);
            var saved = AssetDatabase.LoadAssetAtPath<Texture2D>(PackedPath);
            if (saved != null)
            {
                m.SetTexture("_MetallicGlossMap", saved);
                m.EnableKeyword("_METALLICGLOSSMAP");
                m.SetFloat("_Metallic", 1f);
                m.SetFloat("_Glossiness", 1f);
            }
        }
        else
        {
            // no packed map: keep it matte rather than mirror-bright, which is what an unpainted
            // metallic default does on a soldier in daylight
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Glossiness", 0.28f);
        }
        AssetDatabase.DeleteAsset(MatPath);
        AssetDatabase.CreateAsset(m, MatPath);
        Debug.Log("TACTICAL material: " + MatPath + " base=" + (basec != null) + " normal=" + (norm != null)
                  + " packed=" + (packed != null));
    }

    static Texture2D Pack(string metalPath, string roughPath)
    {
        var mp = Readable(metalPath);
        var rp = Readable(roughPath);
        if (mp == null || rp == null) { Debug.LogWarning("TACTICAL pack: a map is missing or unreadable"); return null; }
        if (mp.width != rp.width || mp.height != rp.height) { Debug.LogWarning("TACTICAL pack: the two maps are different sizes"); return null; }
        var mc = mp.GetPixels32();
        var rc = rp.GetPixels32();
        if (mc.Length != rc.Length) return null;
        var outp = new Color32[mc.Length];
        for (int i = 0; i < mc.Length; i++)
        {
            // roughness is the inverse of smoothness, and the source maps are greyscale in R
            byte smooth = (byte)(255 - rc[i].r);
            outp[i] = new Color32(mc[i].r, mc[i].r, mc[i].r, smooth);
        }
        var t = new Texture2D(mp.width, mp.height, TextureFormat.RGBA32, true);
        t.name = "TacticalMetallicGloss";
        t.SetPixels32(outp);
        t.Apply(true, true);
        // the sources go back to unreadable: only this packed copy is used at run time, and a readable
        // 2048 map is a second copy of it in memory on the phone
        SetReadable(metalPath, false);
        SetReadable(roughPath, false);
        return t;
    }

    static Texture2D Readable(string path)
    {
        SetReadable(path, true);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void SetReadable(string path, bool on)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null || ti.isReadable == on) return;
        ti.isReadable = on;
        ti.SaveAndReimport();
    }
}
