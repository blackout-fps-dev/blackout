using System.IO;
using UnityEditor;
using UnityEngine;

// THE ACR LAB. The pair in our street, drawn the way the game draws it: the world camera first, then the
// viewmodel camera over it with the depth cleared.
//
// Two frames, idle and aimed, both at the phone's own aspect. The aimed one is the question: the pair has
// no aim clip, so the aimed pose is made in code from the scope's own measured centre, and a picture is the
// only honest way to say whether that worked.
public static class AcrLab
{
    const int W = 720, H = 1600;
    static string OutDir { get { return Path.GetDirectoryName(Application.dataPath) + "/Shots/lab"; } }

    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        try
        {
            var street = StreetMap.Build();
            if (street == null) { Debug.Log("ACRLAB FAILED: no street"); EditorApplication.Exit(1); return; }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.34f, 0.36f, 0.42f);
            RenderSettings.fog = false;
            var sunGo = new GameObject("LabSun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.15f;
            sun.color = new Color(0.86f, 0.89f, 1f);
            sunGo.transform.rotation = Quaternion.Euler(32f, 145f, 0f);

            var camGo = new GameObject("LabCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.12f, 0.15f);
            cam.fieldOfView = 65f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 260f;
            cam.cullingMask &= ~(1 << AcrViewmodel.VMLayer);

            var start = StreetMap.PlayerStart;
            cam.transform.position = new Vector3(start.x, 1.62f, start.z);
            cam.transform.rotation = Quaternion.Euler(0f, StreetMap.PlayerYaw, 0f);

            // THE EIGHT CLIPS ARE SUB-ASSETS OF THE .glb and the imported prefab holds none of them, so they
            // are pulled out of the asset and handed over before the viewmodel builds - the Idle clip changes
            // the model's size, so it has to be playing before anything is measured.
            {
                var all0 = AssetDatabase.LoadAllAssetsAtPath("Assets/Resources/ViewmodelTest/acr.glb");
                var list0 = new System.Collections.Generic.List<AnimationClip>();
                foreach (var o in all0)
                {
                    var c = o as AnimationClip;
                    if (c != null) list0.Add(c);
                }
                Debug.Log("ACRLAB clips found in the asset: " + list0.Count);
                AcrViewmodel.PendingClips = list0.ToArray();
            }
            // THE RUNTIME PATH IS THE ONE THAT MATTERS. The editor loads the clips off AssetDatabase; the
            // game loads them off Resources, and if that comes back empty the ACR silently falls back to the
            // old rig and the build ships without it. This is the same call the game makes, so the count here
            // is the count the phone gets.
            {
                var res = AcrViewmodel.LoadClipsFromResources();
                Debug.Log("ACRLAB resources clips: " + (res == null ? "NONE" : res.Length.ToString()));
                if (res == null || res.Length == 0)
                {
                    Debug.Log("ACRLAB FAILED: the game's own Resources path finds no clips");
                    EditorApplication.Exit(1);
                    return;
                }
            }
            var vm = camGo.AddComponent<AcrViewmodel>();
            if (!vm.BuildNow(cam.transform))
            {
                Debug.Log("ACRLAB FAILED: " + vm.Failure);
                EditorApplication.Exit(1);
                return;
            }
            // THE EIGHT CLIPS ARE SUB-ASSETS OF THE .glb. The prefab arrives with an empty Animation
            // component, so they are pulled out of the asset here and handed to the viewmodel by name.
            var all = AssetDatabase.LoadAllAssetsAtPath("Assets/Resources/ViewmodelTest/acr.glb");
            var clips = new System.Collections.Generic.List<AnimationClip>();
            foreach (var o in all)
            {
                var c = o as AnimationClip;
                if (c != null) clips.Add(c);
            }
            Debug.Log("ACRLAB clips found in the asset: " + clips.Count);
            vm.AssignClips(clips.ToArray());
            Debug.Log("ACRLAB clips: " + vm.ClipList());

            bool idle = vm.PlayClip("Idle");
            Debug.Log("ACRLAB idle clip playing: " + idle);
            vm.SetAim01(0f);
            vm.ApplyPose();
            vm.SampleAt(0.40f);
            vm.Recalibrate();
            Measure(cam, vm, "acr_idle");
            Composite(cam, vm, "acr_idle");

            vm.SetAim01(1f);
            vm.ApplyPose();
            vm.SampleAt(0.40f);
            vm.Recalibrate();
            Measure(cam, vm, "acr_ads");
            Composite(cam, vm, "acr_ads");

            // ---- THE FEEL SEQUENCE. Six frames of the motion the user asked for: the aim breathing, one
            // shot, a five-round burst, walking, and the lag on a fast turn. Same camera, same street, so the
            // frames can be read against the idle and aimed ones.
            vm.SetAim01(1f);
            vm.SetMovement(0f, false);
            for (int i = 0; i < 6; i++) vm.FeelTick(0.05f);          // settle the breath into its cycle
            vm.FeelTick(0.35f); vm.ApplyPose(); vm.SampleAt(0.40f);
            Measure(cam, vm, "feel_breath_in"); Composite(cam, vm, "feel_breath_in");
            vm.FeelTick(1.1f); vm.ApplyPose(); vm.SampleAt(0.40f);
            Measure(cam, vm, "feel_breath_out"); Composite(cam, vm, "feel_breath_out");

            vm.AddKick(1f); vm.FeelTick(0.02f); vm.ApplyPose(); vm.SampleAt(0.40f);
            Measure(cam, vm, "feel_shot"); Composite(cam, vm, "feel_shot");

            for (int i = 0; i < 5; i++) { vm.AddKick(1f); vm.FeelTick(0.09f); }
            vm.ApplyPose(); vm.SampleAt(0.40f);
            Measure(cam, vm, "feel_burst"); Composite(cam, vm, "feel_burst");

            vm.SetMovement(1f, false);
            for (int i = 0; i < 4; i++) vm.FeelTick(0.07f);
            vm.ApplyPose(); vm.SampleAt(0.40f);
            Measure(cam, vm, "feel_walk"); Composite(cam, vm, "feel_walk");

            vm.SetMovement(0f, false);
            for (int i = 0; i < 3; i++) vm.FeelTick(0.05f);
            vm.ApplyPose(); vm.SampleAt(0.40f);
            Measure(cam, vm, "feel_turn"); Composite(cam, vm, "feel_turn");

            Portrait(vm, "acr_pose");

            Debug.Log("ACRLAB DONE");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e)
        {
            Debug.Log("ACRLAB THREW: " + e);
            EditorApplication.Exit(1);
        }
    }

    static void Composite(Camera world, AcrViewmodel vm, string name)
    {
        try
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            world.targetTexture = rt;
            world.Render();
            var v = vm.VmCamera;
            if (v != null)
            {
                v.targetTexture = rt;
                v.Render();
                v.targetTexture = null;
            }
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            world.targetTexture = null;
            File.WriteAllBytes(OutDir + "/" + name + ".png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
            Debug.Log("ACRLAB " + name + " written");
        }
        catch (System.Exception e) { Debug.Log("ACRLAB " + name + " render failed: " + e.Message); }
    }

    static void Measure(Camera cam, AcrViewmodel vm, string name)
    {
        var v = vm.VmCamera != null ? vm.VmCamera : cam;
        var planes = GeometryUtility.CalculateFrustumPlanes(v);
        Debug.Log("ACRLAB " + name + " vmFov=" + v.fieldOfView.ToString("F1")
                  + " root pos " + vm.Root.localPosition.ToString("F3"));
        foreach (var r in vm.Root.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || !r.enabled) continue;
            var b = r.bounds;
            if (b.size.sqrMagnitude < 1e-9f) continue;
            float d = Vector3.Distance(v.transform.position, b.center);
            float frac = b.size.y / (2f * Mathf.Max(0.01f, d) * Mathf.Tan(v.fieldOfView * 0.5f * Mathf.Deg2Rad));
            Debug.Log("ACRLAB " + name + " " + r.name + " size=" + b.size.ToString("F3")
                      + " dist=" + d.ToString("F3") + " inView=" + GeometryUtility.TestPlanesAABB(planes, b)
                      + " heightFrac=" + (frac * 100f).ToString("F1") + "%");
        }
    }

    static void Portrait(AcrViewmodel vm, string name)
    {
        Bounds b = new Bounds();
        bool any = false;
        foreach (var r in vm.Root.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || !r.enabled) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (!any) { Debug.Log("ACRLAB " + name + " skipped: nothing drawn"); return; }
        var go = new GameObject("PortraitCam");
        var c = go.AddComponent<Camera>();
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0.10f, 0.12f, 0.15f);
        c.fieldOfView = 35f;
        c.nearClipPlane = 0.01f;
        c.farClipPlane = 50f;
        c.cullingMask = 1 << AcrViewmodel.VMLayer;
        Vector3 dir = (vm.Root.right * 0.9f - vm.Root.forward * 0.9f + Vector3.up * 0.2f).normalized;
        c.transform.position = b.center + dir * Mathf.Max(0.9f, b.size.magnitude * 1.2f);
        c.transform.rotation = Quaternion.LookRotation((b.center - c.transform.position).normalized, Vector3.up);
        var rt = new RenderTexture(640, 640, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(640, 640, TextureFormat.RGB24, false);
        c.targetTexture = rt;
        c.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, 640, 640), 0, 0);
        tex.Apply();
        c.targetTexture = null;
        RenderTexture.active = null;
        File.WriteAllBytes(OutDir + "/" + name + ".png", tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);
        Debug.Log("ACRLAB " + name + " written, bounds centre " + b.center.ToString("F3") + " size " + b.size.ToString("F3"));
    }
}
