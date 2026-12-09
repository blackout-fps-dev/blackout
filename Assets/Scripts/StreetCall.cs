using System.Collections.Generic;
using UnityEngine;

// ============================================================ STREET CALL
// A driver shouting for passengers, coming out of the vehicle it belongs to.
//
// The sound is a 3D source on the van or the tuk-tuk itself: it gets quieter with distance and
// stops at eighteen metres, so a call down the far end of the alley is a call down the far end of
// the alley and not a voice in the player's ear. It plays one line, waits, then plays the next,
// which is what a driver on a stand actually does.
//
// The lines are not in the project yet. Drop them in Resources/StreetCalls named
// microbus_01, microbus_02, ..., tuktuk_01, ..., traffic_01, ... and they play on the next build: nothing here
// needs editing, and with no files it stays silent instead of erroring.
public class StreetCall : MonoBehaviour
{
    public static readonly List<StreetCall> all = new List<StreetCall>();

    public string callKey = "microbus";     // which set of lines this one uses: microbus_, tuktuk_
    public float minGap = 4f, maxGap = 12f; // the quiet between two calls, in seconds
    public float range = 18f;               // how far the voice carries
    // a passing vehicle rather than one standing at the kerb: the voice crosses from A to B while
    // it speaks, which is what traffic sounds like. Left equal, the source stays where it is put.
    public Vector3 patrolA, patrolB;
    float playStart, playLen;

    static readonly Dictionary<string, AudioClip[]> cache = new Dictionary<string, AudioClip[]>();
    AudioClip[] lines;
    AudioSource src;
    float next;

    public static void Clear() { all.Clear(); cache.Clear(); pool = null; }

    // Put a call on a vehicle that is already standing there.
    public static StreetCall Spawn(string key, Vector3 at, float yaw)
    {
        var go = new GameObject("StreetCall_" + key);
        go.transform.SetParent(MapKit.Root, false);
        go.transform.position = at;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = false;
        s.spatialBlend = 1f;                          // fully 3D: it is somewhere, not everywhere
        s.rolloffMode = AudioRolloffMode.Linear;
        s.minDistance = 2.5f;
        s.maxDistance = 18f;
        s.dopplerLevel = 0f;
        s.volume = 0.9f;
        var c = go.AddComponent<StreetCall>();
        c.callKey = key;
        c.src = s;
        c.range = 18f;
        return c;
    }

    // Everything in the folder once, then the ones that belong to this voice: a line is called
    // microbus_01, tuktuk_02, traffic_01, and the part before the underscore picks the set.
    static List<AudioClip> pool;      // every line in the project, read once
    static AudioClip[] Load(string key)
    {
        AudioClip[] a;
        if (cache.TryGetValue(key, out a)) return a;
        if (pool == null)
        {
            // the street lines live in their own folder, but the project already keeps voice in
            // Resources/Audio, so both are read: whichever folder the files land in, they are found
            pool = new List<AudioClip>();
            pool.AddRange(Resources.LoadAll<AudioClip>("StreetCalls"));
            pool.AddRange(Resources.LoadAll<AudioClip>("Audio"));
        }
        var list = new List<AudioClip>();
        foreach (var c in pool)
            if (c != null && c.name.StartsWith(key + "_")) list.Add(c);
        a = list.ToArray();
        cache[key] = a;
        return a;
    }

    // A voice that belongs to the road itself: no vehicle of ours stands there, so it crosses the
    // street as it calls, from one end of the lane to the other, and comes back for the next line.
    public static StreetCall SpawnPatrol(string key, Vector3 a, Vector3 b)
    {
        var c = Spawn(key, a, 0f);
        c.patrolA = a; c.patrolB = b;
        c.minGap = 7f; c.maxGap = 17f;
        c.range = 26f;
        var src = c.GetComponent<AudioSource>();
        if (src != null) { src.minDistance = 3f; src.maxDistance = 26f; }
        return c;
    }

    void Start()
    {
        if (!all.Contains(this)) all.Add(this);
        lines = Load(callKey);
        if (src == null) src = GetComponent<AudioSource>();
        if (src != null) { src.maxDistance = range; src.minDistance = 2.5f; }
        // a stagger, so two vans on the same street do not shout in chorus
        next = Time.time + Random.Range(1f, 6f);
    }

    void OnDisable() { all.Remove(this); }

    void Update()
    {
        if (src == null) return;
        // a passing voice moves while it speaks, so it is never a sound hanging in one spot
        if (patrolB != patrolA && src.isPlaying)
        {
            float t = Mathf.Clamp01((Time.time - playStart) / Mathf.Max(0.5f, playLen));
            transform.position = Vector3.Lerp(patrolA, patrolB, t);
        }
        if (lines == null || lines.Length == 0) return;
        if (Time.time < next) return;
        var clip = lines[Random.Range(0, lines.Length)];
        if (clip == null) { next = Time.time + 5f; return; }
        src.clip = clip;
        playStart = Time.time; playLen = clip.length;
        if (patrolB != patrolA) transform.position = patrolA;
        src.Play();
        next = Time.time + clip.length + Random.Range(minGap, maxGap);
    }
}

// ============================================================ THE VEHICLES
// A microbus and a tuk-tuk built out of the same boxes everything else is built from: no new
// assets, batched with the map, and a real place for the call to come from. Both are built facing
// along +x, so a street running east-west just takes a position.
public static class StreetVehicles
{
    static void B(float xa, float xb, float ya, float yb, float za, float zb, string key, bool col = true)
    {
        MapKit.B(Mathf.Min(xa, xb), Mathf.Max(xa, xb), Mathf.Min(ya, yb), Mathf.Max(ya, yb),
                 Mathf.Min(za, zb), Mathf.Max(za, zb), key, col);
    }

    // A white Toyota Hiace sort of thing: the 14-seat microbus every Egyptian street runs on.
    public static void Microbus(float x, float z, string callKey = "microbus")
    {
        float L = 2.6f, W = 0.95f;              // half length, half width
        // the body, the roof, the stripe down the side
        B(x - L, x + L, 0.35f, 2.05f, z - W, z + W, "Trim#E8E6DE", true);
        B(x - L + 0.1f, x + L - 0.1f, 2.05f, 2.15f, z - W + 0.05f, z + W - 0.05f, "Trim#D8D6CE", false);
        B(x - L, x + L, 0.95f, 1.15f, z - W - 0.01f, z - W + 0.01f, "Trim#2E5B8A", false);
        B(x - L, x + L, 0.95f, 1.15f, z + W - 0.01f, z + W + 0.01f, "Trim#2E5B8A", false);
        // the windows: the windscreen, the side glass, the rear
        B(x + L - 0.06f, x + L, 1.15f, 1.95f, z - W + 0.12f, z + W - 0.12f, "Glass#22343D", false);
        for (int i = 0; i < 3; i++)
        {
            float wx = x - L + 0.35f + i * 1.55f;
            B(wx, wx + 1.25f, 1.20f, 1.90f, z - W - 0.02f, z - W + 0.02f, "Glass#22343D", false);
            B(wx, wx + 1.25f, 1.20f, 1.90f, z + W - 0.02f, z + W + 0.02f, "Glass#22343D", false);
        }
        B(x - L, x - L + 0.06f, 1.15f, 1.95f, z - W + 0.12f, z + W - 0.12f, "Glass#22343D", false);
        // the bumpers, the lights, the mirrors, and the roof rack the luggage rides on
        B(x + L, x + L + 0.12f, 0.45f, 0.75f, z - W, z + W, "Metal#8A8A80", true);
        B(x - L - 0.12f, x - L, 0.45f, 0.75f, z - W, z + W, "Metal#8A8A80", true);
        B(x + L, x + L + 0.04f, 0.80f, 1.05f, z - W + 0.10f, z - W + 0.45f, "Lamp#FFE8B0", false);
        B(x + L, x + L + 0.04f, 0.80f, 1.05f, z + W - 0.45f, z + W - 0.10f, "Lamp#FFE8B0", false);
        B(x + L - 0.45f, x + L - 0.30f, 1.55f, 1.80f, z + W, z + W + 0.16f, "Metal#6A6A60", false);
        B(x - L + 0.4f, x + L - 0.4f, 2.15f, 2.22f, z - W + 0.10f, z + W - 0.10f, "Metal#8A8A80", false);
        B(x - L + 0.5f, x - L + 1.6f, 2.22f, 2.55f, z - W + 0.15f, z + W - 0.15f, "Cloth#8A6A44", false);
        // four wheels
        for (int i = 0; i < 2; i++)
        {
            float wx = i == 0 ? x - L + 0.85f : x + L - 0.85f;
            B(wx - 0.35f, wx + 0.35f, 0f, 0.62f, z - W - 0.12f, z - W + 0.06f, "Dark#141210", false);
            B(wx - 0.35f, wx + 0.35f, 0f, 0.62f, z + W - 0.06f, z + W + 0.12f, "Dark#141210", false);
        }
        StreetCall.Spawn(callKey, new Vector3(x + L * 0.4f, 1.5f, z), 0f);
    }

    // A tuk-tuk: the three-wheeler that does the last two hundred metres of every trip.
    public static void Tuktuk(float x, float z, string callKey = "tuktuk")
    {
        float L = 1.35f, W = 0.65f;
        // the cab at the front, the passenger box at the back under its canopy
        B(x + 0.05f, x + L, 0.45f, 1.55f, z - W, z + W, "Trim#2E6B4A", true);
        B(x + L - 0.04f, x + L, 0.85f, 1.45f, z - W + 0.10f, z + W - 0.10f, "Glass#22343D", false);
        B(x - L, x + 0.05f, 0.45f, 1.25f, z - W, z + W, "Trim#2E6B4A", true);
        B(x - L, x + 0.10f, 1.25f, 1.35f, z - W - 0.06f, z + W + 0.06f, "Metal#3A3A34", false);
        // the canopy posts and its striped roof
        B(x - L, x + 0.05f, 1.35f, 1.75f, z - W, z - W + 0.05f, "Metal#6A6A60", false);
        B(x - L, x + 0.05f, 1.35f, 1.75f, z + W - 0.05f, z + W, "Metal#6A6A60", false);
        B(x - L - 0.05f, x + 0.10f, 1.75f, 1.82f, z - W - 0.08f, z + W + 0.08f, "Cloth#2E4A5A", false);
        B(x - L - 0.05f, x + 0.10f, 1.75f, 1.82f, z - W - 0.08f, z - W + 0.10f, "Cloth#C7C3B6", false);
        // the seat, the headlight, and the three wheels
        B(x - L + 0.10f, x - 0.05f, 0.45f, 0.60f, z - W + 0.08f, z + W - 0.08f, "Cloth#6B3A3A", false);
        B(x + L, x + L + 0.05f, 0.75f, 1.00f, z - 0.14f, z + 0.14f, "Lamp#FFE8B0", false);
        B(x + L - 0.45f, x + L - 0.05f, 0f, 0.55f, z - 0.12f, z + 0.12f, "Dark#141210", false);
        B(x - L + 0.30f, x - L + 0.62f, 0f, 0.50f, z - W - 0.10f, z - W + 0.04f, "Dark#141210", false);
        B(x - L + 0.30f, x - L + 0.62f, 0f, 0.50f, z + W - 0.04f, z + W + 0.10f, "Dark#141210", false);
        StreetCall.Spawn(callKey, new Vector3(x + 0.3f, 1.2f, z), 0f);
    }
}
