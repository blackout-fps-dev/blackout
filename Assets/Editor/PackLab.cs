using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// THE PACK LAB. The Low Poly Shooter Pack's own first-person pair, in our street, rendered through the
// pack's own camera and its own animators. Nothing of our rig is in these frames.
//
// The pack ships as arms plus weapon as one hierarchy with its own Animator controllers, so the question
// this lab answers is not "does our solve fit their mesh" - it is "what does their authored pair look like
// in our street, idle and aimed", with the numbers next to the pictures.
//
// The pack is not in the repo. The workflow drops it into Assets/ThirdParty/LPSP (gitignored) before the
// editor starts, so a checkout without that folder has no prefab and this says so instead of rendering
// our rig and calling it theirs.
public static class PackLab
{
    const int W = 720, H = 1600;
    // the pack is unpacked here by the workflow, out of git, and loaded by the same Resources path the game
    // uses - so this lab and the phone build read the same asset through the same door
    const string PackFolder = "Assets/Resources/LPSP";
    const string PrefabPath = "Resources/" + PackViewmodel.ResourcePath;
    static string OutDir { get { return Path.GetDirectoryName(Application.dataPath) + "/Shots/lab"; } }

    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        try
        {
            var street = StreetMap.Build();
            if (street == null) { Debug.Log("PACK FAILED: the street did not build"); EditorApplication.Exit(1); return; }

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
            Vector3 eye = new Vector3(start.x, 1.62f, start.z);
            Quaternion eyeRot = Quaternion.Euler(0f, StreetMap.PlayerYaw, 0f);

            // THE FIRST IMPORT OF A FOLDER THAT ARRIVED BEFORE THE EDITOR STARTED IS NOT FINISHED WHEN
            // -executeMethod RUNS. The first pack run proved it: the log shows the prefab's own import
            // starting, and the load a moment later came back null, so the frame was never drawn. The folder
            // is imported synchronously first and the load is retried until the asset is really there, the
            // same way BlackoutHandsSetup handles its own cold-library case.
            var prefab = LoadPackPrefab();
            if (prefab == null)
            {
                Debug.Log("PACK FAILED: no prefab at Resources/" + PackViewmodel.ResourcePath
                          + " - folder on disk " + Directory.Exists(PackFolder));
                EditorApplication.Exit(1);
                return;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;

            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                Debug.Log("PACK TREE: " + TPath(t) + " active=" + t.gameObject.activeSelf + " comps=" + Comps(t.gameObject));

            var cams = new List<Camera>(go.GetComponentsInChildren<Camera>(true));
            if (cams.Count == 0) { Debug.Log("PACK FAILED: the prefab carries no camera"); EditorApplication.Exit(1); return; }
            cams.Sort(delegate (Camera a, Camera b) { return a.depth.CompareTo(b.depth); });
            foreach (var c in cams)
                Debug.Log("PACK CAM: " + TPath(c.transform) + " fov=" + c.fieldOfView.ToString("F1")
                          + " depth=" + c.depth.ToString("F2") + " mask=" + c.cullingMask
                          + " clear=" + c.clearFlags + " enabled=" + c.enabled);

            // THE EYE GOES TO THE PACK'S CAMERA, not the other way round. Their aim pose is authored so that
            // the sights line up with this camera's axis, so any camera of ours standing in for it would
            // have to be put exactly where it is - which is the same thing as using theirs.
            var main = cams[0];
            // THE BODY FACES THE STREET; THE HEAD BONE CARRIES THE CAMERA. Rotating the whole hierarchy until
            // the pack's camera matches the eye also rotates the body by whatever the head bone is doing, so
            // the arms swing away from the camera by that angle - which is why the last two frames had the
            // hands at the bottom right and the rifle out of frame while every layer said the right clip was
            // playing. The root gets the street's yaw, and only the position is matched to the eye.
            go.transform.rotation = Quaternion.Euler(0f, StreetMap.PlayerYaw, 0f);
            go.transform.position = Vector3.zero;
            go.transform.position += eye - main.transform.position;
            Debug.Log("PACK ALIGN: camera at " + main.transform.position.ToString("F3")
                      + " rot " + main.transform.rotation.eulerAngles.ToString("F1")
                      + " wanted " + eye.ToString("F3") + " / " + eyeRot.eulerAngles.ToString("F1"));

            var anims = go.GetComponentsInChildren<Animator>(true);
            Debug.Log("PACK ANIMS: " + anims.Length);
            foreach (var a in anims)
            {
                a.enabled = true;
                a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                a.applyRootMotion = false;
                a.Rebind();
                a.Update(0f);
                Debug.Log("PACK ANIM on " + TPath(a.transform) + " controller " + (a.runtimeAnimatorController != null
                    ? a.runtimeAnimatorController.name : "NONE") + " layers " + a.layerCount + " params "
                    + ParamList(a));
            }

            // THE ACTION LAYER IS SILENCED, AND THAT IS THE WHOLE FIX FOR THE FIRST TWO FRAMES. The pack's
            // demo script clears the Holster layer after the draw animation finishes; nothing here clears it,
            // so layer 4 sat on A_FP_PCH_AR_01_Unholster at weight 1.00 and both frames were the weapon still
            // at the hip. A viewmodel that is always drawn does not need a draw animation.
            SilenceActionLayers(anims);

            SetPose(anims, false);
            Step(anims, 2.5f);
            LogLayers(anims, "idle");
            LogEye(cams, go, "idle");
            Shoot(cams, go, "pack_idle");

            SetPose(anims, true);
            Step(anims, 3.0f);
            LogLayers(anims, "aim");
            LogEye(cams, go, "aim");
            Shoot(cams, go, "pack_ads");

            // WHAT THE POSE ACTUALLY IS, FROM OUTSIDE THE HEAD. Every frame so far has been drawn through the
            // pack's own head camera, and a camera inside the head cannot tell a body posed wrong from a camera
            // aimed wrong. This portrait stands outside and looks at the whole posed hierarchy, and the hand
            // positions are printed in the camera's own space so the picture and the numbers agree.
            {
                var handL = FindBone(go, "hand_l");
                var handR = FindBone(go, "hand_r");
                var main = cams[0];
                Debug.Log("PACK HANDS in camera space: left "
                          + (handL != null ? main.transform.InverseTransformPoint(handL.position).ToString("F3") : "none")
                          + ", right "
                          + (handR != null ? main.transform.InverseTransformPoint(handR.position).ToString("F3") : "none"));
                Portrait(go, "pack_pose");
            }

            Debug.Log("PACK DONE");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e)
        {
            Debug.Log("PACK THREW: " + e);
            EditorApplication.Exit(1);
        }
    }

    static GameObject LoadPackPrefab()
    {
        try
        {
            AssetDatabase.ImportAsset(PackFolder,
                ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }
        catch (System.Exception e) { Debug.Log("PACK import of the folder: " + e.Message); }

        GameObject pf = PackViewmodel.LoadPrefab();
        for (int attempt = 1; pf == null && attempt <= 6; attempt++)
        {
            Debug.Log("PACK: prefab load attempt " + attempt + " came back empty, importing again");
            try
            {
                AssetDatabase.ImportAsset(PackFolder, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceSynchronousImport);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                AssetDatabase.SaveAssets();
            }
            catch (System.Exception e) { Debug.Log("PACK import of the folder: " + e.Message); }
            pf = PackViewmodel.LoadPrefab();
        }
        Debug.Log("PACK prefab " + (pf != null ? "loaded " + pf.name : "STILL NULL"));
        return pf;
    }

    // Every layer above Locomotion whose name says Holster or Action is switched off: those are one-shot
    // states the demo's own script drives, and left alone they hold the first frame of the draw forever.
    static void SilenceActionLayers(Animator[] anims)
    {
        foreach (var a in anims)
        {
            if (a.runtimeAnimatorController == null) continue;
            for (int l = 0; l < a.layerCount; l++)
            {
                string n = a.GetLayerName(l).ToLowerInvariant();
                if (n.Contains("holster") || n.Contains("action"))
                {
                    a.SetLayerWeight(l, 0f);
                    Debug.Log("PACK layer " + l + " '" + a.GetLayerName(l) + "' silenced");
                }
            }
        }
    }

    static void LogEye(List<Camera> cams, GameObject go, string tag)
    {
        var main = cams[0];
        Debug.Log("PACK " + tag + " pack camera at " + main.transform.position.ToString("F3")
                  + " rot " + main.transform.rotation.eulerAngles.ToString("F1"));
    }

    static void SetPose(Animator[] anims, bool aim)
    {
        foreach (var a in anims)
        {
            if (a.runtimeAnimatorController == null) continue;
            Try(a, delegate { a.SetBool("Aim", aim); });
            Try(a, delegate { a.SetFloat("Aiming", aim ? 1f : 0f); });
            Try(a, delegate { a.SetBool("Running", false); });
            Try(a, delegate { a.SetFloat("Movement", 0f); });
            Try(a, delegate { a.SetBool("Holstered", false); });
        }
    }

    static void Try(Animator a, System.Action f) { try { f(); } catch (System.Exception) { } }

    static void Step(Animator[] anims, float seconds)
    {
        int n = Mathf.CeilToInt(seconds * 60f);
        for (int i = 0; i < n; i++)
            foreach (var a in anims)
                if (a.runtimeAnimatorController != null) a.Update(1f / 60f);
    }

    static string ParamList(Animator a)
    {
        var sb = new System.Text.StringBuilder();
        try
        {
            foreach (var p in a.parameters)
                sb.Append(p.name.Replace(" ", "_")).Append(':').Append(p.type).Append(' ');
        }
        catch (System.Exception) { }
        return sb.ToString();
    }

    static void LogLayers(Animator[] anims, string tag)
    {
        foreach (var a in anims)
        {
            if (a.runtimeAnimatorController == null) continue;
            for (int l = 0; l < a.layerCount; l++)
            {
                var ci = a.GetCurrentAnimatorClipInfo(l);
                var sb = new System.Text.StringBuilder();
                foreach (var c in ci)
                    if (c.clip != null) sb.Append(c.clip.name).Append('(').Append(c.weight.ToString("F2")).Append(") ");
                Debug.Log("PACK " + tag + " " + TPath(a.transform) + " layer " + l
                          + " '" + a.GetLayerName(l) + "' weight=" + a.GetLayerWeight(l).ToString("F2")
                          + " clips=" + sb);
            }
        }
    }

    static void Shoot(List<Camera> cams, GameObject go, string name)
    {
        try
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            foreach (var c in cams)
            {
                if (!c.enabled) continue;
                c.targetTexture = rt;
                c.Render();
                c.targetTexture = null;
            }
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(OutDir + "/" + name + ".png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
            Debug.Log("PACK " + name + " written");
        }
        catch (System.Exception e) { Debug.Log("PACK " + name + " render failed: " + e.Message); }

        // WHAT IS IN THE FRAME, measured on the pack's own renderers from the pack's own camera.
        var main = cams[0];
        var planes = GeometryUtility.CalculateFrustumPlanes(main);
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || !r.enabled) continue;
            var b = r.bounds;
            if (b.size.sqrMagnitude < 1e-9f) continue;
            float d = Vector3.Distance(main.transform.position, b.center);
            float frac = b.size.y / (2f * Mathf.Max(0.01f, d) * Mathf.Tan(main.fieldOfView * 0.5f * Mathf.Deg2Rad));
            Debug.Log("PACK " + name + " " + r.name + " size=" + b.size.ToString("F3")
                      + " dist=" + d.ToString("F3") + " inView=" + GeometryUtility.TestPlanesAABB(planes, b)
                      + " heightFrac=" + (frac * 100f).ToString("F1") + "%");
        }
    }

    static Transform FindBone(GameObject go, string name)
    {
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    // THE WHOLE POSED HIERARCHY, FROM OUTSIDE, so the pose can be judged without the head camera in the way.
    static void Portrait(GameObject go, string name)
    {
        Bounds b = new Bounds();
        bool any = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || !r.enabled) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (!any) { Debug.Log("PACK " + name + " skipped: nothing drawn"); return; }
        var camGo = new GameObject("PackPortrait");
        var c = camGo.AddComponent<Camera>();
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0.10f, 0.12f, 0.15f);
        c.fieldOfView = 40f;
        c.nearClipPlane = 0.01f;
        c.farClipPlane = 50f;
        c.cullingMask = ~0;
        Vector3 dir = (go.transform.right * 0.9f - go.transform.forward * 0.9f + Vector3.up * 0.25f).normalized;
        c.transform.position = b.center + dir * 1.8f;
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
        Object.DestroyImmediate(camGo);
        Debug.Log("PACK " + name + " written, bounds centre " + b.center.ToString("F3") + " size " + b.size.ToString("F3"));
    }

    static string TPath(Transform t)
    {
        var s = t.name;
        while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }

    static string Comps(GameObject g)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var c in g.GetComponents<Component>())
            sb.Append(c == null ? "MISSING" : c.GetType().Name).Append(' ');
        return sb.ToString();
    }
}
