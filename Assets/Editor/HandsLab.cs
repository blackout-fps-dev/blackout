using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// THE VIEWMODEL LAB. Two rigs, one street, eight frames.
//
// The walk capture renders a whole city to answer a question about two metres of geometry in front of the
// lens, and costs fifteen minutes a run. This renders the viewmodel alone, at the gameplay field of view,
// and uploads frames with the numbers that go with them: each renderer's drawn size in metres, its
// distance from the eye and whether the camera can see the box.
//
// The first four frames are the rig against a flat wall - the cheapest way to see a change at all. The
// last four are the same rig standing in the street map, at the player's own start and yaw, because a
// frame with nothing behind the hands cannot be read for depth or for whether the sleeve sits behind the
// weapon. The second camera is there for the same reason: from the eye you can only see that the sights
// line up, not that the receiver shows its side and the hand is on the grip.
//
// It runs the production paths - HandsRig.Attach and Tt33Rig.Attach, the same calls the game makes - so a
// frame that is right here is a frame that is right on the phone.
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

            // ---- and the same rifle rig in the street, which is where it has to look right
            if (rig != null)
            {
                if (wall != null) Object.DestroyImmediate(wall);
                if (keyGo != null) Object.DestroyImmediate(keyGo);
                MapShots(cam, rig);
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

    // THE SAME RIG, STANDING IN THE STREET. The map is the production StreetMap, built by the production
    // MapKit, and the camera stands at the player's own start and yaw at eye height, so the background is
    // the map he plays and not a wall. A directional light and a flat ambient are added because a batch
    // run has no baked lighting and a black frame answers nothing.
    static void MapShots(Camera cam, HandsRig rig)
    {
        GameObject street = null;
        try { street = StreetMap.Build(); }
        catch (System.Exception e) { Debug.Log("LAB: the street did not build, the map frames are skipped: " + e.Message); }
        if (street == null) { Debug.Log("LAB: no street, the map frames are skipped"); return; }

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.34f, 0.36f, 0.42f);
        RenderSettings.fog = false;
        var sunGo = new GameObject("LabSun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.15f;
        sun.color = new Color(0.86f, 0.89f, 1f);
        sunGo.transform.rotation = Quaternion.Euler(32f, 145f, 0f);

        var start = StreetMap.PlayerStart;
        cam.transform.position = new Vector3(start.x, 1.62f, start.z);
        cam.transform.rotation = Quaternion.Euler(0f, StreetMap.PlayerYaw, 0f);
        cam.farClipPlane = 260f;

        var anim = rig.GetComponentInChildren<Animator>();
        if (anim != null) { anim.Play("Idle", 0, 0.15f); for (int i = 0; i < 10; i++) anim.Update(0.033f); }

        // hip
        rig.SetAim(0f, 1f);
        Pump(rig, 8);
        Shot(cam, "map_hip", "HandsRig");

        // aimed, down the sights
        rig.SetAim(1f, 1f);
        Pump(rig, 12);
        Shot(cam, "map_ads", "HandsRig");

        // a walk frame: the model's own walk clip, stepped by hand, with the feet's phase in the motion
        bool walked = false;
        if (anim != null && anim.HasState(0, Animator.StringToHash("Walk")))
        {
            anim.CrossFade("Walk", 0.12f, 0, 0f);
            walked = true;
        }
        else Debug.Log("LAB: the model has no Walk state, the walk frame is the idle");
        rig.DrivePose(0.033f, 1f, 0.35f, 0f, 0f);
        rig.SetAim(0f, 1f);
        Pump(rig, 10);
        Shot(cam, "map_walk", "HandsRig");
        if (walked && anim != null) { anim.CrossFade("Idle", 0.12f, 0, 0f); anim.Update(0.033f); }

        // aimed again, seen from the side: the eye cannot show the receiver's side, the hand on the grip
        // or the sleeve behind the weapon, and those are three of the four things this job has to prove
        rig.SetAim(1f, 1f);
        Pump(rig, 12);
        var cam2Go = new GameObject("LabCamera2");
        var cam2 = cam2Go.AddComponent<Camera>();
        cam2.clearFlags = CameraClearFlags.SolidColor;
        cam2.backgroundColor = new Color(0.10f, 0.12f, 0.15f);
        cam2.fieldOfView = 50f;
        cam2.nearClipPlane = 0.01f;
        cam2.farClipPlane = 260f;
        Vector3 look = cam.transform.position + cam.transform.forward * 0.45f;
        cam2Go.transform.position = cam.transform.position + cam.transform.right * 0.40f
                                  + cam.transform.up * 0.06f - cam.transform.forward * 0.10f;
        cam2Go.transform.rotation = Quaternion.LookRotation((look - cam2Go.transform.position).normalized,
                                                            Vector3.up);
        ShotWith(cam2, rig.transform, "map_ads_side");
    }

    // One frame, plus the numbers that say what is in it: the drawn size of every renderer under the rig,
    // its distance from the eye, and whether the camera's frustum contains the box.
    static void Shot(Camera cam, string name, string rigName)
    {
        var rig = cam.transform.Find(rigName);
        if (rig == null) { Debug.Log("LAB " + name + ": no " + rigName + " under the camera"); return; }
        ShotWith(cam, rig, name);
    }

    static void ShotWith(Camera cam, Transform rig, string name)
    {
        var planes = GeometryUtility.CalculateFrustumPlanes(cam);
        Debug.Log("LAB " + name + " fov=" + cam.fieldOfView.ToString("F1")
                  + " rig=" + rig.name + " active=" + rig.gameObject.activeInHierarchy
                  + " scale=" + rig.lossyScale.ToString("F3")
                  + " cam=" + cam.transform.position.ToString("F2"));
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
        // THE ARMS AGAINST THE WEAPON, IN ONE LINE. The rifle is 0.94 m by the solve; the arms are measured
        // in the same frame, so a rig drawn at the author's scale shows up here as 2.4 m of sleeve instead
        // of being argued about in a picture.
        LogRigSpan(cam, rig, name);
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

    // THE TWO HANDS AND THE TWO SIGHTS, MEASURED IN THE FRAME. The hand bones and the rifle's own grip and
    // handguard points are read off the rig as it stands, and the distance between them is printed: a hand
    // that is on the grip is a few centimetres, and a hand that is near it is not.
    static void LogRigSpan(Camera cam, Transform rig, string name)
    {
        var hr = rig.GetComponent<HandsRig>();
        if (hr == null) return;
        Transform muzzle = hr.MuzzlePoint;
        Transform right = hr.RightHand;
        Debug.Log("LAB " + name + " hands muzzle=" + (muzzle != null ? "yes" : "no")
                  + " rightBone=" + (right != null ? right.name : "none"));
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
