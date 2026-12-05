using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// Called from the command line: Unity -batchmode -quit -executeMethod BuildScript.BuildAndroid
public class BuildScript
{
    // The startup diagnostic build: one scene, one camera, one script. Its job is
    // to tell us whether a Unity player starts on the phone at all.
    public static void BuildDiagnosticAndroid()
    {
        const string scenePath = "Assets/Scenes/Diagnostic.unity";
        Directory.CreateDirectory("Assets/Scenes");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // A camera serialised into the scene, so a solid blue screen is proof that
        // rendering works even if the diagnostic script never runs.
        var camGo = new GameObject("DiagCamera");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.35f, 0.85f, 1f);
        camGo.transform.position = new Vector3(0f, 1.2f, -3.2f);
        camGo.transform.rotation = Quaternion.Euler(8f, 0f, 0f);

        var bootGo = new GameObject("DiagnosticBoot");
        bootGo.AddComponent<DiagnosticBoot>();

        EditorSceneManager.SaveScene(scene, scenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };

        PlayerSettings.companyName = "Instinct";
        PlayerSettings.productName = "Football Diag";
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.sostawy.football3d");
        PlayerSettings.bundleVersion = "0.4-diag";
        PlayerSettings.Android.bundleVersionCode = 41;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)26;
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)33;
        PlayerSettings.Android.forceInternetPermission = true;
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });

        Directory.CreateDirectory("Builds");
        var options = new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            locationPathName = "Builds/FootballDiag.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log("BUILD RESULT: " + report.summary.result + " size=" + report.summary.totalSize);
        if (report.summary.result != BuildResult.Succeeded)
        {
            EditorApplication.Exit(1);
        }
        EditorApplication.Exit(0);
    }

    public static void BuildAndroid()
    {
        const string scenePath = "Assets/Scenes/Football.unity";
        if (!File.Exists(scenePath))
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("FootballBootstrap");
            go.AddComponent<FootballBootstrap>();
            EditorSceneManager.SaveScene(scene, scenePath);
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };

        PlayerSettings.companyName = "Instinct";
        PlayerSettings.productName = "Football 3D";
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.sostawy.football3d");
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        // 26 is the lowest API level Unity 6 accepts (AndroidApiLevel22 members are obsolete errors).
        PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)26;
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)33;  // Android 16 devices enforce 16KB page alignment for targetSdk 35+; 33 keeps the IL2CPP libs loadable
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });

        Directory.CreateDirectory("Builds");
        var options = new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            locationPathName = "Builds/Football3D.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log("BUILD RESULT: " + report.summary.result);
        if (report.summary.result != BuildResult.Succeeded)
        {
            EditorApplication.Exit(1);
        }
        EditorApplication.Exit(0);
    }
}
