using UnityEngine;

// STORY MAPS - the light budget.
//
// A story map authors its lights as data: the `points` array in Assets/Resources/Story/<id>.json.
// Ostervik authors 76 of them, and 76 real-time point lights is more than a phone can pay for in a
// forward renderer. So a story map never builds all of them. It builds a small pool and walks that
// pool onto the nearest authored lights around the camera: the level is lit where the player is,
// and the cost is the same eight lights everywhere else.
//
// The count lives in one place: Budget. It was 12; 8 is the ceiling for 30 fps on the target
// phone (Vivo V70 FE, Mali-G615 MC2). Raise it to 12 if a map reads dark; every story map follows.
// Pooled = false restores the old behaviour exactly (every authored light built and left on), which
// is the fallback if this ever misbehaves.
//
// The pool is created through MapKit.Point, so the lights still count in the LEVEL build log and
// still hang under the map root; this component only moves them and switches the spare ones off.

public class StoryMapLights : MonoBehaviour
{
    // ---- the one number: lights alive at once. Two tiers, because the build floor is the Helio G88
    // (Mali-G52 MC2) and eight per-pixel lights is more than that GPU carries at 30 fps, while the
    // V70 FE (Mali-G615 MC2) takes eight without noticing. LowTier is read off the GPU name, so the
    // same build serves both: 4 on the floor, 8 above it.
    public static int Budget { get { return LowTier ? 4 : 8; } }

    static bool? lowTier;
    public static bool LowTier
    {
        get
        {
            if (lowTier.HasValue) return lowTier.Value;
            string g = SystemInfo.graphicsDeviceName ?? "";
            // Mali-G3x/G5x (G52 is the G88), PowerVR GE, Adreno 5xx: the phones this build has to run
            // on. Adreno 6xx counts as low only on a 4 GB phone - the same core in a flagship is fine.
            bool low = Has(g, "Mali-G3") || Has(g, "Mali-G5") || Has(g, "PowerVR GE") || Has(g, "Adreno (TM) 5")
                       || (Has(g, "Adreno (TM) 6") && SystemInfo.systemMemorySize <= 4096);
            lowTier = low;
            return low;
        }
    }

    static bool Has(string s, string part) { return s.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0; }
    // ---- fallback switch: false builds every authored light, the way it was before the budget
    public static bool Pooled = true;
    // how often the nearest set is recomputed, in seconds
    const float Interval = 0.25f;
    // a light only takes a slot if it is this much closer than the one it replaces, so standing on a
    // boundary between two sets does not make lights blink on and off
    const float Swap = 0.81f;      // 10% closer in distance

    // what the last build actually did, for the build log
    public static int LastAuthored;
    public static int LastActive;

    Vector3[] pos;
    float[] range;
    float[] intensity;
    Color[] color;
    Light[] pool;
    int[] pick;
    float[] best;
    float timer;

    public static StoryMapLights Attach(StoryPoint[] pts)
    {
        if (pts == null || pts.Length == 0) return null;
        var go = new GameObject("StoryLights");
        go.transform.SetParent(MapKit.Root, false);
        var s = go.AddComponent<StoryMapLights>();
        s.Init(pts);
        return s;
    }

    void Init(StoryPoint[] pts)
    {
        int n = pts.Length;
        pos = new Vector3[n];
        range = new float[n];
        intensity = new float[n];
        color = new Color[n];
        for (int i = 0; i < n; i++)
        {
            var p = pts[i];
            pos[i] = new Vector3(p.p[0], p.p[1], p.p[2]);
            range[i] = p.r;
            intensity[i] = p.i;
            color[i] = new Color(p.c[0], p.c[1], p.c[2]);
        }

        int k = Mathf.Min(Budget, n);
        pool = new Light[k];
        pick = new int[k];
        best = new float[k];
        for (int i = 0; i < k; i++)
        {
            // through MapKit, so the light is counted and parented like every other map light
            var l = MapKit.Point(pos[i], range[i], intensity[i], color[i]);
            l.enabled = false;
            pool[i] = l;
        }

        LastAuthored = n;
        LastActive = k;
        Debug.Log("STORYLIGHTS: authored=" + n + " active=" + k + " budget=" + Budget);
        timer = Interval;
        Refresh(transform.position);
    }

    void Update()
    {
        var cam = Camera.main;
        if (cam == null) return;                 // no eye yet: leave the pool where it is
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = Interval;
        Refresh(cam.transform.position);
    }

    // The nearest `k` authored lights to the eye, picked without allocating: an insertion into a
    // list of k, which is 8 * 76 distance checks four times a second.
    void Refresh(Vector3 eye)
    {
        int n = pos.Length, k = pool.Length;
        int found = 0;
        for (int i = 0; i < n; i++)
        {
            float dx = pos[i].x - eye.x, dy = pos[i].y - eye.y, dz = pos[i].z - eye.z;
            float d2 = dx * dx + dy * dy + dz * dz;
            if (found < k)
            {
                int j = found++;
                while (j > 0 && best[j - 1] > d2) { best[j] = best[j - 1]; pick[j] = pick[j - 1]; j--; }
                best[j] = d2; pick[j] = i;
            }
            else if (d2 < best[k - 1] * Swap)
            {
                int j = k - 1;
                while (j > 0 && best[j - 1] > d2) { best[j] = best[j - 1]; pick[j] = pick[j - 1]; j--; }
                best[j] = d2; pick[j] = i;
            }
        }

        for (int j = 0; j < k; j++)
        {
            var l = pool[j];
            if (j < found)
            {
                int i = pick[j];
                l.transform.position = pos[i];
                l.range = range[i];
                l.intensity = intensity[i];
                l.color = color[i];
                l.enabled = true;
            }
            else l.enabled = false;
        }
    }
}
