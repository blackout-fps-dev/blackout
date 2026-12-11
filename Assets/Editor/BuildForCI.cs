using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// External CI entry point: BuildForCI.BuildAndroidCI
//
// It is BuildScript.BuildAndroid, with the three things a hosted runner needs and a Unity Build
// Automation job does not:
//
//   1. it never exits the editor. BuildAndroid ends with EditorApplication.Exit, which is right when
//      the machine is disposable and wrong here, because the action closes the editor itself and then
//      reads the artifact.
//   2. the APK path comes from BLACKOUT_APK_PATH, and falls back to build/Blackout.apk.
//   3. it signs with the keystore in the environment when all of it is there, and with the debug key
//      when it is not, so a run without secrets still produces an APK that installs.
//
// BuildScript.BuildAndroid is untouched, so the Unity Build Automation path stays exactly as it was.
public static class BuildForCI
{
    const string ScenePath = "Assets/Scenes/Fps.unity";

    public static void BuildAndroidCI()
    {
        // Prepare generates the scene, the materials and the street block, and applies the Android
        // settings. It has to run before signing is set, because it rewrites PlayerSettings.
        BuildScript.Prepare();

        // The per-map cost lines. Every map prints its own draw groups, verts, tris, colliders and
        // lights when it is built, but that happens at runtime on the phone, so the build log never
        // had them. This builds each map once here and throws it away again, so the numbers land in
        // the log beside the apk they belong to. It never fails the build.
        try { MapStats.Dump(); } catch (System.Exception e) { Debug.LogWarning("MAPSTAT aborted: " + e.Message); }

        string path = System.Environment.GetEnvironmentVariable("BLACKOUT_APK_PATH");
        if (string.IsNullOrEmpty(path)) path = "build/Blackout.apk";
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        bool signed = ApplySigning();

        // an .aab would land at the .apk path and install on nothing
        EditorUserBuildSettings.buildAppBundle = false;

        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = path,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };

        Debug.Log("CI BUILD: " + path + " signed with " + (signed ? "the keystore from the environment" : "the debug key, no keystore in the environment"));
        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log("BUILD RESULT: " + report.summary.result + " size=" + report.summary.totalSize);

        if (report.summary.result != BuildResult.Succeeded)
        {
            // throw instead of exiting: the job has to fail, and the reason in the log has to be this
            // one, not a timeout after the editor sat there finished
            throw new System.Exception("CI BUILD FAILED: " + report.summary.result + " - see the log above");
        }

        // the same two checks BuildAndroid runs after a successful build. Both are guarded inside and
        // return on their own when the runner has no editor at /opt/unity or no xvfb.
        BuildScript.CheckVibrate();
        BuildScript.CaptureShots();
        Debug.Log("CI BUILD OK: " + path);
    }

    // Keystore from the environment, in the same four pieces the editor asks for. If any of the three
    // required pieces is missing the whole thing falls back to debug signing, because half a release
    // key produces an APK that fails to install and looks like a code problem.
    static bool ApplySigning()
    {
        string ks = System.Environment.GetEnvironmentVariable("BLACKOUT_KEYSTORE_PATH");
        string ksPass = System.Environment.GetEnvironmentVariable("BLACKOUT_KEYSTORE_PASS");
        string alias = System.Environment.GetEnvironmentVariable("BLACKOUT_KEY_ALIAS");
        string aliasPass = System.Environment.GetEnvironmentVariable("BLACKOUT_KEY_ALIAS_PASS");

        if (string.IsNullOrEmpty(ks) || string.IsNullOrEmpty(ksPass) || string.IsNullOrEmpty(alias))
        {
            PlayerSettings.Android.useCustomKeystore = false;
            return false;
        }
        if (!File.Exists(ks))
        {
            Debug.LogWarning("CI SIGNING: no keystore at " + ks + ", falling back to the debug key");
            PlayerSettings.Android.useCustomKeystore = false;
            return false;
        }

        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = ks;
        PlayerSettings.Android.keystorePass = ksPass;
        PlayerSettings.Android.keyaliasName = alias;
        PlayerSettings.Android.keyaliasPass = string.IsNullOrEmpty(aliasPass) ? ksPass : aliasPass;
        return true;
    }
}
