using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

// Unity Build Automation entry point: UbaPreExport.Apply
//
// Build Automation has no "custom build method" field. It opens the project and exports it itself,
// and the only editor-side hook before that export is the Pre-Export Method. This class is that hook:
// it is BuildScript.Prepare's sequence with the signing left out, because Build Automation signs from
// the keystore in its own credentials screen and the keystore secrets are not in this environment.
//
// BuildScript itself is not changed. The GitHub path still builds through BuildScript.BuildAndroid
// exactly as before, and this class calls into BuildScript rather than replacing it.
public static class UbaPreExport
{
    const string ScenePath = "Assets/Scenes/Fps.unity";
    const string ManifestPath = "Assets/Plugins/Android/AndroidManifest.xml";

    static bool applied;

    // The name that goes in the dashboard's Pre-Export Method field.
    public static void Apply()
    {
        // the car-prototype branch carries its own pre-export: the FPS scene, package and signing
        // checks below do not describe it, so it never reaches them
        if (CarPrototypeBuild.Enabled)
        {
            Debug.Log("UBA: car prototype branch, the FPS pre-export is bypassed on purpose");
            CarPrototypeBuild.Prepare();
            return;
        }
        try { ApplyInner(); }
        catch (System.Exception e)
        {
            // a half-configured project must never reach the phone looking finished, and the reason in
            // the log has to be the real one: the whole exception goes there before it is rethrown
            Debug.LogError("UBA: pre-export FAILED, full exception follows:\n" + e.ToString());
            throw;
        }
    }

    static void ApplyInner()
    {
        if (applied)
        {
            Debug.Log("UBA: pre-export already ran in this editor session, verifying only");
            Verify();
            return;
        }

        Debug.Log("UBA: pre-export start, unity " + Application.unityVersion);

        // Everything BuildScript.Prepare does up to the signing step: the materials and the scene are
        // generated there, so this is the step that makes the project buildable at all.
        bool stoppedAtSigning = false;
        try { BuildScript.Prepare(); }
        catch (System.Exception e)
        {
            if (e.Message == null || !e.Message.StartsWith("SIGNING:"))
            {
                // not the step this class expects: say what it actually was, then let it fail the build
                Debug.LogError("UBA: Prepare threw something other than the signing step, rethrowing as is:\n" + e.ToString());
                throw;
            }
            stoppedAtSigning = true;
            Debug.Log("UBA: " + e.Message + " - expected here, Build Automation signs from its own credentials");
        }

        // ConfigureSigning sits in the middle of BuildScript.ApplySettings, so when it throws, the four
        // steps after it there and the steps after ApplySettings in Prepare never ran. They run here, in
        // the same order, with the same tolerance: a graphics or capture step must not fail the build.
        if (stoppedAtSigning) FinishWithoutSigning();

        Verify();
        AssetDatabase.SaveAssets();
        applied = true;

        // Build Automation has no display and runs no second editor process, so BuildScript.CaptureShots
        // never runs on this path: this build carries no frames and no clip. The APK is the deliverable
        // and the phone is the judge. Said out loud, so a missing frame is not read as a broken build.
        Debug.Log("UBA: capture skipped on purpose - no display and no post-build editor process here, "
            + "BuildScript.CaptureShots is not called, this build has no frames or clip");

        Debug.Log("UBA: pre-export done");
    }

    static void FinishWithoutSigning()
    {
        AppIcon.Run();
        AssetDatabase.SaveAssets();
        EnsureVibratePermission();
        SoldierMat.Run();
        GunsMat.Run();

        try { HayyHumanoid.Run(); } catch (System.Exception e) { Debug.LogWarning("HAYYHUMAN: " + e.Message); }
        try { BlackoutNightSetup.SetupNight(); Debug.Log("GFX: night lighting applied"); }
        catch (System.Exception e) { Debug.LogWarning("GFX: night setup failed: " + e.Message); }
        if (BuildScript.BlackoutCityOnly)
        {
            // the street is a map the player can pick now, so a block that did not build has to stop
            // the export instead of shipping an APK that opens on a scene without it
            BlackoutEgyptBlockBuilder.VerifyHeadless();
            if (!File.Exists("Assets/BlackoutCity/Prefabs/BlackoutEgyptBlock.prefab"))
                BlackoutEgyptBlockBuilder.Build();   // Prepare already built it once in this session
            BlackoutEgyptBlockBuilder.PublishToResources();
            Debug.Log("CITY: egyptian street block built and published into Resources");
        }
#if UNITY_POST_PROCESSING_STACK_V2
        try { BlackoutPostFXSetup.Run(); } catch (System.Exception e) { Debug.LogWarning("GFX: postfx resources: " + e.Message); }
#endif
        try { BlackoutHandsSetup.Run(); } catch (System.Exception e) { Debug.LogWarning("HANDS: setup failed: " + e.Message); }
        try { GunRigLog.Run(); } catch (System.Exception e) { Debug.LogWarning("MUZZLE: probe failed: " + e.Message); }
        try { Loc.Load(); } catch (System.Exception e) { Debug.LogWarning("LocCheck: " + e.Message); }
        try { BuildScript.ExtractArmsClips(); } catch (System.Exception e) { Debug.LogWarning("ARMCLIPS: " + e.Message); }
        try { BuildScript.BuildTemplateArmsAnimator(); } catch (System.Exception e) { Debug.LogWarning("TPLARMS: " + e.Message); }
        // the two Abu Selim clips that carry hip drift: flattened into their own assets here, so the
        // export carries the fixed copy. A failure is a warning, not a stopped build: the game falls
        // back to the raw clip and still moves.
        try { AbuRootFix.Run(); } catch (System.Exception e) { Debug.LogWarning("ABUFIX: skipped, " + e.Message); }
    }

    // Mirrors BuildScript.EnsureVibratePermission, which is private there. The editor image ships no
    // manifest template with the permission, so the template is copied into the project and the one
    // line added; everything else stays byte for byte.
    //
    // The Windows build image does not keep that template where the first version of this looked (build
    // 4 died on it), so every AndroidPlayer layout is searched and the file is checked to be a real
    // player manifest before it is used. When none is found the searched places go to the log and the
    // build continues: Unity writes its own default manifest at export, so the only thing lost is the
    // VIBRATE permission, and a silent rumble must never be able to sink a build.
    static void EnsureVibratePermission()
    {
        try
        {
            string tpl = FindManifestTemplate();
            if (tpl == null) return; // already logged every place it looked
            string xml = File.ReadAllText(tpl);
            if (!xml.Contains("android.permission.VIBRATE"))
            {
                int close = xml.LastIndexOf("</manifest>");
                if (close < 0) { Debug.LogWarning("VIBRATE: template has no closing manifest tag: " + tpl); return; }
                xml = xml.Insert(close, "  <uses-permission android:name=\"android.permission.VIBRATE\" />\n");
            }
            // the package is whatever the build sets, not a name hardcoded here
            string appId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            var pkg = System.Text.RegularExpressions.Regex.Match(xml, "package=\"[^\"]*\"");
            if (pkg.Success && !string.IsNullOrEmpty(appId))
                xml = xml.Remove(pkg.Index, pkg.Length).Insert(pkg.Index, "package=\"" + appId + "\"");
            Directory.CreateDirectory("Assets/Plugins/Android");
            File.WriteAllText(ManifestPath, xml);
            AssetDatabase.Refresh();
            Debug.Log("VIBRATE: manifest written from " + tpl + " as " + appId);
        }
        catch (System.Exception e) { Debug.LogWarning("VIBRATE: " + e.Message); }
    }

    // Unity moves the Android player data between installers (Editor/Data/PlaybackEngines on Windows,
    // Unity.app/Contents/PlaybackEngines on macOS, and a Variations tree inside either), so the file is
    // searched for rather than assumed, and only a file that really declares the player activity counts.
    static string FindManifestTemplate()
    {
        var roots = new List<string>();
        string dir = Path.GetDirectoryName(EditorApplication.applicationPath);
        if (!string.IsNullOrEmpty(dir))
        {
            roots.Add(dir + "/Data/PlaybackEngines/AndroidPlayer");
            roots.Add(dir + "/PlaybackEngines/AndroidPlayer");
            string up = Path.GetDirectoryName(dir);
            if (!string.IsNullOrEmpty(up)) roots.Add(up + "/PlaybackEngines/AndroidPlayer");
        }
        if (!string.IsNullOrEmpty(EditorApplication.applicationContentsPath))
            roots.Add(EditorApplication.applicationContentsPath + "/PlaybackEngines/AndroidPlayer");

        var seen = new List<string>();
        foreach (var r in roots)
        {
            if (!Directory.Exists(r)) continue;
            string apk = r + "/Apk/AndroidManifest.xml";
            if (File.Exists(apk))
            {
                if (IsPlayerManifest(apk)) return apk;
                seen.Add(apk);
            }
            try
            {
                foreach (var f in Directory.GetFiles(r, "AndroidManifest.xml", SearchOption.AllDirectories))
                {
                    if (seen.Contains(f)) continue;
                    seen.Add(f);
                    if (IsPlayerManifest(f)) return f;
                }
            }
            catch (System.Exception e) { Debug.LogWarning("VIBRATE: could not search " + r + ": " + e.Message); }
        }
        Debug.LogWarning("VIBRATE: no Unity player manifest template on this machine, the VIBRATE permission is not added "
            + "and the build continues without it. Looked in: "
            + (seen.Count == 0 ? "no AndroidPlayer folder under " + string.Join(", ", roots.ToArray())
                               : string.Join(", ", seen.ToArray())));
        return null;
    }

    static bool IsPlayerManifest(string path)
    {
        try
        {
            string t = File.ReadAllText(path);
            return t.Contains("<manifest") && t.Contains("<activity") && t.Contains("unityplayer");
        }
        catch { return false; }
    }

    // The build must fail loudly here rather than export a project that is half set up.
    static void Verify()
    {
        var bad = new List<string>();

        if (!File.Exists(ScenePath)) bad.Add("the scene " + ScenePath + " was never built");
        else
        {
            long bytes = new FileInfo(ScenePath).Length;
            if (bytes < 2000) bad.Add("the scene is only " + bytes + " bytes, it looks empty");
        }
        // a missing custom manifest only costs the rumble: Unity exports its own default one, so this
        // warns instead of stopping a build that is otherwise ready for the phone
        if (!File.Exists(ManifestPath)) Debug.LogWarning("UBA: no " + ManifestPath + " - haptics stay silent, the build continues");
        else if (!File.ReadAllText(ManifestPath).Contains("android.permission.VIBRATE")) Debug.LogWarning("UBA: " + ManifestPath + " carries no VIBRATE permission");

        string appId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
        if (string.IsNullOrEmpty(appId)) bad.Add("no android application id");
        if (PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64) bad.Add("architectures are " + PlayerSettings.Android.targetArchitectures);
        if ((int)PlayerSettings.Android.minSdkVersion != 26) bad.Add("minSdk is " + (int)PlayerSettings.Android.minSdkVersion);
        if ((int)PlayerSettings.Android.targetSdkVersion != 33) bad.Add("targetSdk is " + (int)PlayerSettings.Android.targetSdkVersion);
        if (PlayerSettings.colorSpace != ColorSpace.Linear) bad.Add("colour space is " + PlayerSettings.colorSpace);
        if (PlayerSettings.defaultInterfaceOrientation != UIOrientation.LandscapeLeft) bad.Add("orientation is " + PlayerSettings.defaultInterfaceOrientation);

        if (bad.Count > 0)
            throw new System.Exception("UBA: pre-export left the project wrong: " + string.Join("; ", bad.ToArray()));

        Debug.Log("UBA: verified " + appId + ", ARM64, sdk 26-33, linear, landscape, scene "
            + new FileInfo(ScenePath).Length + " bytes");
    }
}

// Unity Build Automation post-export hook: UbaPostExport.Check
//
// BuildScript.CheckVibrate ran after the build on the GitHub path, and a post-export method is the one
// place that still runs after the export on Build Automation. It takes the exported project path, which
// is the documented signature: public static void PostExport(string exportPath).
//
// What it can prove: the VIBRATE permission is in the manifest Unity handed to Gradle. What it cannot:
// the fully merged manifest only exists after Gradle runs, which is past this hook. A warning here means
// haptics may be silent on the phone; it never fails a build that already produced an APK.
public static class UbaPostExport
{
    public static void Check(string exportPath)
    {
        try
        {
            Debug.Log("UBA: post-export on " + (string.IsNullOrEmpty(exportPath) ? "(no path given)" : exportPath));
            var hits = new List<string>();
            var roots = new List<string>();
            if (!string.IsNullOrEmpty(exportPath)) roots.Add(exportPath);
            roots.Add("Temp");
            roots.Add("Assets/Plugins/Android");
            roots.Add("Library");
            foreach (var dir in roots)
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var f in Directory.GetFiles(dir, "AndroidManifest.xml", SearchOption.AllDirectories))
                {
                    if (File.ReadAllText(f).Contains("android.permission.VIBRATE")) hits.Add(f);
                }
            }
            if (hits.Count > 0) Debug.Log("VIBRATE: the exported manifest carries the permission (" + hits[0] + ")");
            else Debug.LogWarning("VIBRATE: no exported manifest carries the permission, haptics stay silent");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("VIBRATE: post-export check failed: " + e);
        }
    }
}
