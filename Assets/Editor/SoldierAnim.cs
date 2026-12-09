using System.IO;
using UnityEditor;
using UnityEngine;

// Bakes the Mixamo clips onto the soldier the game actually uses.
//
// The soldier became the SWAT model, and that model carries no animation at all: no clips of its own,
// and nothing baked onto it. Models.cs asks Resources for nine clips by name, finds none of them, and
// falls back to the path with no animation, which is the body sliding across the ground that he keeps
// reporting. The clips themselves are in the tree, in Assets/Mixamo/Clips, but they are not under
// Resources, so the runtime can never see them.
//
// Both the SWAT model and the clips come from Mixamo, so the curve paths are copied as they are rather
// than solved. What cannot be assumed is that every path still resolves on this rig, so each one is
// checked against the model and the counts are printed: a clip whose curves do not land on the rig is
// still written, because a clip that plays half the bones is better than a body that does not move,
// but the log says so and the next build can be fixed from it.
//
// Nothing here can break a build. Every step is wrapped, and a failure leaves the soldier exactly as
// it is today.
public static class SoldierAnim
{
    const string Model = "Assets/Resources/Models/Soldier/swat_guy_clean.fbx";
    const string OutDir = "Assets/Resources/Models/Soldier/Retargeted";

    // the name Models.cs loads, then the Mixamo file it comes from. The order is the A enum:
    // Idle, Walk, Run, Aim, Shoot, Hit, Death, CrouchIdle, CrouchWalk.
    static readonly string[][] Map = {
        new[] { "Pistol_Idle_Loop",   "rifle_idle" },
        new[] { "Walk_Loop",          "rifle_walk" },
        new[] { "Jog_Fwd_Loop",       "rifle_run" },
        new[] { "Pistol_Aim_Neutral", "rifle_idle" },
        new[] { "Pistol_Shoot",       "firing_rifle" },
        new[] { "Hit_Chest",          "hit_reaction" },
        new[] { "Death01",            "death_front" },
        new[] { "Crouch_Idle_Loop",   "crouch_idle" },
        new[] { "Crouch_Fwd_Loop",    "crouch_walk" },
        // The directional set. The squad turns its body to face its travel and only needs the forward
        // clips; the man you play faces where he looks, so without these his legs walk forward while he
        // slides sideways or backwards. strafe_*, walk_*, run_back, crouch_* and jump_fall/jump_land
        // come from the Unity-Tutorial project under Apache-2.0: see Clips/CREDITS_ANIM.txt.
        new[] { "Jump_Up",            "jump_inplace" },
        new[] { "Fall_Loop",          "jump_fall" },
        new[] { "Land",               "jump_land" },
        new[] { "Strafe_L",           "strafe_left" },
        new[] { "Strafe_R",           "strafe_right" },
        new[] { "Walk_L",             "walk_left" },
        new[] { "Walk_R",             "walk_right" },
        new[] { "Walk_Back",          "walk_back" },
        new[] { "Run_Back",           "run_back" },
        new[] { "Crouch_Back",        "crouch_back" },
        new[] { "Crouch_Left",        "crouch_left" },
        new[] { "Crouch_Right",       "crouch_right" },
    };

    // Takes the straight-line travel out of a hip position curve and reports how much was removed.
    // The tangent of each key moves with it, because subtracting a straight line from a curve changes
    // its slope by that line's slope; leaving the tangents alone would kink the curve at every key.
    static AnimationCurve Unwind(AnimationCurve c, out float removed)
    {
        removed = 0f;
        var k = c.keys;
        if (k.Length < 2) return c;
        float span = k[k.Length - 1].time - k[0].time;
        if (span <= 0.0001f) return c;
        float delta = k[k.Length - 1].value - k[0].value;
        if (Mathf.Abs(delta) < 0.001f) return c;
        float slope = delta / span;
        for (int i = 0; i < k.Length; i++)
        {
            float u = (k[i].time - k[0].time) / span;
            k[i].value -= delta * u;
            k[i].inTangent -= slope;
            k[i].outTangent -= slope;
        }
        removed = delta;
        return new AnimationCurve(k);
    }

    public static void Run()
    {
        if (!File.Exists(Model)) { Debug.LogWarning("SOLDIERANIM: no " + Model); return; }
        GameObject proto = null;
        try { proto = AssetDatabase.LoadAssetAtPath<GameObject>(Model); }
        catch (System.Exception e) { Debug.LogWarning("SOLDIERANIM: model did not load " + e.Message); return; }
        if (proto == null) { Debug.LogWarning("SOLDIERANIM: model did not load"); return; }
        Directory.CreateDirectory(OutDir);
        int written = 0, bones = 0, total = 0;
        foreach (var pair in Map)
        {
            string want = pair[0], src = "Assets/Mixamo/Clips/" + pair[1] + ".fbx";
            if (!File.Exists(src)) { Debug.LogWarning("SOLDIERANIM: no " + src); continue; }
            try
            {
                AnimationClip from = null;
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(src))
                {
                    var c = o as AnimationClip;
                    if (c != null && !c.name.StartsWith("__preview__") && c.length > 0.01f) { from = c; break; }
                }
                if (from == null) { Debug.LogWarning("SOLDIERANIM: no clip inside " + src); continue; }
                var dst = new AnimationClip();
                dst.name = want;
                dst.frameRate = from.frameRate > 1f ? from.frameRate : 30f;
                int copied = 0, found = 0, missing = 0; float drift = 0f;
                // Which paths did not land, by name. "4 not found" says a clip is incomplete but not
                // which bone, and the guess (the hips, because Mixamo calls it Hipsf here and
                // Hips_skin on the rig) is only a guess until the log prints the paths.
                string lost = "";
                foreach (var b in AnimationUtility.GetCurveBindings(from))
                {
                    var curve = AnimationUtility.GetEditorCurve(from, b);
                    if (curve == null) continue;
                    // ROOT DRIFT: several of these clips were authored with the hips free to travel. This
                    // rig is driven by a controller that moves the body itself, so a travelling hip
                    // curve walks the man out of his own collider. The straight-line part of the travel
                    // comes out and the sway is left alone, which is what locking the root position
                    // does. An in-place clip has no straight-line part and comes through untouched.
                    if (b.type == typeof(Transform) && b.path.ToLowerInvariant().Contains("hips")
                        && (b.propertyName == "m_LocalPosition.x" || b.propertyName == "m_LocalPosition.z"))
                    {
                        float removed;
                        curve = Unwind(curve, out removed);
                        drift += Mathf.Abs(removed);
                    }
                    var nb = new EditorCurveBinding { path = b.path, type = b.type, propertyName = b.propertyName };
                    AnimationUtility.SetEditorCurve(dst, nb, curve);
                    copied++;
                    if (proto.transform.Find(b.path) != null) found++;
                    else { missing++; if (missing <= 8) lost += (lost.Length > 0 ? " | " : "") + b.path; }
                }
                if (copied == 0) { Debug.LogWarning("SOLDIERANIM: " + src + " had no curves"); continue; }
                // a shot, a hit, a death, a jump and a landing hold their last frame; the rest cycle
                bool once = want.Contains("Shoot") || want.Contains("Hit") || want.Contains("Death")
                            || want.Contains("Jump_Up") || want.Contains("Land");
                dst.wrapMode = once ? WrapMode.ClampForever : WrapMode.Loop;
                string path = OutDir + "/" + want + ".anim";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(dst, path);
                written++; bones += found; total += copied;
                Debug.Log("SOLDIERANIM: " + want + " <- " + pair[1] + ", " + copied + " curves, " + found
                          + " paths on the rig, " + missing + " not found, " + from.length.ToString("F2") + "s"
                          + ", hips drift removed " + drift.ToString("F3") + " m"
                          + (lost.Length > 0 ? " [missing: " + lost + "]" : ""));
            }
            catch (System.Exception e) { Debug.LogWarning("SOLDIERANIM: " + want + " failed " + e.Message); }
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("SOLDIERANIM: " + written + "/" + Map.Length + " clips written to " + OutDir
                  + ", " + bones + "/" + total + " curves landed on a bone");
        if (written == 0) Debug.LogWarning("SOLDIERANIM: nothing was written, the soldier keeps sliding");
    }
}
