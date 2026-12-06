using UnityEditor;
using UnityEngine;

// Prints where each gun's muzzle, grip and handguard ended up after Models.FitGun measured the
// mesh, so one build log proves the bore sits on the barrel for all seven weapons instead of on a
// bounding box. Runs as part of the build prepare step and from the FPS menu.
public static class GunRigLog
{
    [MenuItem("FPS/Log gun rigs")]
    public static void Run()
    {
        var holder = new GameObject("RigProbe").transform;
        int n = FpsGame.GunModel.Length;
        for (int w = 0; w < n; w++)
        {
            string file = w == 4 ? "Knife" : FpsGame.GunModel[w];
            float len = w == 4 ? 0.34f : FpsGame.GunLen[w];
            var pf = Resources.Load<GameObject>("Models/Guns/" + file);
            if (pf == null) { Debug.LogWarning("MUZZLE w=" + w + " " + file + " MODEL MISSING"); continue; }
            var inst = Object.Instantiate(pf);
            try
            {
                var rig = Models.FitGun(inst, holder, len, FpsGame.GunGripAt[w]);
                Debug.Log("MUZZLE w=" + w + " " + file
                    + " muzzle=(" + F(rig.muzzle) + ") grip=(" + F(rig.grip) + ") fore=(" + F(rig.fore) + ")"
                    + " len=" + rig.length.ToString("F3") + " axis=" + rig.axis + " dir=" + rig.dir.ToString("F0"));
            }
            catch (System.Exception e) { Debug.LogWarning("MUZZLE w=" + w + " " + file + " FAILED: " + e.Message); }
            Object.DestroyImmediate(inst);
        }
        Object.DestroyImmediate(holder.gameObject);
    }

    static string F(Vector3 v)
    {
        return v.x.ToString("F3") + "," + v.y.ToString("F3") + "," + v.z.ToString("F3");
    }
}
