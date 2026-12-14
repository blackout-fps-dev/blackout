using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// THE VIEWMODEL LAB. One street, one rig, three frames.
//
// The rig in this lab is the one he approved in the test build: the SWAT soldier holding the ready-made
// AK-47 AKM from its own right hand bone, built by FPArmsRig - the same class the test app runs - with its
// test street switched off so the frames are the game's street instead of a wall of primitives.
//
// The viewmodel is drawn by the rig's own camera on its own layer, over the world camera's frame, exactly
// as the game draws it: the world camera renders the street, then the viewmodel camera renders the arms and
// the weapon on top with a depth clear. A frame from either camera alone is not the frame the player sees.
//
// Every frame comes with the numbers: each renderer's drawn size in metres, its distance from the eye and
// whether the camera can see the box, so a picture and a measurement always arrive together.
//
//   xvfb-run -a Unity -batchmode -force-glcore -projectPath <copy> \
//     -executeMethod HandsLab.Run -logFile <log>
public static class HandsLab
{
    // THE FRAME THE PLAYER GETS. The rig composes for the phone's tall aspect - its coverage gate asks for
    // the weapon to fill a share of a 1080x2400 frame height - so a landscape render answers a different
    // question than the one he is asking: at 1280x720 the same rig puts a 0.88 m rifle in a frame twice as
    // wide as it is tall and the weapon reads as a toy. Portrait, the same aspect as his screen.
    const int W = 720, H = 1600;
    static string OutDir { get { return Path.GetDirectoryName(Application.dataPath) + "/Shots/lab"; } }

    // REFERENCE RENDER. The test app's own capture, run unchanged: FPArmsShots builds the assets and the
    // scene, calls the rig's Start itself, and renders the rig's own camera at 1080x2400. Nothing in this
    // lab touches that path; the frames are copied to the folder the workflow uploads so they arrive.
    public static void Run()
    {
        FPArmsShots.Run();
        try
        {
            Directory.CreateDirectory(OutDir);
            if (Directory.Exists("Builds/shots"))
                foreach (var f in Directory.GetFiles("Builds/shots", "*.png"))
                    File.Copy(f, Path.Combine(OutDir, Path.GetFileName(f)), true);
        }
        catch (System.Exception e) { Debug.Log("LAB: could not copy the reference frames: " + e.Message); }
        EditorApplication.Exit(0);
    }

    // THE FRAME THE PLAYER SEES: the world, then the viewmodel on top of it. The viewmodel camera clears
    // depth only, so the arms and the weapon land in the street instead of on a black rectangle.
    static void Composite(Camera world, FPArmsRig fp, string name)
    {
        var vm = fp.ViewmodelCamera;
        LogRig(world, fp, name);
        LogBore(world, fp, name);
        try
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);

            world.targetTexture = rt;
            world.Render();

            vm.targetTexture = rt;
            vm.Render();

            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();

            world.targetTexture = null;
            vm.targetTexture = null;
            RenderTexture.active = null;

            File.WriteAllBytes(OutDir + "/" + name + ".png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Debug.Log("LAB " + name + " written");
        }
        catch (System.Exception e) { Debug.Log("LAB " + name + " render failed " + e.Message); }
    }

    // WHERE THE BORE POINTS, IN DEGREES OFF THE CAMERA'S OWN AXIS. A weapon at the right size pointing the
    // wrong way is still wrong, and this is the number that says which: the grip socket to the muzzle socket
    // is the bore, so the angle between it and the camera's forward is the aim error, and its sign is which
    // side the muzzle has drifted to.
    static void LogBore(Camera cam, FPArmsRig fp, string name)
    {
        var root = fp.Root;
        Transform grip = null, muzzle = null, weapon = null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Socket_Grip") grip = t;
            else if (t.name == "Socket_Muzzle") muzzle = t;
            else if (t.name == "FP_Weapon") weapon = t;
        }
        if (grip == null || muzzle == null)
        {
            Debug.Log("LAB " + name + " bore: no sockets found (grip " + (grip != null) + ", muzzle " + (muzzle != null) + ")");
            return;
        }
        // THE SIGHT LINE, WHICH IS WHAT THE EYE ACTUALLY LOOKS DOWN. The rig aims by putting the rear
        // notch and the front post on the camera axis, and those two points are constants in the weapon's
        // own space - not the same axis as the artist's grip and muzzle sockets. So both are measured: the
        // sight line is the aim, and the socket bore is where the barrel points, and a weapon can have one
        // on the axis and the other off it.
        Vector3 rear = weapon != null ? weapon.TransformPoint(new Vector3(0f, 0.107f, -0.029f)) : Vector3.zero;
        Vector3 front = weapon != null ? weapon.TransformPoint(new Vector3(0f, 0.117f, -0.372f)) : Vector3.zero;
        if (weapon != null)
        {
            Vector3 sight = (front - rear).normalized;
            Debug.Log("LAB " + name + " sightline rear->post " + sight.ToString("F3")
                      + " off camera axis " + Vector3.Angle(sight, cam.transform.forward).ToString("F2") + " deg"
                      + " (camera space " + cam.transform.InverseTransformDirection(sight).ToString("F3") + ")");
        }
        Vector3 bore = (muzzle.position - grip.position).normalized;
        float off = Vector3.Angle(bore, cam.transform.forward);
        Vector3 local = cam.transform.InverseTransformDirection(bore);
        Debug.Log("LAB " + name + " bore grip->muzzle " + bore.ToString("F3")
                  + " off camera axis " + off.ToString("F2") + " deg"
                  + " (camera space " + local.ToString("F3") + ")"
                  + ", weapon " + (weapon != null ? "found" : "MISSING")
                  + ", length " + (muzzle.position - grip.position).magnitude.ToString("F3") + " m");
    }

    // The numbers that say what is in the frame, measured on the rig's own renderers in the world frame.
    static void LogRig(Camera cam, FPArmsRig fp, string name)
    {
        var root = fp.Root;
        var planes = GeometryUtility.CalculateFrustumPlanes(cam);
        Debug.Log("LAB " + name + " worldFov=" + cam.fieldOfView.ToString("F1")
                  + " vmFov=" + (fp.ViewmodelCamera != null ? fp.ViewmodelCamera.fieldOfView.ToString("F1") : "-")
                  + " cam=" + cam.transform.position.ToString("F2"));
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            var b = r.bounds;
            if (b.size.sqrMagnitude < 1e-9f) continue;
            Debug.Log("LAB " + name + " " + r.name + " on=" + r.enabled + " live=" + r.gameObject.activeInHierarchy
                      + " size=" + b.size.ToString("F3")
                      + " dist=" + Vector3.Distance(cam.transform.position, b.center).ToString("F3")
                      + " inView=" + GeometryUtility.TestPlanesAABB(planes, b));
        }
    }
}
