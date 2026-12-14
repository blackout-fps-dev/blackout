// REF APK IDENTITY, AND NOTHING ELSE.
//
// BuildScript implements IPreprocessBuildWithReport, so its ApplySettings() runs for EVERY android build in
// this project, including the FPArmsTest one. It names the apk com.sostawy.fps with a versionCode taken from
// the CI run number. That is the shipped game's identity: an apk built that way is either refused by the
// phone (it is debug-signed and version 1) or, if it went through, it would take the place of the copy that
// is on there. The reference build exists to be played next to that copy, not to replace it.
//
// So this runs after ApplySettings (callbackOrder 100 against BuildScript's 0) and gives the apk its own
// package id. It changes no scene, no asset, no player setting the game reads at runtime: only the identity
// the phone files it under.
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public class RefApkSettings : IPreprocessBuildWithReport
{
    public int callbackOrder { get { return 100; } }

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.Android) return;
        string before = PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android);
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.sostawy.fps.refvm");
        PlayerSettings.productName = "BLACKOUT ref";
        PlayerSettings.bundleVersion = "ref-aca506e";
        PlayerSettings.Android.bundleVersionCode = 2000;
        Debug.Log("REFAPK: package was " + before + " -> com.sostawy.fps.refvm, versionCode 2000, version ref-aca506e");
    }
}
