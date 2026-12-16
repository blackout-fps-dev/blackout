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

    // The rifle set. The body carries a rifle now, and every aim, shoot and reload clip in the UAL
    // library is a pistol pose, so these three files are the ones the body's rifle slots are filled
    // from. The build's model pass pins every fbx under /Anim/ to a generic rig, and a generic clip
    // does not retarget onto a humanoid body: it plays nothing and reports nothing. Imported humanoid
    // against the library's own avatar, they bind by muscle curve like any other humanoid clip.
    static readonly string[] Rifle =
    {
        "Assets/Resources/Models/Anim/AbuSelim/abu_aim_idle.fbx",
        "Assets/Resources/Models/Anim/AbuSelim/abu_shoot_rifle.fbx",
        "Assets/Resources/Models/Anim/AbuSelim/abu_reload.fbx",
        // THE ENEMY TEAM'S MATCHER READS THESE BY EXACT NAME, so the files keep the names it wrote. They
        // sit in this folder and not in Mixamo because the build's model pass pins every fbx under /Anim/
        // to a generic rig, and a generic clip does not retarget onto the humanoid body: it plays nothing
        // and says nothing. This folder is the one the pass puts back on the library avatar.
        "Assets/Resources/Models/Anim/AbuSelim/grenade_throw.fbx",
        "Assets/Resources/Models/Anim/AbuSelim/crouch_idle.fbx",
        "Assets/Resources/Models/Anim/AbuSelim/crouch_aim_idle.fbx",
        "Assets/Resources/Models/Anim/AbuSelim/firing_rifle.fbx",
        "Assets/Resources/Models/Anim/AbuSelim/rifle_reload.fbx",
        "Assets/Resources/Models/Anim/AbuSelim/hit_front.fbx",
        "Assets/Resources/Models/Anim/AbuSelim/hit_back.fbx",
        "Assets/Resources/Models/Anim/AbuSelim/death_front.fbx",
        "Assets/Resources/Models/Anim/AbuSelim/death_back.fbx",
        "Assets/Resources/Models/Anim/AbuSelim/death_right.fbx",
    };

    static readonly string[] Want =
    {
        "Pistol_Idle_Loop", "Walk_Loop", "Jog_Fwd_Loop", "Pistol_Aim_Neutral",
        "Pistol_Shoot", "Hit_Chest", "Death01"
    };

    public static void Run()
    {
        // The Quantum bodies first, before any of the early returns below: a missing clip library or
        // SWAT file must not leave the new bodies imported as props with no avatar.
        ImportQuantum();
        if (!File.Exists(Src)) { Debug.LogWarning("HAYYHUMAN source clip fbx missing: " + Src); return; }
        if (!File.Exists(Dst)) { Debug.LogWarning("HAYYHUMAN soldier fbx missing: " + Dst); return; }

        Import(Src, true);
        var libAvatar = AvatarOf(Src);
        int rifle = 0, human = 0;
        foreach (var r in Rifle) if (ImportRifle(r, libAvatar)) rifle++;
        // A COUNT THAT CAN BE READ ON A PUBLIC CONSOLE: no paths, no clip names, just how many of the set
        // came in on the library avatar and how many of those are actually humanoid afterwards.
        foreach (var r in Rifle)
        {
            // READ THE IMPORTER, NOT THE FBX'S OWN AVATAR. A clip imported CopyFromOther has no avatar
            // sub-asset of its own, so asking the asset reported 0 of 13 for a set that was imported fine.
            var mi2 = AssetImporter.GetAtPath(r) as ModelImporter;
            if (mi2 == null) continue;
            if (mi2.animationType == ModelImporterAnimationType.Human
                && mi2.sourceAvatar != null && mi2.sourceAvatar.isValid && mi2.sourceAvatar.isHuman) human++;
        }
        Debug.Log("HAYYHUMAN SUMMARY humanoid " + human + " of " + Rifle.Length + " (imported " + rifle + ")");
        Debug.Log("HAYYHUMAN rifle clips imported humanoid: " + rifle + " of " + Rifle.Length);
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

    // The Quantum bodies and the light copy of the first one. The build's own model pass imports
    // every fbx outside /Anim/, /Char/ and /Karim/ as a prop: generic rig, no animation, no avatar.
    // A humanoid clip played on a body with no avatar does nothing and reports nothing, so these
    // three are put back as humanoid here. They carry no animation of their own, which is why
    // importAnimation stays false: the avatar is all they need to carry the soldier's clip library.
    const string QDir = "Assets/Resources/Models/Quantum/";
    static void ImportQuantum()
    {
        string a = QDir + "SoldierA_Quantum.fbx", b = QDir + "SoldierB_Quantum.fbx", l = QDir + "SoldierA_LOD1.fbx";
        string e = QDir + "SoldierB_Enemy.fbx", el = QDir + "SoldierB_Enemy_LOD1.fbx";
        ImportBody(a, null);
        var avA = File.Exists(a) ? AvatarOf(a) : null;
        // B has the same bone names as A, so it takes A's avatar instead of building a second one that
        // could differ from it. The light body is the same skeleton with the fingers taken out.
        ImportBody(b, avA);
        ImportBody(l, avA);
        // The enemy is its own model (B's head, plain clothes) on the same rig. It builds its own avatar
        // from its own bones, because a body whose avatar is copied from a different mesh only works
        // while the two rest poses match exactly, and its light copy then follows that avatar.
        ImportBody(e, null);
        var avE = File.Exists(e) ? AvatarOf(e) : null;
        ImportBody(el, avE);
        foreach (var p in new[] { a, b, l, e, el })
        {
            if (!File.Exists(p)) { Debug.LogWarning("QUANTUM missing: " + p); continue; }
            var av = AvatarOf(p);
            Debug.Log("QUANTUMAV " + p + " avatar=" +
                      (av == null ? "none" : av.isValid ? (av.isHuman ? "human" : "valid-not-human") : "invalid"));
        }
    }

    static void ImportBody(string path, Avatar src)
    {
        if (!File.Exists(path)) { Debug.LogWarning("QUANTUM body missing: " + path); return; }
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        var mi = AssetImporter.GetAtPath(path) as ModelImporter;
        if (mi == null) { Debug.LogWarning("QUANTUM no ModelImporter for " + path); return; }
        mi.animationType = ModelImporterAnimationType.Human;
        mi.importAnimation = false;
        mi.importBlendShapes = false; mi.importCameras = false; mi.importLights = false;
        if (src != null) { mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; mi.sourceAvatar = src; }
        else { mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; }
        mi.SaveAndReimport();
        Debug.Log("QUANTUM " + path + " -> humanoid on " + (src != null ? "A's avatar" : "its own bones"));
    }

    // A rifle clip is a stationary pose, so the root is locked into the pose: without it the body
    // carries whatever offset the clip was authored from and slides out of its own collider.
    static bool ImportRifle(string path, Avatar libAvatar)
    {
        if (!File.Exists(path)) { Debug.LogWarning("HAYYHUMAN rifle clip missing: " + path); return false; }
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        var mi = AssetImporter.GetAtPath(path) as ModelImporter;
        if (mi == null) { Debug.LogWarning("HAYYHUMAN no ModelImporter for " + path); return false; }
        bool dirty = mi.animationType != ModelImporterAnimationType.Human || !mi.importAnimation;
        mi.animationType = ModelImporterAnimationType.Human;
        if (libAvatar != null)
        {
            if (mi.avatarSetup != ModelImporterAvatarSetup.CopyFromOther || mi.sourceAvatar != libAvatar) dirty = true;
            mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            mi.sourceAvatar = libAvatar;
        }
        else if (mi.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel) dirty = true;
        mi.importAnimation = true;
        mi.importBlendShapes = false; mi.importCameras = false; mi.importLights = false;
        mi.isReadable = false;
        var clips = mi.defaultClipAnimations;
        for (int i = 0; i < clips.Length; i++)
        {
            clips[i].lockRootRotation = true;
            clips[i].lockRootHeightY = true;
            clips[i].lockRootPositionXZ = true;
            // the two standing-crouch poses are held, the rest are one-shots
            clips[i].loopTime = path.Contains("aim_idle") || path.Contains("crouch_idle");
        }
        if (clips.Length > 0) { mi.clipAnimations = clips; dirty = true; }
        if (dirty) mi.SaveAndReimport();
        Debug.Log("HAYYHUMAN rifle " + path + " -> humanoid" + (libAvatar != null ? " on the library avatar" : " from its own bones"));
        return true;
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
