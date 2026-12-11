using UnityEngine;

// THE ENEMY GUNS SHIP WITH THREE LEVELS OF DETAIL IN ONE FILE, so instantiating the file draws all three at
// once: three times the triangles for one gun, and the lower levels z-fighting through the highest one. This
// keeps exactly one level on, chosen by distance from the player's eye, and turns the collider mesh off.
//
// The thresholds are the ones the manifest names: LOD0 under 8 m, LOD1 to about 25 m, LOD2 beyond. The switch
// only touches SetActive when the level actually changes, so a man standing still costs one distance check a
// frame and nothing else.
//
// The player's own weapons are single-level files, so this does nothing on them: no LOD1 node, no component.
public class WeaponLod : MonoBehaviour
{
    // the eye the distance is measured from; set once by the game when the camera exists
    public static Transform Focus;

    const float Lod0Range = 8f;
    const float Lod1Range = 25f;

    Transform[] levels;
    int cur = -1;

    public static void Attach(GameObject model)
    {
        if (model == null) return;
        var t = model.transform;
        Transform l0 = null, l1 = null, l2 = null;
        for (int i = 0; i < t.childCount; i++)
        {
            var c = t.GetChild(i);
            string n = c.name;
            // the pack names the collider node <id>-convcolonly; the enemies carry a capsule collider and the
            // pickups need no collider on the model, so it never draws
            if (n.Contains("convcolonly")) { c.gameObject.SetActive(false); continue; }
            if (n.EndsWith("_LOD0")) l0 = c;
            else if (n.EndsWith("_LOD1")) l1 = c;
            else if (n.EndsWith("_LOD2")) l2 = c;
        }
        if (l0 == null && l1 == null && l2 == null) return;      // a single-level file: nothing to switch
        var lod = model.AddComponent<WeaponLod>();
        lod.levels = new Transform[] { l0, l1, l2 };
        lod.Apply(0);
    }

    void Apply(int want)
    {
        // a level that is not in the file falls back to the nearest one that is
        while (want > 0 && levels[want] == null) want--;
        while (want < 2 && levels[want] == null) want++;
        if (want == cur) return;
        cur = want;
        for (int i = 0; i < 3; i++)
            if (levels[i] != null) levels[i].gameObject.SetActive(i == want);
    }

    void Update()
    {
        if (levels == null || Focus == null) return;
        float d2 = (transform.position - Focus.position).sqrMagnitude;
        Apply(d2 < Lod0Range * Lod0Range ? 0 : d2 < Lod1Range * Lod1Range ? 1 : 2);
    }
}
