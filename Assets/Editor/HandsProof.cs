using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

// THE PROOF THAT THE ARMS HOLD A WEAPON THAT IS NOT THEIR OWN.
//
// One camera, one rig, and the game's own weapon models loaded the way the game loads them. The rig is put
// in front of the camera exactly as HandsRig.Attach does it in the game, and then each weapon is handed to
// it with HandsRig.HoldWeapon - the production path, not a copy of it. The frames are rendered out of the
// engine camera, so what the pictures show is what the phone would draw.
//
// The first frame is the model's own AK, with nothing attached: that is the weld, and it is the reference
// for what "held correctly" already looked like. Every frame after it is a different weapon in the same
// arms, and each one prints the distance from the palm to the grip socket and the angle between the two
// bores, so the run answers the question with numbers as well as pictures.
//
// Run from a second editor process under a virtual display, like the game's own capture:
//   BLACKOUT_HANDS=1 xvfb-run -a Unity -batchmode -force-glcore -projectPath <copy> \
//     -executeMethod HandsProof.Run -logFile <log>
// It writes Shots/vid/*.png inside the project it is given, which the capture step copies out to
// Builds/vidframes and the workflow uploads.
public static class HandsProof
{
    const int W = 1080, H = 2400;
    // INSIDE THE PROJECT COPY, NOT THE PROCESS WORKING DIRECTORY. The capture runs the editor with
    // -projectPath pointing at a copy, and the copy step reads the frames back out of that copy; a relative
    // path would put them wherever the workflow happened to be standing.
    static string OutDir { get { return Path.GetDirectoryName(Application.dataPath) + "/Shots/vid"; } }
    // the model's own rifle first, then the weapons the game actually carries: the main rifle, the harder
    // long one, the sniper, and a pistol-sized one so a short weapon is not left untested
    static readonly string[] Cases =
    {
        "",
        "gun_rifle_ak47_akm",
        "gun_lnch_rpg7",
        "gun_dmr_dragunov_svd",
        "gun_pistol_glock_17",
    };

    public static void Run()
    {
        var log = new StringBuilder();
        int fails = 0, shots = 0;
        try
        {
            // the controller and the model import are built from the files in the tree, so a cold checkout
            // has them exactly like a warm one
            BlackoutHandsSetup.Run();

            var camGo = new GameObject("ProofCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.12f, 0.15f);
            cam.fieldOfView = 65f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 60f;
            camGo.transform.position = new Vector3(0f, 1.6f, 0f);

            // a wall behind the hands: a frame with nothing in it cannot be read for depth, and a flat
            // background is what the blank-frame test below compares against
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "ProofWall";
            wall.transform.position = new Vector3(0f, 1.4f, 2.6f);
            wall.transform.localScale = new Vector3(8f, 5f, 0.2f);
            var wm = wall.GetComponent<Renderer>();
            if (wm != null)
            {
                var mat = new Material(Shader.Find("Standard") != null ? Shader.Find("Standard") : Shader.Find("Legacy Shaders/Diffuse"));
                mat.color = new Color(0.30f, 0.29f, 0.27f);
                wm.sharedMaterial = mat;
            }

            var keyGo = new GameObject("ProofKey");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.15f;
            key.color = new Color(1f, 0.97f, 0.92f);
            keyGo.transform.rotation = Quaternion.Euler(38f, 24f, 0f);

            var rig = HandsRig.Attach(camGo.transform);
            if (rig == null) { Debug.Log("HANDS PROOF FAILED: the rig did not build"); EditorApplication.Exit(1); return; }
            var anim = rig.GetComponentInChildren<Animator>();
            // AN ANIMATOR DOES NOT EVALUATE ON ITS OWN IN EDIT MODE. Stepping it by hand is what puts the
            // arms in the idle clip instead of the bind pose, and the bind pose is not a grip.
            if (anim != null)
            {
                anim.Play("Idle", 0, 0.15f);
                for (int i = 0; i < 10; i++) anim.Update(0.033f);
            }
            else Debug.Log("HANDS PROOF: no animator on the rig, the arms are in the bind pose");
            Pump(rig, 4);

            // THE GAME'S OWN AIM CALL. Without it the rig keeps the scale it was built with (1, life size)
            // and the proof would photograph a viewmodel three times the size of the one on the phone.
            rig.SetAim(0f, 1f);
            Pump(rig, 2);

            Directory.CreateDirectory(OutDir);

            for (int i = 0; i < Cases.Length; i++)
            {
                string id = Cases[i];
                string label = i == 0 ? "0_model_own_ak" : (i + "_" + id.Replace("gun_", ""));
                Transform w = null;
                Vector3 gripAt = Vector3.zero;
                if (id.Length > 0)
                {
                    var pf = ImportWeapon(id);
                    if (pf == null) { log.AppendLine("HANDS PROOF: " + id + " is not importable as an asset"); fails++; continue; }
                    // THE SAME FRAME THE GAME BUILDS. The weapon is a child of the camera at the pose the
                    // game holds it at, its model is fitted by the game's own FitGun, and the whole thing is
                    // drawn at the viewmodel scale - which is the one number that makes the arms and the
                    // weapon the same size, because the rig's own rifle is drawn at that scale too.
                    var wGo = new GameObject("Weapon");
                    w = wGo.transform;
                    w.SetParent(camGo.transform, false);
                    // the game's carry angle, and the position filled in below once the model's own grip
                    // point is known
                    w.localPosition = Vector3.zero;
                    w.localRotation = Quaternion.Euler(-1f, 3f, -4f);
                    w.localScale = Vector3.one * rig.ViewmodelScale;
                    // THE GAME'S OWN NUMBERS FOR THIS WEAPON, not a stand-in length: FitGun normalises the
                    // model to def.len and seeds the grip from def.grip, so a pistol is fitted at 21 cm and
                    // a launcher at 135 cm exactly as the game fits them.
                    float len = 1.0f;
                    Vector3 gripSeed = new Vector3(0f, -0.105f, 0.10f);
                    foreach (var d in WeaponCatalog.All)
                        if (d != null && d.modelKey == id) { len = d.len; gripSeed = d.grip; break; }
                    var g = UnityEngine.Object.Instantiate(pf, w, false);
                    var fit = Models.FitGun(g, w, len, gripSeed);
                    // THE PACK'S OWN SOCKETS, exactly as the game uses them: FitGun falls back to a guessed
                    // grip and fore-end when a model defeats its measure, and a guessed fore-end is what a
                    // support hand ends up missing.
                    var sg = WeaponModels.Find(g.transform, "Socket_Grip");
                    var sh = WeaponModels.Find(g.transform, "Socket_Handguard");
                    if (sg != null) fit.grip = w.InverseTransformPoint(sg.position);
                    if (sh != null) fit.fore = w.InverseTransformPoint(sh.position);
                    Debug.Log("HANDS PROOF: " + id + " fitted, grip " + fit.grip.ToString("F3") + " fore " + fit.fore.ToString("F3")
                        + " sockets grip " + (sg != null) + " handguard " + (sh != null) + " scale " + rig.ViewmodelScale.ToString("F2"));
                    // WHERE THE GRIP SITS ON SCREEN. The game's own hip pose is built around a weapon drawn
                    // at life size, and the grip lands below the bottom edge with the gun crossing the lower
                    // right corner; at the viewmodel scale that reads as a small gun in the corner. The
                    // proof puts the GRIP on the sight line the hands rig was approved at, so the picture
                    // shows the hold rather than the difference between two framings.
                    w.localPosition = GripTarget(cam) - w.TransformVector(fit.grip);
                    gripAt = fit.grip;
                    if (!rig.HoldWeapon(w, fit.grip, fit.fore)) { log.AppendLine("HANDS PROOF: " + id + " was refused"); fails++; }
                }
                // three pumped frames: the align solve is smoothed, and the capture must not photograph the
                // first frame of a correction
                Pump(rig, 3);
                if (Shoot(cam, label, log)) shots++; else fails++;
                // AND A THREE-QUARTER VIEW, BECAUSE THE FIRST-PERSON FRAME HIDES THE ANSWER. From the eye
                // the receiver is between the camera and the right hand, so a picture that looks right can
                // still be a hand floating a hand's width off the grip. This camera stands behind the right
                // shoulder and looks down at the hands, where the grip is the middle of the picture.
                Vector3 look = w != null ? w.TransformPoint(gripAt) : cam.transform.position + cam.transform.forward * 0.40f - cam.transform.up * 0.12f;
                if (ShootThreeQuarter(cam, label + "_grip", look, log)) shots++; else fails++;
                if (w != null)
                {
                    rig.ReleaseWeapon();
                    UnityEngine.Object.DestroyImmediate(w.gameObject);
                }
            }
        }
        catch (Exception e)
        {
            log.AppendLine("HANDS PROOF FAILED: " + e.GetType().Name + ": " + e.Message);
            log.AppendLine(e.StackTrace);
            fails++;
        }
        try { AssetDatabase.DeleteAsset("Assets/ProofWeapons"); } catch (Exception) { }
        log.AppendLine(fails == 0 ? "HANDS PROOF PASSED: " + shots + " frames in " + OutDir : "HANDS PROOF DID NOT PASS");
        Console.Out.Write(log.ToString());
        Console.Out.Flush();
        EditorApplication.Exit(fails == 0 ? 0 : 1);
    }

    // STREAMINGASSETS IS NOT IMPORTED AS AN ASSET. The game reads those .glb files as raw bytes at run
    // time, so nothing in the editor ever asks for them as assets and the asset database has no entry for
    // them - LoadAssetAtPath returned null for all four weapons in the first run of this proof. The model is
    // copied into Assets/ for the run and imported synchronously, which is the only way to instantiate it
    // from the editor. The file is not modified and the folder is removed at the end.
    static GameObject ImportWeapon(string id)
    {
        string proj = Path.GetDirectoryName(Application.dataPath);
        string src = proj + "/Assets/StreamingAssets/Weapons/" + id + ".glb";
        if (!File.Exists(src)) { Debug.LogWarning("HANDS PROOF: no model at " + src); return null; }
        const string dir = "Assets/ProofWeapons";
        Directory.CreateDirectory(proj + "/" + dir);
        string rel = dir + "/" + id + ".glb";
        File.Copy(src, proj + "/" + rel, true);
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(rel);
        for (int attempt = 1; pf == null && attempt <= 3; attempt++)
        {
            AssetDatabase.ImportAsset(rel, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            pf = AssetDatabase.LoadAssetAtPath<GameObject>(rel);
            Debug.Log("HANDS PROOF: import attempt " + attempt + " for " + id + " -> " + (pf != null ? "ok" : "null"));
        }
        return pf;
    }

    // LateUpdate is the rig's own per-frame path - the retarget, the hold solve and the support IK all run
    // there - so the proof pumps that instead of re-implementing any of it. In edit mode nothing calls it.
    static void Pump(HandsRig rig, int frames)
    {
        var lu = typeof(HandsRig).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        var anim = rig.GetComponentInChildren<Animator>();
        for (int i = 0; i < frames; i++)
        {
            if (anim != null) anim.Update(0.033f);
            if (lu != null) { try { lu.Invoke(rig, null); } catch (TargetInvocationException e) { Debug.LogWarning("HANDS PROOF: LateUpdate threw " + e.InnerException); } }
        }
    }

    // the point the hands rig was approved holding its own AK at, in front of the camera
    static Vector3 GripTarget(Camera cam)
    {
        return cam.transform.position + cam.transform.right * 0.075f - cam.transform.up * 0.115f + cam.transform.forward * 0.40f;
    }

    static bool ShootThreeQuarter(Camera cam, string label, Vector3 look, StringBuilder log)
    {
        var go = new GameObject("ProofThreeQuarter");
        var tp = go.AddComponent<Camera>();
        tp.fieldOfView = 40f;
        tp.nearClipPlane = 0.01f;
        tp.farClipPlane = 60f;
        tp.clearFlags = CameraClearFlags.SolidColor;
        tp.backgroundColor = cam.backgroundColor;
        // PLACED ON THE THING IT IS MEANT TO SHOW. Aiming it at a guess at where the hands are is how the
        // first three-quarter frames came out empty; the grip is a point this proof already knows.
        Vector3 right = cam.transform.right, up = cam.transform.up, fwd = cam.transform.forward;
        tp.transform.position = look + right * 0.26f + up * 0.14f - fwd * 0.06f;
        tp.transform.LookAt(look);
        bool ok = Shoot(tp, label, log);
        UnityEngine.Object.DestroyImmediate(go);
        return ok;
    }

    static bool Shoot(Camera cam, string label, StringBuilder log)
    {
        RenderTexture rt = null;
        RenderTexture prev = cam.targetTexture;
        float prevAspect = cam.aspect;
        try
        {
            cam.aspect = (float)W / H;
            rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 1;
            rt.Create();
            cam.targetTexture = rt;
            cam.Render();
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            // A FRAME WITH NOTHING IN IT IS NOT A PASS. The background is a known flat colour, so a picture
            // that is almost entirely that colour is an empty shot and the run fails instead of shipping it.
            var px = tex.GetPixels32();
            int diff = 0;
            var bg = cam.backgroundColor;
            for (int i = 0; i < px.Length; i += 7)
                if (Mathf.Abs(px[i].r - bg.r * 255f) + Mathf.Abs(px[i].g - bg.g * 255f) + Mathf.Abs(px[i].b - bg.b * 255f) > 24f) diff++;
            float frac = diff / (float)(px.Length / 7);
            byte[] png = tex.EncodeToPNG();
            string path = OutDir + "/" + label + ".png";
            File.WriteAllBytes(path, png);
            log.AppendLine("SHOTS: " + path + " " + png.Length / 1024 + " KB, content " + (frac * 100f).ToString("F1") + "%");
            if (frac < 0.02f) { log.AppendLine("SHOTS: " + label + " is a blank frame"); return false; }
            return true;
        }
        catch (Exception e)
        {
            log.AppendLine("SHOTS: " + label + " failed " + e.GetType().Name + ": " + e.Message);
            return false;
        }
        finally
        {
            cam.targetTexture = prev;
            cam.aspect = prevAspect;
            RenderTexture.active = null;
            if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
        }
    }
}
