using System.IO;
using UnityEditor;
using UnityEngine;

// REFERENCE RENDER, NOT A LAB. This branch is the project exactly as it stood at aca506e on 12 Dec 19:55 -
// the last commit before he called the test build good - and the only thing added is this entry point, so
// the workflow that renders frames calls the test app's own capture instead of a lab of mine.
//
// FPArmsShots.Run() builds the assets and the scene (FPArmsBuild.MakeAssets and MakeScene), calls the rig's
// own Start, and renders the rig's own camera at 1080x2400. Nothing here touches that path. Its frames are
// copied into the folder the workflow uploads so they arrive with the run.
public static class HandsLab
{
    public static void Run()
    {
        FPArmsShots.Run();
        string outDir = Path.GetDirectoryName(Application.dataPath) + "/Shots/lab";
        try
        {
            Directory.CreateDirectory(outDir);
            if (Directory.Exists("Builds/shots"))
                foreach (var f in Directory.GetFiles("Builds/shots", "*.png"))
                    File.Copy(f, Path.Combine(outDir, Path.GetFileName(f)), true);
            Debug.Log("LAB: reference frames copied to " + outDir);
        }
        catch (System.Exception e) { Debug.Log("LAB: could not copy the reference frames: " + e.Message); }
        EditorApplication.Exit(0);
    }
}
