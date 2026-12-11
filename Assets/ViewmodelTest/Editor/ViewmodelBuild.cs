using System.IO;
using UnityEditor;
// BuildReport and BuildResult live in the build reporting namespace, and the result of the build is the
// one thing this file has to be able to read back
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// THE BUILD FOR THE STANDALONE VIEWMODEL, and nothing else. It makes a scene with one object in it, saves it
// beside this file, and builds that scene as the only scene in the APK. It does not run the game's Prepare(),
// does not touch the grade, the maps, the AI or the streaming assets, so this branch cannot change the game.
public static class ViewmodelBuild
{
    const string ScenePath = "Assets/ViewmodelTest/ViewmodelTest.unity";

    public static void BuildAndroid()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("ViewmodelTest");
        go.AddComponent<ViewmodelRig>();

        // THE CAMERA AND THE RIG ARE PART OF THE SCENE, not made at runtime. BlackoutViewmodelRig's references are
        // private serialized fields - that is deliberate, and it is what stops a second script from reaching in and
        // becoming a second writer - so they are set here, in the editor, where a reference is a real reference.
        var camGo = new GameObject("Cam");
        camGo.transform.SetParent(go.transform, false);
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.12f, 0.15f);
        cam.fieldOfView = 65f;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 60f;
        var vmRig = camGo.AddComponent<BlackoutViewmodelRig>();
        var handsPrefab = Resources.Load<GameObject>("Hands/AK74M/scene");
        var weaponPrefab = Resources.Load<GameObject>("ViewmodelTest/gun_rifle_ak47_akm");
        var so = new SerializedObject(vmRig);
        so.FindProperty("fpsCamera").objectReferenceValue = cam;
        so.FindProperty("handsPrefab").objectReferenceValue = handsPrefab;
        so.FindProperty("startingWeapon").objectReferenceValue = weaponPrefab;
        so.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log("VMTEST: scene rig wired camera " + (cam != null) + ", hands prefab " + (handsPrefab != null)
            + ", starting weapon " + (weaponPrefab != null));

        Directory.CreateDirectory("Assets/ViewmodelTest");
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();

        // what the build actually contains, printed once so a missing prefab or material is a line in the log
        // instead of a black screen on his phone
        var gun = Resources.Load<GameObject>("ViewmodelTest/gun_rifle_ak47_akm");
        var hands = Resources.Load<GameObject>("Models/ArmsTpl/Arms");
        var gunMat = Resources.Load<Material>("ViewmodelTest/ViewmodelGun");
        var skinMat = Resources.Load<Material>("ViewmodelTest/ViewmodelHands");
        Debug.Log("VMTEST: gun prefab " + (gun != null ? "ok" : "MISSING")
                + ", hands prefab " + (hands != null ? "ok" : "MISSING")
                + ", gun material " + (gunMat != null ? gunMat.name + " shader " + (gunMat.shader != null ? gunMat.shader.name : "NULL")
                                        + " albedo " + (gunMat.GetTexture("_MainTex") != null ? "bound" : "MISSING")
                                        + " normal " + (gunMat.GetTexture("_BumpMap") != null ? "bound" : "MISSING") : "MISSING")
                + ", hands material " + (skinMat != null ? skinMat.name : "MISSING"));

        Directory.CreateDirectory("Builds");
        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Builds/ViewmodelTest.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log("VMTEST BUILD RESULT: " + report.summary.result + " size=" + report.summary.totalSize);
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
