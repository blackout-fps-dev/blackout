using UnityEngine;

// The lamp posts a map draws have an emissive head and nothing else. The street under them was lit by
// the flat ambient, which is exactly what reads as "the dark is a grey wall": no pool of light, no
// distance, nothing for a man to step into or out of.
//
// A point light on every post would be dozens of lights on a phone. Instead a small pool follows the
// nearest posts: six lights, reassigned twice a second, each one only enabled while its post is close
// enough to matter. Nothing is created per frame and nothing is destroyed, so the cost is fixed.
public static class StreetLights
{
    const int Pool = 6;
    // range and strength are the look's, not this file's: at night the pool IS the street, and the
    // night values are set in Look next to the fog and the grade so one switch moves the whole look.
    public static float Range = 11f;
    public static float Intensity = 1.7f;
    // A post stands on the pavement a metre from the building face, so a light hung on the post itself
    // throws its whole output at the wall and almost none at the road. The pool sits inside the kerb,
    // toward the middle of the map, where the street is: same light, aimed at what it is for.
    public static float Inset = 0f;
    const float ReachSq = 45f * 45f;

    static Light[] lights;
    static bool[] used;
    static float t;

    public static void Attach()
    {
        if (lights != null) return;
        var root = new GameObject("StreetLights").transform;
        lights = new Light[Pool];
        for (int i = 0; i < Pool; i++)
        {
            var go = new GameObject("StreetLight" + i);
            go.transform.SetParent(root, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = Range;
            l.intensity = Intensity;
            l.color = new Color(1f, 0.72f, 0.42f);
            l.shadows = LightShadows.None;
            l.enabled = false;
            lights[i] = l;
        }
    }

    // a lamp that has been shot out stops being a lamp: the pool never puts a light back on that post,
    // and the nearest posts get the light instead
    public static void Kill(Vector3 head)
    {
        var lamps = MapKit.Lamps;
        for (int i = lamps.Count - 1; i >= 0; i--)
        {
            if ((lamps[i] - head).sqrMagnitude > 1f) continue;
            lamps.RemoveAt(i);
            return;
        }
    }

    public static void Tick(float dt, Vector3 at)
    {
        if (lights == null) return;
        t += dt;
        if (t < 0.5f) return;
        t = 0f;
        var lamps = MapKit.Lamps;
        if (used == null || used.Length != lamps.Count) used = new bool[lamps.Count];
        for (int i = 0; i < used.Length; i++) used[i] = false;
        for (int k = 0; k < lights.Length; k++)
        {
            int best = -1; float bestD = float.MaxValue;
            for (int i = 0; i < lamps.Count; i++)
            {
                if (used[i]) continue;
                float d = (lamps[i] - at).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best < 0) { lights[k].enabled = false; continue; }
            used[best] = true;
            Vector3 p = lamps[best];
            if (Inset != 0f)
            {
                Vector3 inward = new Vector3(-p.x, 0f, -p.z);
                if (inward.sqrMagnitude > 0.01f) p += inward.normalized * Inset;
            }
            lights[k].transform.position = p;
            lights[k].range = Range;
            lights[k].intensity = Intensity;
            lights[k].enabled = bestD < ReachSq;
        }
    }
}
