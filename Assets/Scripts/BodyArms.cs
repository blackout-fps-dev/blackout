using UnityEngine;

// The player's own arms, on the weapon.
//
// The body under the camera had its arms cut off, because the library had no rifle hold that put the
// body's own hands where the viewmodel rifle is. A man with no arms is fine until he looks down. This
// puts them back: the clip still drives the arms, so they sway with his walk and swing with his turn,
// and at the end of the frame a two-bone solve bends them so the hands land on the viewmodel's hands,
// which are the hands on the approved grip. The weapon never moves; only the body reaches for it.
public class BodyArms : MonoBehaviour
{
    public bool ok;
    public string why = "not built";

    Transform upL, foreL, handL, upR, foreR, handR;
    FpsGame game;
    public int solved;

    public static BodyArms Attach(Transform visual, FpsGame game)
    {
        if (visual == null || game == null) return null;
        var ba = visual.gameObject.GetComponent<BodyArms>();
        if (ba == null) ba = visual.gameObject.AddComponent<BodyArms>();
        ba.game = game;
        ba.Build(visual);
        return ba;
    }

    void Build(Transform visual)
    {
        var all = visual.GetComponentsInChildren<Transform>(true);
        upL = Find(all, "leftarm", "uparm_l", "upperarm_l", "leftupperarm");
        foreL = Find(all, "leftforearm", "forearm_l", "leftlowerarm");
        handL = Find(all, "lefthand", "hand_l");
        upR = Find(all, "rightarm", "uparm_r", "upperarm_r", "rightupperarm");
        foreR = Find(all, "rightforearm", "forearm_r", "rightlowerarm");
        handR = Find(all, "righthand", "hand_r");
        ok = upL != null && foreL != null && handL != null && upR != null && foreR != null && handR != null;
        why = ok ? "ok" : "missing " + (upL == null ? "UpArm_L " : "") + (foreL == null ? "Forearm_L " : "")
                + (handL == null ? "Hand_L " : "") + (upR == null ? "UpArm_R " : "")
                + (foreR == null ? "Forearm_R " : "") + (handR == null ? "Hand_R " : "");
        Debug.Log("BODYARMS " + why + (ok ? "" : " - the arms stay cut"));
    }

    // the bone whose own name ends with one of these, with the rig's namespace stripped: a mixamorig
    // skeleton calls it mixamorig:LeftArm and this rig calls it UpArm_L, and both are the same bone
    static Transform Find(Transform[] all, params string[] keys)
    {
        for (int k = 0; k < keys.Length; k++)
        {
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                string n = all[i].name.ToLowerInvariant();
                int c = n.LastIndexOf(':');
                if (c >= 0) n = n.Substring(c + 1);
                if (n == keys[k]) return all[i];
            }
        }
        return null;
    }

    void LateUpdate()
    {
        if (!ok || game == null) return;
        var tr = game.HandRWorld;
        var tl = game.HandLWorld;
        if (tr != null) Solve(upR, foreR, handR, tr.position);
        if (tl != null) Solve(upL, foreL, handL, tl.position);
        solved++;
    }

    // two bones and a target: put the elbow where the clip already bends it, then swing each bone by the
    // delta it needs. Deltas keep each bone's own roll, which setting a look rotation would throw away
    // and which is what folds a wrist inside out.
    void Solve(Transform up, Transform fore, Transform hand, Vector3 target)
    {
        if (up == null || fore == null || hand == null) return;
        Vector3 S = up.position, E = fore.position, H = hand.position;
        float L1 = Vector3.Distance(S, E), L2 = Vector3.Distance(E, H);
        if (L1 < 1e-4f || L2 < 1e-4f) return;
        Vector3 toT = target - S;
        if (toT.sqrMagnitude < 1e-8f) return;
        float reach = L1 + L2 - 1e-3f;
        float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(L1 - L2) + 1e-3f, reach);
        Vector3 dir = toT.normalized;

        Vector3 bend = E - S;
        bend -= dir * Vector3.Dot(bend, dir);
        if (bend.sqrMagnitude < 1e-6f) bend = Vector3.Cross(dir, Vector3.right);
        if (bend.sqrMagnitude < 1e-6f) bend = Vector3.Cross(dir, Vector3.forward);
        bend.Normalize();

        float cos = Mathf.Clamp((L1 * L1 + d * d - L2 * L2) / (2f * L1 * d), -1f, 1f);
        float a = Mathf.Acos(cos);
        Vector3 want = S + (dir * Mathf.Cos(a) + bend * Mathf.Sin(a)) * L1;

        up.rotation = Quaternion.FromToRotation(E - S, want - S) * up.rotation;
        E = fore.position;
        Vector3 toHand = target - E;
        if (toHand.sqrMagnitude > 1e-8f)
            fore.rotation = Quaternion.FromToRotation(H - E, toHand) * fore.rotation;
    }
}
