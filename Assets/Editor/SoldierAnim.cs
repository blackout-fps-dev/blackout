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
    };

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
                int copied = 0, found = 0, missing = 0;
                // Which paths did not land, by name. "4 not found" says a clip is incomplete but not
                // which bone, and the guess (the hips, because Mixamo calls it Hipsf here and
                // Hips_skin on the rig) is only a guess until the log prints the paths.
                string lost = "";
                foreach (var b in AnimationUtility.GetCurveBindings(from))
                {
                    var curve = AnimationUtility.GetEditorCurve(from, b);
                    if (curve == null) continue;
                    var nb = new EditorCurveBinding { path = b.path, type = b.type, propertyName = b.propertyName };
                    AnimationUtility.SetEditorCurve(dst, nb, curve);
                    copied++;
                    if (proto.transform.Find(b.path) != null) found++;
                    else { missing++; if (missing <= 8) lost += (lost.Length > 0 ? " | " : "") + b.path; }
                }
                if (copied == 0) { Debug.LogWarning("SOLDIERANIM: " + src + " had no curves"); continue; }
                // a shot, a hit and a death hold their last frame; the rest cycle
                bool once = want.Contains("Shoot") || want.Contains("Hit") || want.Contains("Death");
                dst.wrapMode = once ? WrapMode.ClampForever : WrapMode.Loop;
                string path = OutDir + "/" + want + ".anim";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(dst, path);
                written++; bones += found; total += copied;
                Debug.Log("SOLDIERANIM: " + want + " <- " + pair[1] + ", " + copied + " curves, " + found
                          + " paths on the rig, " + missing + " not found, " + from.length.ToString("F2") + "s"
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
