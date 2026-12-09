using UnityEditor;
using UnityEngine;

// Abu Selim's clips come from Mixamo with their own root motion, and two of them carry a big offset
// on the hip bone: death_standing drifts 1.04 m backwards, climb_down 0.63 m back and 0.18 m down.
// The character plays its clips through Playables, which does not extract root motion at all, so the
// offset is not a transform move - it is the hips sliding inside the body, and a corpse crawls
// backwards across the floor. The importer's "bake into pose" does not remove it either: baking into
// pose is exactly what keeps that motion in the body.
//
// So the hip bone's X and Z curves are flattened to their first key and the clip is written out as a
// new asset. The game prefers that copy when it exists and plays the raw clip when this step did not
// run, so a build without it still moves and a build with it does not slide. Vertical motion is left
// alone on purpose: a body has to fall.
public static class AbuRootFix
{
    const string Src = "Assets/Resources/Models/Anim/AbuSelim/";
    const string Dst = "Assets/Resources/Models/Anim/AbuSelimFixed";
    const string DstParent = "Assets/Resources/Models/Anim";

    static readonly string[] Clips = { "abu_death_standing", "abu_climb_down" };

    [MenuItem("FPS/Abu/Flatten hip drift")]
    public static void Run()
    {
        if (!AssetDatabase.IsValidFolder(Dst))
        {
            if (!AssetDatabase.IsValidFolder(DstParent)) { Debug.LogError("ABUFIX: no " + DstParent); return; }
            AssetDatabase.CreateFolder(DstParent, "AbuSelimFixed");
        }
        int made = 0;
        foreach (var name in Clips)
        {
            string path = Src + name + ".fbx";
            AnimationClip src = null;
            var all = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int i = 0; i < all.Length; i++)
            {
                var c = all[i] as AnimationClip;
                if (c != null && !c.name.StartsWith("__preview__")) { src = c; break; }
            }
            if (src == null) { Debug.LogError("ABUFIX: no clip inside " + path); continue; }

            var fixedClip = new AnimationClip();
            fixedClip.name = name + "_fixed";
            fixedClip.frameRate = src.frameRate;
            fixedClip.wrapMode = src.wrapMode;
            AnimationUtility.SetAnimationClipSettings(fixedClip, AnimationUtility.GetAnimationClipSettings(src));

            int flattened = 0, copied = 0;
            var binds = AnimationUtility.GetCurveBindings(src);
            for (int i = 0; i < binds.Length; i++)
            {
                var curve = AnimationUtility.GetEditorCurve(src, binds[i]);
                if (curve == null || curve.length == 0) continue;
                bool hip = binds[i].path != null && binds[i].path.ToLowerInvariant().Contains("hips");
                bool horizontal = binds[i].propertyName == "m_LocalPosition.x" || binds[i].propertyName == "m_LocalPosition.z";
                if (hip && horizontal)
                {
                    float v = curve.keys[0].value;
                    AnimationUtility.SetEditorCurve(fixedClip, binds[i],
                        AnimationCurve.Constant(curve.keys[0].time, curve.keys[curve.length - 1].time, v));
                    flattened++;
                }
                else { AnimationUtility.SetEditorCurve(fixedClip, binds[i], curve); copied++; }
            }

            string outPath = Dst + "/" + name + "_fixed.anim";
            AssetDatabase.DeleteAsset(outPath);
            AssetDatabase.CreateAsset(fixedClip, outPath);
            made++;
            // a humanoid import has muscle curves and no bone position curves at all, so flattened=0
            // here means this clip was not imported as Generic and the drift is still in it
            Debug.Log("ABUFIX: " + name + " -> " + outPath + " flattened=" + flattened + " curves_copied=" + copied);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("ABUFIX: wrote " + made + " of " + Clips.Length + " clips");
    }
}
