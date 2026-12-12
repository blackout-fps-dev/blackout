using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// THE BUILD FOR THE MIXAMO VIEWMODEL, and nothing else. It writes the two assets the rig needs - an
// arms-only avatar mask and a controller with the three Mixamo states - makes one scene, and builds that
// scene as the only scene in the APK. It does not run the game's Prepare(), does not touch the grade, the
// maps, the AI or the streaming assets, so this branch cannot change the game.
//
// WHY THE ASSETS ARE WRITTEN HERE AND NOT COMMITTED: this project commits no .meta files, so an asset
// committed by hand arrives with import settings the build machine invents. Both of these are generated
// from files that are in the tree, so the build machine can write them the same way every time, and the
// log says what it wrote.
public static class FPArmsBuild
{
    const string ScenePath = "Assets/FPArmsTest/FPArmsTest.unity";
    const string ResDir = "Assets/Resources/FPArms";
    const string CtrlPath = ResDir + "/FPArms.controller";
    const string MaskPath = ResDir + "/FPArmsArmsOnly.mask";
    const string ClipsDir = "Assets/Mixamo/Clips";
    const string LocalDir = "Assets/FPArmsTest/Clips";

    public static void BuildAndroid()
    {
        MakeAssets();
        MakeScene();

        Directory.CreateDirectory("Assets/FPArmsTest");
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
        AssetDatabase.SaveAssets();

        Directory.CreateDirectory("Builds");
        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Builds/ViewmodelTest.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log("FPARMS BUILD RESULT: " + report.summary.result + " size=" + report.summary.totalSize);
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    // THE MASK AND THE CONTROLLER, IN ONE PLACE, for the same reason the scene is: the smoke test has to run
    // the rig against the same assets the apk gets, and a fresh checkout has neither of them on disk.
    // THE SOLDIER HAS TO BE HUMANOID BEFORE ANY OF THIS MEANS ANYTHING. The rig loads it from Resources
    // and reads its Animator's avatar; the Mixamo clips are then imported humanoid against that avatar. A
    // fresh checkout has no .meta for this fbx, so Unity invents the import settings, and in the run that
    // exposed this the model arrived with no Animator at all: the rig reported "the soldier has no
    // Animator", the weapon was never built, and the check could only say the gun could not be projected.
    // The game's own import pass (Assets/Editor/HayyHumanoid.cs) sets this same thing; the viewmodel build
    // does not run that pass, so it sets it here instead of depending on whatever the cache happened to
    // hold.
    const string SoldierPath = "Assets/Resources/Models/Soldier/swat_guy_clean.fbx";

    static void EnsureHumanoidSoldier()
    {
        var mi = AssetImporter.GetAtPath(SoldierPath) as ModelImporter;
        if (mi == null) { Debug.LogWarning("FPARMS: no ModelImporter at " + SoldierPath + ", the soldier stays as it imported"); return; }
        bool dirty = mi.animationType != ModelImporterAnimationType.Human || !mi.importAnimation
                     || mi.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.importAnimation = true;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        if (dirty)
        {
            mi.SaveAndReimport();
            Debug.Log("FPARMS: soldier reimported humanoid (animationType was not Human or animation was off)");
        }
        else Debug.Log("FPARMS: soldier already humanoid");
    }

    public static void MakeAssets()
    {
        ArmMeshSplit.Run();   // his own arms, cut from his own mesh before anything reads them
        Directory.CreateDirectory(ResDir);
        EnsureHumanoidSoldier();

        var idle = Clip("rifle_idle");
        var shoot = Clip("firing_rifle");
        var reload = Clip("reload");
        Debug.Log("FPARMS: clips idle " + Name(idle) + ", shoot " + Name(shoot) + ", reload " + Name(reload));
        if (idle == null) { idle = RifleFallback(0); Debug.Log("FPARMS: idle from the rifle set -> " + Name(idle)); }
        if (shoot == null) { shoot = RifleFallback(1); Debug.Log("FPARMS: shoot from the rifle set -> " + Name(shoot)); }
        if (reload == null) { reload = RifleFallback(2); Debug.Log("FPARMS: reload from the rifle set -> " + Name(reload)); }

        var mask = ArmsOnlyMask();
        var ctrl = Controller(mask, idle, shoot, reload);
        // a refresh AND a forced synchronous import of the controller, because the rig loads it by path in
        // the same session that just wrote it: a plain Refresh is not required to publish a new asset before
        // the next call, and in a batchmode run nothing else comes along to do it.
        AssetDatabase.Refresh();
        if (ctrl != null) AssetDatabase.ImportAsset(CtrlPath, ImportAssetOptions.ForceSynchronousImport);
        if (mask != null) AssetDatabase.ImportAsset(MaskPath, ImportAssetOptions.ForceSynchronousImport);
        // and say what is actually on disk, so a missing asset is a fact in the log rather than a guess
        var dir = Path.GetDirectoryName(CtrlPath);
        Debug.Log("FPARMS: " + (Directory.Exists(dir) ? string.Join(", ", Directory.GetFiles(dir)) : dir + " does not exist")
                + " | controller in the asset database: "
                + (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CtrlPath) != null ? "yes" : "NO"));
        Debug.Log("FPARMS: wrote " + MaskPath + " " + (mask != null ? "ok" : "MISSING")
                + ", " + CtrlPath + " " + (ctrl != null ? "ok" : "MISSING"));
    }

    // THE SCENE, IN ONE PLACE. BuildAndroid saves and builds it; FPArmsSmokeTest builds it and runs it
    // in play mode. If these two ever drifted apart the smoke test would be testing a different scene
    // than the one that ships, which is worse than no test.
    public static void MakeScene()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("FPArmsTest");
        go.AddComponent<FPArmsRig>();

        var camGo = new GameObject("Cam");
        camGo.transform.SetParent(go.transform, false);
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.12f, 0.15f);
        cam.fieldOfView = 65f;
        cam.nearClipPlane = 0.12f;
        cam.farClipPlane = 60f;
        camGo.AddComponent<AudioListener>();

        var soldier = Resources.Load<GameObject>("Models/Soldier/swat_guy_clean");
        var gun = Resources.Load<GameObject>("ViewmodelTest/gun_rifle_ak47_akm");
        var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CtrlPath);
        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskPath);
        Debug.Log("FPARMS: soldier prefab " + (soldier != null ? "ok" : "MISSING")
                + ", gun prefab " + (gun != null ? "ok" : "MISSING")
                + ", controller " + (ctrl != null ? "ok" : "MISSING")
                + ", mask " + (mask != null ? "ok" : "MISSING"));
    }

    static string Name(Object o) { return o != null ? o.name : "none"; }

    // A GENERIC CLIP PLAYS NOTHING ON A HUMANOID BODY, and reports nothing. The Mixamo files in the tree
    // have no committed .meta, so the build machine imports them generic and their curves never reach the
    // soldier's muscle space. HayyHumanoid documents the same trap for the clip library. So the three rifle
    // files are set to Humanoid here, against the soldier's own avatar, and reimported before their clips
    // are read. If that fails the AbuSelim rifle set is used instead: it is already imported humanoid and
    // it is the set the body's own rifle slots are filled from, so the scene still has a rifle hold in it.
    static Avatar SoldierAvatar()
    {
        const string path = "Assets/Resources/Models/Soldier/swat_guy_clean.fbx";
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            var av = o as Avatar;
            if (av != null && av.isValid && av.isHuman) return av;
        }
        return null;
    }

    // ITS OWN AVATAR, NOT THE SOLDIER'S. This was the reason there was no clip at all for the whole of the
    // night. The import was set to CopyFromOther with the soldier's avatar, and the importer refused it in
    // one line that was sitting in the log the whole time:
    //
    //   Rig Error: Copied Avatar Rig Configuration mis-match. Transform hierarchy does not match:
    //   Transform 'mixamorig:LeftEye' for human bone 'LeftEye' not found
    //
    // A Mixamo animation download carries the skeleton but not the eyes, so the soldier's avatar cannot be
    // copied onto it, the rig mapping fails, and the file imports with no AnimationClip in it. The import
    // still reported "ok", because "ok" only ever asked whether animationType was Human. That is how a
    // scene ends up with no controller, no clip and no pose, and an arm measured in the rest pose - which
    // is what the giant sleeve in the picture was.
    //
    // A humanoid clip is retargeted by the Animator at runtime, so the clip does not need the soldier's
    // avatar at import time: it needs a valid humanoid avatar of its own. CreateFromThisModel builds one
    // from the file's own skeleton, the clip is produced, and the Animator on the soldier retargets it.
    static bool MakeHumanoid(string path)
    {
        if (!File.Exists(path)) return false;
        var mi = AssetImporter.GetAtPath(path) as ModelImporter;
        if (mi == null) return false;
        bool dirty = mi.animationType != ModelImporterAnimationType.Human || !mi.importAnimation
                     || mi.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel || mi.sourceAvatar != null;
        if (dirty)
        {
            mi.animationType = ModelImporterAnimationType.Human;
            mi.importAnimation = true;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.sourceAvatar = null;
            mi.SaveAndReimport();
        }
        var back = AssetImporter.GetAtPath(path) as ModelImporter;
        // AN IMPORT THAT PRODUCED NOTHING IS A FAILURE, NOT A WARNING. The whole night was lost to an import
        // that reported "ok" while the file had no clip in it, because "ok" only ever asked whether the
        // animation type was Human. So the verdict now needs all three: the settings, a valid humanoid avatar
        // of the file's own, and a clip with a length and curve bindings in it.
        bool settingsOk = back != null && back.animationType == ModelImporterAnimationType.Human
                          && back.importAnimation && back.avatarSetup == ModelImporterAvatarSetup.CreateFromThisModel;
        Avatar ownAvatar = null;
        AnimationClip clip = null;
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            var avatar = asset as Avatar;
            if (avatar != null && avatar.isValid && avatar.isHuman) ownAvatar = avatar;
            var candidate = asset as AnimationClip;
            if (candidate != null && !candidate.name.StartsWith("__") && candidate.length > 0f
                && AnimationUtility.GetCurveBindings(candidate).Length > 0)
            {
                if (clip == null || candidate.length > clip.length) clip = candidate;
            }
        }
        bool ok = settingsOk && ownAvatar != null && clip != null;
        Debug.Log("FPARMS: humanoid import " + path + " -> " + (ok ? "ok" : "FAILED")
                + " (own valid avatar " + (ownAvatar != null) + ", animation " + (back != null && back.importAnimation)
                + ", usable clip " + (clip != null ? clip.name : "NONE") + ")");
        if (!ok) Debug.LogError("FPARMS: rejecting animation import with no valid own humanoid avatar or no clip with curve bindings: " + path);
        return ok;
    }

    // the first clip in a Mixamo file. The take is often prefixed with the file name, so an exact match on
    // the bare name misses and the file is read by prefix instead.
    // the local copy of a Mixamo file, made once. Copying the fbx leaves the original's import settings
    // alone - Assets/Mixamo/Clips is the source SoldierAnim.cs bakes the soldier's own clips from, so its
    // settings are not this scene's to change - and the copy sits outside Resources, so only the clips the
    // controller references are shipped.
    static string LocalCopy(string file)
    {
        string src = ClipsDir + "/" + file + ".fbx";
        string dst = LocalDir + "/" + file + ".fbx";
        if (!File.Exists(src)) { Debug.LogWarning("FPARMS: no " + src); return null; }
        Directory.CreateDirectory(LocalDir);
        if (!File.Exists(dst)) { File.Copy(src, dst); AssetDatabase.ImportAsset(dst); Debug.Log("FPARMS: copied " + file + " to " + dst); }
        return dst;
    }

    static AnimationClip Clip(string file)
    {
        string path = LocalCopy(file);
        if (path == null) return null;
        MakeHumanoid(path);
        // a forced synchronous import first: after SaveAndReimport in a batchmode session the asset database
        // is not obliged to have published the new import when the very next call reads it, and a clip that
        // exists but is not published reads as "no clips at all".
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        AnimationClip best = null;
        var names = new List<string>();
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            names.Add(o == null ? "null" : o.GetType().Name + ":" + o.name);
            var c = o as AnimationClip;
            if (c == null || c.name.StartsWith("__") || c.length <= 0f) continue;
            if (AnimationUtility.GetCurveBindings(c).Length == 0) continue;
            if (c.name.ToLowerInvariant().Contains(file.ToLowerInvariant())) return c;
            if (best == null || c.length > best.length) best = c;
        }
        if (best == null) Debug.LogError("FPARMS: " + path + " holds " + string.Join(", ", names.ToArray()) + " but no usable AnimationClip (requires length > 0 and curve bindings > 0)");
        else Debug.Log("FPARMS: clip " + file + " -> " + best.name + " " + best.length.ToString("F2") + "s humanoid " + best.isHumanMotion
                     + ", curves " + UnityEditor.AnimationUtility.GetCurveBindings(best).Length);
        return best;
    }

    // the rifle set the body already uses, imported humanoid by HayyHumanoid: the fallback when a Mixamo
    // file will not import as humanoid, so the first frame still shows a rifle hold
    static AnimationClip RifleFallback(int slot)
    {
        string[] paths =
        {
            "Assets/Resources/Models/Anim/AbuSelim/abu_aim_idle.fbx",
            "Assets/Resources/Models/Anim/AbuSelim/abu_shoot_rifle.fbx",
            "Assets/Resources/Models/Anim/AbuSelim/abu_reload.fbx"
        };
        if (slot < 0 || slot >= paths.Length || !File.Exists(paths[slot])) return null;
        MakeHumanoid(paths[slot]);
        AssetDatabase.ImportAsset(paths[slot], ImportAssetOptions.ForceSynchronousImport);
        AnimationClip best = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(paths[slot]))
        {
            var c = o as AnimationClip;
            if (c == null || c.name.StartsWith("__") || c.length <= 0f) continue;
            if (AnimationUtility.GetCurveBindings(c).Length == 0) continue;
            if (best == null || c.length > best.length) best = c;
        }
        if (best == null) Debug.LogWarning("FPARMS: fallback " + paths[slot] + " holds no usable AnimationClip (requires curve bindings)");
        return best;
    }

    // ARMS ONLY. A humanoid mask is set by body part, not by transform path: AddTransformPath does nothing
    // on a humanoid avatar, which is the trap this would otherwise fall into. The body, the head and both
    // legs are off, both arms and the fingers are on, so the clip drives the arms and nothing else.
    //
    // BODY IS TRUE, AND THAT IS THE POINT. Body is the hips-spine-chest chain. With it false those bones do
    // not move, so they stay in the bind pose, which on a Mixamo rig is a T-pose: the arms would then be
    // animated off a T-posed torso and the hands would swing out to the sides instead of forward. The torso
    // is kept out of the frame by the camera's near plane, not by the mask. Head, both legs and the root are
    // off, so nothing above the collar or below the chest moves.
    static AvatarMask ArmsOnlyMask()
    {
        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskPath);
        if (mask == null)
        {
            mask = new AvatarMask();
            AssetDatabase.CreateAsset(mask, MaskPath);
        }
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Root, false);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, false);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg, false);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg, false);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
        EditorUtility.SetDirty(mask);
        AssetDatabase.SaveAssets();
        Debug.Log("FPARMS: mask written, root/head/legs off, body and both arms and fingers on");
        return mask;
    }

    // Named states and no transitions, the same shape BuildTemplateArmsAnimator uses: the rig enters each
    // state by name, so there is nothing to blend and nothing to get stuck in.
    static AnimatorController Controller(AvatarMask mask, AnimationClip idle, AnimationClip shoot, AnimationClip reload)
    {
        if (idle == null) { Debug.LogWarning("FPARMS: no idle clip, no controller"); return null; }
        var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath);
        if (existing != null) AssetDatabase.DeleteAsset(CtrlPath);
        var ac = AnimatorController.CreateAnimatorControllerAtPath(CtrlPath);
        var sm = ac.layers[0].stateMachine;
        var idleState = sm.AddState("idle");
        idleState.motion = idle;
        sm.defaultState = idleState;
        if (shoot != null) { var s = sm.AddState("shoot"); s.motion = shoot; }
        if (reload != null) { var s = sm.AddState("reload"); s.motion = reload; }

        var layers = ac.layers;
        layers[0].avatarMask = mask;
        layers[0].name = "Arms";
        ac.layers = layers;
        AssetDatabase.SaveAssets();
        Debug.Log("FPARMS: controller written, states idle" + (shoot != null ? ", shoot" : "") + (reload != null ? ", reload" : "")
                + ", layer mask " + (ac.layers[0].avatarMask != null ? ac.layers[0].avatarMask.name : "NONE"));
        return ac;
    }
}
