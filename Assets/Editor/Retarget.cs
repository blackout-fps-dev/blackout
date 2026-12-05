using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Bakes the UAL1 (Unreal-style) animation clips onto the Mixamo skeleton of the soldier model,
// using Unity's humanoid pose transfer. Runs at editor load, before the cloud build exports assets.
public static class Retarget
{
    const string SrcPath = "Assets/Resources/Models/Anim/UAL1_Standard.fbx";
    const string DstPath = "Assets/Resources/Models/Soldier/soldier.fbx";
    const string OutDir = "Assets/Resources/Models/Soldier/Retargeted";

    static readonly string[] Want = { "Pistol_Idle_Loop", "Walk_Loop", "Jog_Fwd_Loop", "Pistol_Aim_Neutral", "Pistol_Shoot", "Hit_Chest", "Death01" };
    static readonly bool[] Loops = { true, true, true, true, false, false, false };

    static readonly string[][] Ual = {
        new[]{"Hips","pelvis"}, new[]{"Spine","spine_01"}, new[]{"Chest","spine_02"}, new[]{"UpperChest","spine_03"},
        new[]{"Neck","neck_01"}, new[]{"Head","head"},
        new[]{"LeftShoulder","clavicle_l"}, new[]{"LeftUpperArm","upperarm_l"}, new[]{"LeftLowerArm","lowerarm_l"}, new[]{"LeftHand","hand_l"},
        new[]{"RightShoulder","clavicle_r"}, new[]{"RightUpperArm","upperarm_r"}, new[]{"RightLowerArm","lowerarm_r"}, new[]{"RightHand","hand_r"},
        new[]{"LeftUpperLeg","thigh_l"}, new[]{"LeftLowerLeg","calf_l"}, new[]{"LeftFoot","foot_l"}, new[]{"LeftToeBase","ball_l"},
        new[]{"RightUpperLeg","thigh_r"}, new[]{"RightLowerLeg","calf_r"}, new[]{"RightFoot","foot_r"}, new[]{"RightToeBase","ball_r"},
    };

    static readonly string[][] Mix = {
        new[]{"Hips","Hips"}, new[]{"Spine","Spine"}, new[]{"Chest","Spine1"}, new[]{"UpperChest","Spine1"},
        new[]{"Neck","Neck"}, new[]{"Head","Head"},
        new[]{"LeftShoulder","LeftShoulder"}, new[]{"LeftUpperArm","LeftArm"}, new[]{"LeftLowerArm","LeftForeArm"}, new[]{"LeftHand","LeftHand"},
        new[]{"RightShoulder","RightShoulder"}, new[]{"RightUpperArm","RightArm"}, new[]{"RightLowerArm","RightForeArm"}, new[]{"RightHand","RightHand"},
        new[]{"LeftUpperLeg","LeftUpLeg"}, new[]{"LeftLowerLeg","LeftLeg"}, new[]{"LeftFoot","LeftFoot"}, new[]{"LeftToeBase","LeftToeBase"},
        new[]{"RightUpperLeg","RightUpLeg"}, new[]{"RightLowerLeg","RightLeg"}, new[]{"RightFoot","RightFoot"}, new[]{"RightToeBase","RightToeBase"},
    };

    static bool Done()
    {
        if (!File.Exists(OutDir + "/_bake_v3.txt")) return false;
        foreach (var w in Want) if (!File.Exists(OutDir + "/" + w + ".anim")) return false;
        return true;
    }

    [MenuItem("FPS/Retarget UAL1 to Soldier")]
    public static void Run()
    {
        try { Do(); }
        catch (System.Exception e) { Debug.LogWarning("RETARGET skipped: " + e.Message); }
    }

    static Transform FindBone(Transform t, string n)
    {
        string want = n.ToLower();
        if (t.name.ToLower().Replace("mixamorig:", "") == want) return t;
        for (int i = 0; i < t.childCount; i++)
        {
            var r = FindBone(t.GetChild(i), n);
            if (r != null) return r;
        }
        return null;
    }

    static Avatar BuildAvatar(GameObject go, string[][] map)
    {
        var desc = new HumanDescription();
        var human = new List<HumanBone>();
        foreach (var pair in map)
        {
            var t = FindBone(go.transform, pair[1]);
            if (t == null) throw new System.Exception("missing bone " + pair[1] + " on " + go.name);
            var hb = new HumanBone();
            hb.humanName = pair[0];
            hb.boneName = t.name;
            var lim = new HumanLimit(); lim.useDefaultValues = true;
            hb.limit = lim;
            human.Add(hb);
        }
        desc.human = human.ToArray();
        var sk = new List<SkeletonBone>();
        foreach (var t in go.GetComponentsInChildren<Transform>())
            sk.Add(new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale });
        desc.skeleton = sk.ToArray();
        desc.upperArmTwist = 0.5f; desc.lowerArmTwist = 0.5f; desc.upperLegTwist = 0.5f; desc.lowerLegTwist = 0.5f;
        desc.armStretch = 0.05f; desc.legStretch = 0.05f; desc.feetSpacing = 0f; desc.hasTranslationDoF = false;
        var av = AvatarBuilder.BuildHumanAvatar(go, desc);
        if (av == null || !av.isValid) throw new System.Exception("humanoid avatar invalid for " + go.name);
        return av;
    }

    static void AddKey(Dictionary<string, AnimationCurve> curves, string path, string prop, float time, float value)
    {
        string k = path + "|" + prop;
        AnimationCurve c;
        if (!curves.TryGetValue(k, out c)) { c = new AnimationCurve(); curves[k] = c; }
        c.AddKey(new Keyframe(time, value));
    }

    static void Do()
    {
        if (Done()) return;
        foreach (var ap in AssetDatabase.GetAllAssetPaths())
            if (ap.Contains("Models/Soldier")) Debug.Log("RETRACHPATH " + ap + " type=" + AssetDatabase.GetMainAssetTypeAtPath(ap));
        // A fresh cloud build starts with an empty Library: the model is registered in the asset
        // database but not imported yet, so force one import before asking for its importer.
        AssetDatabase.ImportAsset(DstPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        // The soldier is a plain FBX with a Mixamo skeleton: import it as a generic rig so the raw
        // bone transforms are exposed and our baked clips bind to them directly.
        var mi = AssetImporter.GetAtPath(DstPath) as ModelImporter;
        if (mi != null && (mi.animationType != ModelImporterAnimationType.Generic || mi.importAnimation))
        {
            Debug.Log("RETARGET: setting " + DstPath + " to generic rig, no imported animation");
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.importAnimation = false;
            mi.importBlendShapes = false;
            mi.SaveAndReimport();
        }
        var dstType = AssetDatabase.GetMainAssetTypeAtPath(DstPath);
        if (dstType != null && dstType != typeof(GameObject))
        {
            Debug.Log("RETARGET: forcing reimport of " + DstPath + " (was " + dstType.Name + ")");
            AssetDatabase.ImportAsset(DstPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        }
        var srcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SrcPath);
        var dstPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DstPath);
        if (srcPrefab == null) { Debug.LogWarning("RETARGET: source fbx not found"); return; }
        if (dstPrefab == null) { Debug.LogWarning("RETARGET: soldier glb not imported"); return; }

        var clips = new Dictionary<string, AnimationClip>();
        foreach (var c in AssetDatabase.LoadAllAssetsAtPath(SrcPath))
        {
            var a = c as AnimationClip;
            if (a != null && !a.name.StartsWith("__")) clips[a.name] = a;
        }

        var src = Object.Instantiate(srcPrefab); src.name = "rt_src";
        var dst = Object.Instantiate(dstPrefab); dst.name = "rt_dst";
        try
        {
            var srcAv = BuildAvatar(src, Ual);
            // Unity's own humanoid auto-mapping handles the Mixamo skeleton better than a hand map:
            // the SWAT rig has three spine bones and carries weapon bones, which breaks a manual map.
            Avatar dstAv = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(DstPath)) { var av = o as Avatar; if (av != null && av.isValid && av.isHuman) { dstAv = av; break; } }
            if (dstAv == null) dstAv = BuildAvatar(dst, Mix);
            if (dstAv == null || !dstAv.isValid) { Debug.LogWarning("RETARGET: no valid humanoid avatar on the soldier model"); return; }
            var srcH = new HumanPoseHandler(srcAv, src.transform);
            var dstH = new HumanPoseHandler(dstAv, dst.transform);
            var bones = dst.GetComponentsInChildren<Transform>();
            var paths = new string[bones.Length];
            for (int i = 0; i < bones.Length; i++) paths[i] = AnimationUtility.CalculateTransformPath(bones[i], dst.transform);
            Directory.CreateDirectory(OutDir);
            var pose = new HumanPose();
            int made = 0;
            for (int ci = 0; ci < Want.Length; ci++)
            {
                AnimationClip clip;
                if (!clips.TryGetValue(Want[ci], out clip))
                {
                    foreach (var kv in clips) if (kv.Key.EndsWith("|" + Want[ci])) { clip = kv.Value; break; }
                }
                if (clip == null) { Debug.LogWarning("RETARGET: clip missing " + Want[ci]); continue; }
                int frames = Mathf.Max(2, Mathf.RoundToInt(clip.length * 30f) + 1);
                var curves = new Dictionary<string, AnimationCurve>();
                for (int f = 0; f < frames; f++)
                {
                    float t = clip.length * f / (frames - 1);
                    clip.SampleAnimation(src, t);
                    srcH.GetHumanPose(ref pose);
                    dstH.SetHumanPose(ref pose);
                    for (int b = 0; b < bones.Length; b++)
                    {
                        var q = bones[b].localRotation;
                        AddKey(curves, paths[b], "m_LocalRotation.x", t, q.x);
                        AddKey(curves, paths[b], "m_LocalRotation.y", t, q.y);
                        AddKey(curves, paths[b], "m_LocalRotation.z", t, q.z);
                        AddKey(curves, paths[b], "m_LocalRotation.w", t, q.w);
                    }
                }
                var nc = new AnimationClip();
                nc.name = Want[ci];
                nc.frameRate = 30f;
                nc.wrapMode = Loops[ci] ? WrapMode.Loop : WrapMode.Clamp;
                foreach (var kv in curves)
                {
                    int bar = kv.Key.LastIndexOf('|');
                    string p = kv.Key.Substring(0, bar), prop = kv.Key.Substring(bar + 1);
                    AnimationUtility.SetEditorCurve(nc, EditorCurveBinding.FloatCurve(p, typeof(Transform), prop), kv.Value);
                }
                string outPath = OutDir + "/" + Want[ci] + ".anim";
                AssetDatabase.DeleteAsset(outPath);
                AssetDatabase.CreateAsset(nc, outPath);
                made++;
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("RETARGET ok: " + made + " clips baked for the soldier");
            if (!Directory.Exists(OutDir)) Directory.CreateDirectory(OutDir);
            File.WriteAllText(OutDir + "/_bake_v3.txt", "baked " + made + " clips onto " + DstPath);
        }
        finally
        {
            Object.DestroyImmediate(src);
            Object.DestroyImmediate(dst);
        }
    }
}
