using System.IO;
using UnityEditor;
using UnityEngine;

// Both ends of the retarget are humanoid now, and Unity does the retargeting at play time.
//
// The clip library keeps its own imported animation, so the importer turns it into muscle curves
// bound to a humanoid avatar, and the soldier keeps its humanoid avatar. Playing a humanoid clip on
// a humanoid Animator is the path Unity retargets natively: no baked curve assets, no delta, no
// second-guessing bone rest poses. The delta bake in HayyRetarget wrote the source rotations straight
// onto the Mixamo bones, and the result was a man whose body sat a leg below his own foot bones.
//
// BuildScript's own model pass runs first (callbackOrder 0) and pins every fbx under /Anim/ to a
// generic rig with its raw curves exposed; this runs after it and puts the two files back.
public static class HayyHumanoid
{
    const string Src = "Assets/Resources/Models/Anim/UAL1_Standard.fbx";
    // The SWAT model is the soldier now: it is the one Human.LoadSoldier asks for, so it is the one
    // that has to be humanoid for the clip library to retarget onto it. The old CC0 soldier is only
    // the loader's fallback and keeps its own import settings.
    const string Dst = "Assets/Resources/Models/Soldier/swat_guy_clean.fbx";
    // Human.LoadSoldier reads the soldier's clips out of its own Resources folder, so the clip library
    // is copied in beside it with the same humanoid import. Copying leaves the original path the other
    // builder reads untouched.
    const string Copy = "Assets/Resources/Models/Soldier/UAL1_Standard.fbx";
    // Where the old delta bake dropped its clips; the loader would pick them up instead of the
    // humanoid ones because their names match exactly.
    const string Baked = "Assets/Resources/Models/Soldier/Retargeted";

    static readonly string[] Want =
    {
        "Pistol_Idle_Loop", "Walk_Loop", "Jog_Fwd_Loop", "Pistol_Aim_Neutral",
        "Pistol_Shoot", "Hit_Chest", "Death01"
    };

    public static void Run()
    {
        if (!File.Exists(Src)) { Debug.LogWarning("HAYYHUMAN source clip fbx missing: " + Src); return; }
        if (!File.Exists(Dst)) { Debug.LogWarning("HAYYHUMAN soldier fbx missing: " + Dst); return; }

        Import(Src, true);
        if (!File.Exists(Copy))
        {
            if (!AssetDatabase.CopyAsset(Src, Copy)) Debug.LogWarning("HAYYHUMAN copy of the clip library failed");
        }
        if (File.Exists(Copy)) Import(Copy, true);
        Import(Dst, false);

        if (Directory.Exists(Baked))
        {
            AssetDatabase.DeleteAsset(Baked);
            Debug.Log("HAYYHUMAN deleted the baked clips at " + Baked);
        }

        int srcClips = Count(Copy);
        var mask = new System.Text.StringBuilder();
        foreach (var w in Want) mask.Append(Has(Copy, w) ? '1' : '0');
        var av = AvatarOf(Dst);
        Debug.Log("HAYYHUMAN clip library=" + srcClips + " wanted=" + mask + " soldier avatar=" +
                  (av != null ? (av.isValid ? (av.isHuman ? "human" : "valid, not human") : "invalid") : "none"));
    }

    static void Import(string path, bool animation)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        var mi = AssetImporter.GetAtPath(path) as ModelImporter;
        if (mi == null) { Debug.LogWarning("HAYYHUMAN no ModelImporter for " + path); return; }
        bool dirty = mi.animationType != ModelImporterAnimationType.Human || mi.importAnimation != animation;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.importAnimation = animation;
        mi.importBlendShapes = false;
        mi.importCameras = false;
        mi.importLights = false;
        if (dirty) mi.SaveAndReimport();
        Debug.Log("HAYYHUMAN " + path + " -> humanoid, animation=" + animation + (dirty ? " (reimported)" : ""));
    }

    static int Count(string path)
    {
        int n = 0;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is AnimationClip && !o.name.StartsWith("__")) n++;
        return n;
    }

    static bool Has(string path, string clip)
    {
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            var c = o as AnimationClip;
            if (c == null) continue;
            if (c.name == clip || c.name.EndsWith("|" + clip)) return true;
        }
        return false;
    }

    static Avatar AvatarOf(string path)
    {
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            var av = o as Avatar;
            if (av != null) return av;
        }
        return null;
    }
}
