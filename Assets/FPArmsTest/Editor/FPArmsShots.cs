using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

// FRAMES OUT OF THE ENGINE CAMERA, NOT A PHONE SCREENSHOT.
//
// Same setup as FPArmsSmokeTest - build the assets and the scene, invoke the rig's Start() directly - then
// render the rig's own camera into a 1080x2400 portrait RenderTexture and write PNGs to Builds/shots/.
// Edit mode, synchronously, for the same reason the numeric check is: `-batchmode -executeMethod` quits when
// the method returns, so there is no frame loop to wait on.
//
// It refuses to pass on a blank frame: the background is a known flat colour, so a frame where under 2% of
// pixels differ from it is an empty shot, and the run fails rather than shipping a black rectangle.
//
// WHAT THIS SCENE DOES NOT HAVE: one weapon (the AK-47 the rig is built around) and no pause screen. Those are
// game features, not viewmodel-standalone ones; the shot list here is every state this scene can show.
//
// IT NEEDS A RENDERER. The workflow runs it under Xvfb with Mesa's software GL, without -nographics.
public static class FPArmsShots
{
    const int W = 1080, H = 2400;
    const string OutDir = "Builds/shots";
    const float BlankFraction = 0.02f;

    public static void Run()
    {
        var log = new StringBuilder();
        int failures = 0;
        int shots = 0;
        try
        {
            FPArmsBuild.MakeAssets();
            FPArmsBuild.MakeScene();

            var go = GameObject.Find("FPArmsTest");
            if (go == null) { Console.Out.WriteLine("SHOTS FAILED: no FPArmsTest object"); EditorApplication.Exit(1); return; }
            var rig = go.GetComponent<FPArmsRig>();
            var start = typeof(FPArmsRig).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (rig == null || start == null) { Console.Out.WriteLine("SHOTS FAILED: no FPArmsRig or no Start()"); EditorApplication.Exit(1); return; }
            try { start.Invoke(rig, null); }
            catch (TargetInvocationException e) { Console.Out.WriteLine("SHOTS FAILED: FPArmsRig.Start threw " + e.InnerException); EditorApplication.Exit(1); return; }

            var cam = go.GetComponentInChildren<Camera>(true);
            if (cam == null) { Console.Out.WriteLine("SHOTS FAILED: no camera"); EditorApplication.Exit(1); return; }

            Directory.CreateDirectory(OutDir);

            // idle, at the hip field of view the rig starts with
            rig.PoseForShot(false);
            rig.DumpState("before idle");
            rig.DumpScene("before idle");
            if (!Shoot(cam, rig.ViewCamera, "idle", cam.fieldOfView, log)) failures++; else shots++;

            // aiming down the sights: the fov narrows AND the arm comes to the middle. Setting only the fov is
            // what left the aiming frame empty - a narrower fov magnifies the picture around its centre, so a
            // weapon sitting low and right leaves the frame entirely.
            rig.PoseForShot(true);
            rig.DumpState("before ads");
            rig.DumpScene("before ads");
            if (!Shoot(cam, rig.ViewCamera, "ads", cam.fieldOfView, log)) failures++; else shots++;

            // A THREE-QUARTER VIEW OF THE HANDS. The first-person frame shows the weapon but not the grip: the
            // hand is on the far side of the receiver from the eye. This camera stands behind the player's right
            // shoulder and looks down at the hands, so the grip is the thing in the middle of the picture.
            // The legs and head are collapsed in the first-person body on purpose, so this shows arms, torso and
            // weapon - which is exactly the part the grip question is about.
            {
                var tpGo = new GameObject("FP_ThreeQuarterCam");
                var tp = tpGo.AddComponent<Camera>();
                tp.fieldOfView = 40f;
                tp.cullingMask = ~0;
                Vector3 eye = cam.transform.position;
                Vector3 fwd = cam.transform.forward, right = cam.transform.right, up = cam.transform.up;
                tp.transform.position = eye + right * 0.75f - fwd * 0.35f + up * 0.30f;
                tp.transform.LookAt(eye + fwd * 0.45f + up * -0.12f);
                if (ShootPlain(tp, "threequarter", log)) shots++; else failures++;
                UnityEngine.Object.DestroyImmediate(tpGo);
            }
        }
        catch (Exception e)
        {
            log.AppendLine("SHOTS FAILED: " + e.GetType().Name + ": " + e.Message);
            log.AppendLine(e.StackTrace);
            failures++;
        }

        log.AppendLine(failures == 0 ? "SHOTS PASSED: " + shots + " frames in " + OutDir : "SHOTS DID NOT PASS");
        Console.Out.Write(log.ToString());
        Console.Out.Flush();
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    static bool Shoot(Camera cam, Camera vmCam, string label, float fov, StringBuilder log)
    {
        RenderTexture rt = null;
        RenderTexture prev = cam.targetTexture;
        float prevAspect = cam.aspect, prevFov = cam.fieldOfView;
        float prevVmFov = -1f;   // declared out here: a variable inside try is not in scope in finally
        try
        {
            // THE CAMERA'S OWN CLEAR COLOUR, SET HERE. In edit mode the render came out on the scene's default
            // skybox, so the "is this frame blank" test compared against a colour that was never on screen and
            // reported 100% content for a frame that was mostly sky.
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.12f, 0.15f);
            cam.fieldOfView = fov;
            cam.aspect = (float)W / H;
            // BOTH CAMERAS AT THE PHONE'S ASPECT. The viewmodel camera inherits the Xvfb screen's aspect
            // unless it is told otherwise, and a frustum read at the wrong aspect puts a visible weapon outside it.
            if (vmCam != null) { vmCam.aspect = (float)W / H; prevVmFov = vmCam.fieldOfView; }
            rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 1;
            rt.Create();
            // TWO CAMERAS, ONE PICTURE. The world camera draws the street and the target; the viewmodel camera
            // draws the arms and the weapon over it with a depth clear, exactly as it does in the player.
            cam.targetTexture = rt;
            if (vmCam != null) vmCam.targetTexture = rt;
            cam.Render();
            if (vmCam != null) vmCam.Render();
            FPArmsRig.DumpVisible(label);

            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();

            // THE WEAPON'S OWN PIXELS, IN THE FRAME THAT IS WRITTEN TO DISK.
            // The gate used to judge coverage from a box projected through a camera in a session with no
            // renderer, and the picture beside it disagreed by half a frame (49.2% against 29.6%) for the same
            // weapon. A number that contradicts the picture is worse than no number, so coverage is counted
            // here instead: the same frame is rendered a second time with the weapon's renderers off, and the
            // pixels that change are the ones the weapon owns.
            var gun = GameObject.Find("FP_Weapon");
            int wpCount = -1; Vector4 wpBox = Vector4.zero; float wpW = 0f, wpH = 0f;
            if (gun != null)
            {
                var grs = gun.GetComponentsInChildren<Renderer>(true);
                foreach (var r in grs) if (r != null) r.enabled = false;
                cam.Render();
                if (vmCam != null) vmCam.Render();
                RenderTexture.active = rt;
                var texB = new Texture2D(W, H, TextureFormat.RGB24, false, false);
                texB.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                texB.Apply();
                wpCount = WeaponPixels(tex, texB, out wpBox, out wpW, out wpH);
                // THE SAME FRAME WITHOUT THE RIFLE, WRITTEN OUT. This is the picture that answers "is the hand
                // buried in the weapon or missing from the mesh": with the rifle gone, whatever the arm is doing
                // at the grip is visible on its own.
                byte[] noGun = texB.EncodeToPNG();
                File.WriteAllBytes(OutDir + "/" + label + "_norifle.png", noGun);
                log.AppendLine("SHOTS wrote " + OutDir + "/" + label + "_norifle.png " + noGun.Length + " bytes (rifle hidden)");
                UnityEngine.Object.DestroyImmediate(texB);
                foreach (var r in grs) if (r != null) r.enabled = true;
            }

            byte[] png = tex.EncodeToPNG();
            string path = OutDir + "/" + label + ".png";
            File.WriteAllBytes(path, png);

            float lit = LitFraction(tex, cam.backgroundColor);
            log.AppendLine("SHOTS " + path + " " + W + "x" + H + " fov=" + fov.ToString("F0")
                         + " bytes=" + png.Length + " non-background=" + (lit * 100f).ToString("F1") + "%");
            UnityEngine.Object.DestroyImmediate(tex);
            if (lit < BlankFraction)
            {
                log.AppendLine("SHOTS FAILED: " + path + " is blank (" + (lit * 100f).ToString("F2") + "% of the frame is not the background)");
                return false;
            }
            // A FRAME WITH SKY IN IT IS NOT A FRAME WITH A WEAPON IN IT, AND A BOX IS NOT A PICTURE.
            // One line, both numbers, the instance ID next to each, so the pixel count and the projected box can
            // be compared instead of argued about. The verdict uses the pixels; the boxes are printed beside it.
            {
                float boxWorld = -1f, boxVm = -1f;
                Vector4 gb, gb2;
                if (gun != null && FPArmsSmokeTest.BoxPhone(cam, gun, (float)W / H, out gb))
                    boxWorld = Mathf.Clamp01(gb.z) - Mathf.Clamp01(gb.x);
                if (gun != null && vmCam != null && FPArmsSmokeTest.BoxPhone(vmCam, gun, (float)W / H, out gb2))
                    boxVm = Mathf.Clamp01(gb2.z) - Mathf.Clamp01(gb2.x);

                log.AppendLine("SHOTS coverage " + label + ": FP_Weapon id " + (gun != null ? gun.GetInstanceID().ToString() : "none")
                    + " | pixels " + (wpCount > 0
                        ? (wpCount * 100f / (W * H)).ToString("F1") + "% of the frame, x " + wpBox.x.ToString("F2") + ".." + wpBox.z.ToString("F2")
                          + " y " + wpBox.y.ToString("F2") + ".." + wpBox.w.ToString("F2")
                          + ", " + (wpW * 100f).ToString("F1") + "% wide x " + (wpH * 100f).ToString("F1") + "% tall"
                        : "NOT MEASURED")
                    + " | box world cam id " + cam.GetInstanceID() + " " + (boxWorld < 0f ? "none" : (boxWorld * 100f).ToString("F1") + "% wide")
                    + " | box viewmodel cam id " + (vmCam != null ? vmCam.GetInstanceID().ToString() : "none") + " " + (boxVm < 0f ? "none" : (boxVm * 100f).ToString("F1") + "% wide")
                    + " | fov world " + cam.fieldOfView.ToString("F1") + " viewmodel " + (vmCam != null ? vmCam.fieldOfView.ToString("F1") : "-")
                    + " | band 8% floor, 40% ceiling, a hip rifle reads 20-33%");

                if (gun == null)
                {
                    log.AppendLine("SHOTS FAILED: " + label + " has no FP_Weapon in the scene");
                    return false;
                }
                if (wpCount < 0)
                {
                    log.AppendLine("SHOTS FAILED: " + label + " - the weapon changed no pixel in the frame, so it is not drawn at all");
                    return false;
                }
                // A FLOOR AS WELL AS A CEILING. 0.1% of the frame is a weapon that is technically in the picture
                // and invisible to a player, and it passed everything except the blank test. Under 8% of the
                // width, or 8% of the height, is a sliver: that fails. The band a hip-held rifle should read at is
                // 20-33% of the width, printed next to the number so the frame is judged against a target, not
                // just against a limit.
                if (wpW < 0.08f || wpH < 0.08f)
                {
                    log.AppendLine("SHOTS FAILED: " + label + " shows the weapon over " + (wpW * 100f).ToString("F1") + "% x "
                                    + (wpH * 100f).ToString("F1") + " of the frame, under the 8% floor; a player would not see a weapon in this frame");
                    return false;
                }
                if (wpW > 0.40f)
                {
                    log.AppendLine("SHOTS FAILED: " + label + " - the weapon owns " + (wpW * 100f).ToString("F1")
                                    + "% of the frame width, over the 40% limit; it is too close to the camera");
                    return false;
                }
            }
            return true;
        }
        catch (Exception e)
        {
            log.AppendLine("SHOTS FAILED: capture " + label + ": " + e.GetType().Name + " " + e.Message);
            return false;
        }
        finally
        {
            cam.targetTexture = prev;
            if (vmCam != null) vmCam.targetTexture = null;
            cam.aspect = prevAspect;
            cam.fieldOfView = prevFov;
            if (vmCam != null && prevVmFov >= 0f) vmCam.fieldOfView = prevVmFov;
            RenderTexture.active = null;
            if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
        }
    }

    // how much of the frame is not the camera's own clear colour. A flat background reads ~0%; a gun and a wall
    // in front of it read far above. The threshold is on the difference, not on brightness, so a dark model on
    // a dark background still counts as content.
    static float LitFraction(Texture2D tex, Color bg)
    {
        var px = tex.GetPixels32();
        int lit = 0;
        byte br = (byte)Mathf.Clamp(Mathf.RoundToInt(bg.r * 255f), 0, 255);
        byte bgg = (byte)Mathf.Clamp(Mathf.RoundToInt(bg.g * 255f), 0, 255);
        byte bb = (byte)Mathf.Clamp(Mathf.RoundToInt(bg.b * 255f), 0, 255);
        for (int i = 0; i < px.Length; i++)
        {
            int dr = Mathf.Abs(px[i].r - br), dg = Mathf.Abs(px[i].g - bgg), db = Mathf.Abs(px[i].b - bb);
            if (dr > 6 || dg > 6 || db > 6) lit++;
        }
        return px.Length > 0 ? (float)lit / px.Length : 0f;
    }

    // A frame with no gate attached: this one exists so a person can look at the grip, not so a number can be
    // measured on it. Same camera settings as the others so the two are comparable.
    static bool ShootPlain(Camera cam, string label, StringBuilder log)
    {
        RenderTexture rt = null;
        try
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.12f, 0.15f);
            cam.aspect = (float)W / H;
            rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.Create();
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            string path = OutDir + "/" + label + ".png";
            File.WriteAllBytes(path, png);
            float lit = LitFraction(tex, cam.backgroundColor);
            log.AppendLine("SHOTS " + path + " " + W + "x" + H + " fov=" + cam.fieldOfView.ToString("F0")
                         + " bytes=" + png.Length + " non-background=" + (lit * 100f).ToString("F1") + "%");
            UnityEngine.Object.DestroyImmediate(tex);
            return lit >= BlankFraction;
        }
        catch (System.Exception e)
        {
            log.AppendLine("SHOTS FAILED: three-quarter frame: " + e.Message);
            return false;
        }
        finally
        {
            if (rt != null) { cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
        }
    }

    // THE PIXELS THAT CHANGED WHEN THE WEAPON WAS TAKEN OUT OF THE SCENE: its silhouette, counted in the frame
    // that was written to disk. Returns -1 when it could not be counted at all, which is itself the answer to
    // "is the weapon in this picture".
    static int WeaponPixels(Texture2D with, Texture2D without, out Vector4 box, out float wFrac, out float hFrac)
    {
        box = Vector4.zero; wFrac = 0f; hFrac = 0f;
        if (with == null || without == null || with.width != without.width || with.height != without.height) return -1;
        var a = with.GetPixels32();
        var b = without.GetPixels32();
        int w = with.width, h = with.height;
        int count = 0, minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
        for (int i = 0; i < a.Length; i++)
        {
            int d = Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b);
            if (d <= 9) continue;
            int x = i % w, y = i / w;
            count++;
            if (x < minX) minX = x;
            if (x > maxX) maxX = x;
            if (y < minY) minY = y;
            if (y > maxY) maxY = y;
        }
        if (count == 0) return -1;
        // ReadPixels starts at the bottom left, so y runs up the frame exactly as Viewport() does.
        box = new Vector4((float)minX / w, (float)minY / h, (float)(maxX + 1) / w, (float)(maxY + 1) / h);
        wFrac = (maxX - minX + 1f) / w;
        hFrac = (maxY - minY + 1f) / h;
        return count;
    }
}
