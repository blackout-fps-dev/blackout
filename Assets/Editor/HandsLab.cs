using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

// THE VIEWMODEL LAB. One camera, one wall, two rigs, four frames.
//
// The walk capture costs fifteen minutes a run and renders a whole city to answer a question about two
// metres of geometry in front of the lens. This renders the viewmodel alone, against a flat wall, at the
// gameplay field of view, and writes four frames: the rifle at the hip, the rifle aimed, the pistol at the
// hip, the pistol aimed. Each frame comes with the drawn size in metres, the distance from the eye and
// whether the camera can see the box, so a picture and a number always arrive together.
//
// It runs the production paths - HandsRig.Attach and Tt33Rig.Attach, the same calls the game makes - so a
// frame that is right here is a frame that is right on the phone, and a frame that is wrong costs five
// minutes instead of fifteen.
//
//   xvfb-run -a Unity -batchmode -force-glcore -projectPath <copy> \
//     -executeMethod HandsLab.Run -logFile <log>
public static class HandsLab
{
    const int W = 1280, H = 720;
    static string OutDir { get { return Path.GetDirectoryName(Application.dataPath) + "/Shots/lab"; } }

    public static void Run()
    {
        int fails = 0;
        try
        {
            BlackoutHandsSetup.Run();

            var camGo = new GameObject("LabCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.12f, 0.15f);
            cam.fieldOfView = 65f;      // the game's hip field of view
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 60f;
            camGo.transform.position = new Vector3(0f, 1.6f, 0f);

            // a wall, because a frame with nothing behind the hands cannot be read for depth
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "LabWall";
            wall.transform.position = new Vector3(0f, 1.4f, 3.0f);
            wall.transform.localScale = new Vector3(10f, 6f, 0.2f);
            var wm = wall.GetComponent<Renderer>();
            if (wm != null)
            {
                var sh = Shader.Find("Standard");
                var mat = new Material(sh != null ? sh : Shader.Find("Legacy Shaders/Diffuse"));
                mat.color = new Color(0.32f, 0.31f, 0.29f);
                wm.sharedMaterial = mat;
            }
            var keyGo = new GameObject("LabKey");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.2f;
            key.color = new Color(1f, 0.97f, 0.92f);
            keyGo.transform.rotation = Quaternion.Euler(35f, 25f, 0f);

            Directory.CreateDirectory(OutDir);

            // ---- the rifle rig, its own AK, hip and aimed
            var rig = HandsRig.Attach(camGo.transform);
            if (rig == null) { Debug.Log("LAB FAILED: the hands rig did not build"); fails++; }
            else
            {
                var anim = rig.GetComponentInChildren<Animator>();
                if (anim != null) { anim.Play("Idle", 0, 0.15f); for (int i = 0; i < 10; i++) anim.Update(0.033f); }
                Pump(rig, 6);
                rig.SetAim(0f, 1f);
                Pump(rig, 6);
                Shot(cam, "rifle_hip", "HandsRig");
                rig.SetAim(1f, 1f);
                Pump(rig, 10);
                Shot(cam, "rifle_ads", "HandsRig");
            }

            // ---- the pistol rig, which the mission opens with, hip and aimed
            var tt = Tt33Rig.Attach(camGo.transform, camGo.transform, new Color(0.42f, 0.42f, 0.44f));
            if (tt == null) { Debug.Log("LAB FAILED: the pistol rig did not build: " + Tt33Rig.LastFail); fails++; }
            else
            {
                for (int i = 0; i < 8; i++) tt.Drive(0.033f, 0f, -1f, 0f, 0f, 0f);
                Shot(cam, "pistol_hip", "Tt33Rig");
                for (int i = 0; i < 12; i++) tt.Drive(0.033f, 1f, -1f, 0f, 0f, 0f);
                Shot(cam, "pistol_ads", "Tt33Rig");
            }

            Debug.Log("LAB DONE, fails=" + fails);
            EditorApplication.Exit(fails == 0 ? 0 : 1);
        }
        catch (System.Exception e)
        {
            Debug.Log("LAB THREW: " + e);
            EditorApplication.Exit(1);
        }
    }

    // One frame, plus the numbers that say what is in it: the drawn size of every renderer under the rig,
    // its distance from the eye, and whether the camera's frustum contains the box.
    static void Shot(Camera cam, string name, string rigName)
    {
        var rig = cam.transform.Find(rigName);
        if (rig == null) { Debug.Log("LAB " + name + ": no " + rigName + " under the camera"); return; }
        var planes = GeometryUtility.CalculateFrustumPlanes(cam);
        Debug.Log("LAB " + name + " fov=" + cam.fieldOfView.ToString("F1")
                  + " rig=" + rigName + " active=" + rig.gameObject.activeInHierarchy
                  + " scale=" + rig.lossyScale.ToString("F3"));
        foreach (var r in rig.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            var b = r.bounds;
            if (b.size.sqrMagnitude < 1e-9f) continue;
            Debug.Log("LAB " + name + " " + r.name + " on=" + r.enabled + " live=" + r.gameObject.activeInHierarchy
                      + " size=" + b.size.ToString("F3")
                      + " dist=" + Vector3.Distance(cam.transform.position, b.center).ToString("F3")
                      + " inView=" + GeometryUtility.TestPlanesAABB(planes, b));
        }
        try
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            cam.targetTexture = null;
            RenderTexture.active = null;
            File.WriteAllBytes(OutDir + "/" + name + ".png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Debug.Log("LAB " + name + " written");
        }
        catch (System.Exception e) { Debug.Log("LAB " + name + " render failed " + e.Message); }
    }

    // A rig does its work in LateUpdate, and an editor script does not get one. Stepping it by hand is what
    // puts the arms in the idle clip and runs the placement, instead of photographing the bind pose.
    static void Pump(HandsRig rig, int frames)
    {
        var lu = typeof(HandsRig).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        var anim = rig.GetComponentInChildren<Animator>();
        for (int i = 0; i < frames; i++)
        {
            if (anim != null) anim.Update(0.033f);
            if (lu != null) { try { lu.Invoke(rig, null); } catch (TargetInvocationException e) { Debug.LogWarning("LAB: LateUpdate threw " + e.InnerException); } }
        }
    }
}
