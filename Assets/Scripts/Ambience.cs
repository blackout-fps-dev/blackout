using System.Collections.Generic;
using UnityEngine;

// The city behind the fight.
//
// The beds in Sfx are flat: wind outdoors, a room tone indoors, and neither of them is anywhere. A
// street reads as a place when a generator hums on a roof two blocks over and dies away behind a
// wall, so this is the part that has a position.
//
// Three rules keep it inside a phone's budget:
//  - the source list is a table, not code: a clip name, a position, a volume and a reach. Swapping a
//    file for a recording he sends later is one string, not a change to the system;
//  - only the nearest handful of sources are ever running, and the tier decides how many: two on the
//    weakest phone, four in the middle, eight at the top;
//  - occlusion is a slow tick. A line cast every half second, for the nearest six sources only, is
//    the difference between a wall sounding like a wall and a raycast per source per frame. Everything
//    further away is plain distance.
public static class Ambience
{
    public class Emitter
    {
        public string clip;
        public Vector3 pos;
        public float volume = 0.3f;
        public float reach = 30f;
        public AudioSource src;
        public AudioLowPassFilter lp;
        public bool occluded;
    }

    static readonly List<Emitter> emitters = new List<Emitter>();
    static Host host;
    static int cap = 4;
    static float tick;
    static bool built;

    // the sea: one line on the map and a span over which it fades, so the roar follows the player
    static bool shoreSet;
    static float shoreZ, shoreSpan = 60f;
    static float shoreVolume = 0.35f;
    static AudioSource shoreSrc;

    public static void AddLoop(string clip, Vector3 pos, float volume, float reach)
    {
        if (string.IsNullOrEmpty(clip)) return;
        emitters.Add(new Emitter { clip = clip, pos = pos, volume = volume, reach = reach });
    }

    public static void SetShore(float z, float span, float volume)
    {
        shoreSet = true; shoreZ = z; shoreSpan = Mathf.Max(1f, span); shoreVolume = volume;
    }

    public static void Clear()
    {
        emitters.Clear();
        shoreSet = false;
        built = false;
        distant.Clear();
        flashHas = false;
    }

    // ---- THE BATTLE BEYOND THE STREET HE IS IN.
    //
    // The fight has to read as one street inside a bigger one, and that is not more soldiers on the
    // screen: it is a firefight two blocks over that swells and dies, and the crack of it arriving a
    // third of a second after the flash because sound is slow and light is not. Three of those run at
    // once, at 70-140 m, each on its own clock, in bursts of three to nine rounds.
    //
    // Nothing new has to be recorded: the clip is the far rifle take the intro already uses.
    public class Distant
    {
        public Vector3 pos;
        public float next;      // when this fight starts its next burst
        public int left;        // rounds still to come in the burst
        public float gap;       // seconds to the next round of the burst
        public float vol;
        public int src;
    }

    static readonly List<Distant> distant = new List<Distant>();
    static AudioSource[] farSrc;
    static readonly List<float[]> pend = new List<float[]>();   // x,y,z,when,volume - the sound in flight
    public static bool flashHas;
    public static Vector3 flashPos;
    static AudioClip farClip;

    // The light is not Ambience's to draw - the glow pool lives in the game - so a flash is left here
    // for whoever is drawing this frame and taken once.
    public static bool TakeFlash(out Vector3 at)
    {
        at = flashPos;
        if (!flashHas) return false;
        flashHas = false;
        return true;
    }

    static void SeedDistant(Vector3 p)
    {
        distant.Clear();
        for (int i = 0; i < 3; i++)
            distant.Add(new Distant { next = Random.Range(1.5f, 9f) + i * 2.5f, left = 0, gap = 0f, pos = p });
    }

    static void DistantTick(float dt, Vector3 p)
    {
        if (distant.Count == 0) SeedDistant(p);
        for (int i = 0; i < distant.Count; i++)
        {
            var f = distant[i];
            if (f.left > 0)
            {
                f.gap -= dt;
                if (f.gap <= 0f)
                {
                    f.left--;
                    f.gap = Random.Range(0.09f, 0.30f);
                    Fire(f.pos, f.vol);
                }
                continue;
            }
            f.next -= dt;
            if (f.next > 0f) continue;
            // a burst is aimed somewhere off the street he is standing in, never on top of him
            float ang = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            float dist = Random.Range(70f, 140f);
            f.pos = p + new Vector3(Mathf.Cos(ang) * dist, Random.Range(3f, 10f), Mathf.Sin(ang) * dist);
            f.vol = Random.Range(0.30f, 0.46f);
            f.left = Random.Range(3, 10);
            f.gap = 0f;
            // and then quiet for a while, so it ebbs instead of running like a metronome
            f.next = Random.value < 0.3f ? Random.Range(11f, 24f) : Random.Range(3.5f, 10f);
        }
        // the sound already in the air arrives when it arrives
        for (int i = pend.Count - 1; i >= 0; i--)
        {
            var q = pend[i];
            q[3] -= dt;
            if (q[3] > 0f) continue;
            PlayFar(new Vector3(q[0], q[1], q[2]), q[4]);
            pend.RemoveAt(i);
        }
    }

    static void Fire(Vector3 at, float vol)
    {
        // the flash is now; the report is however far away the fight is, at 343 m/s
        flashHas = true; flashPos = at;
        float d = Vector3.Distance(at, Camera.main != null ? Camera.main.transform.position : at);
        pend.Add(new float[] { at.x, at.y, at.z, Mathf.Clamp(d / 343f, 0.05f, 0.6f), vol });
    }

    static void PlayFar(Vector3 at, float vol)
    {
        if (farSrc == null) return;
        for (int i = 0; i < farSrc.Length; i++)
        {
            var s = farSrc[i];
            if (s == null || s.isPlaying) continue;
            s.transform.position = at;
            s.PlayOneShot(farClip, vol);
            return;
        }
    }

    public static void Build()
    {
        cap = Look.Tier <= 0 ? 2 : Look.Tier >= 2 ? 8 : 4;
        if (host == null)
        {
            var go = new GameObject("Ambience");
            Object.DontDestroyOnLoad(go);
            host = go.AddComponent<Host>();
        }
        host.Rebuild();
        built = true;
    }

    public static int Live { get { int n = 0; for (int i = 0; i < emitters.Count; i++) if (emitters[i].src != null) n++; return n; } }
    public static int Count { get { return emitters.Count; } }

    // The host owns the tick so nothing in the game has to call it.
    class Host : MonoBehaviour
    {
        public void Rebuild()
        {
            for (int i = 0; i < emitters.Count; i++)
            {
                var e = emitters[i];
                if (e.src != null) continue;
                var clip = Resources.Load<AudioClip>("Audio/Amb/" + e.clip);
                if (clip == null) continue;
                var go = new GameObject("Amb_" + e.clip);
                go.transform.SetParent(transform, false);
                go.transform.position = e.pos;
                var s = go.AddComponent<AudioSource>();
                s.clip = clip; s.loop = true; s.playOnAwake = false;
                s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 2f; s.maxDistance = e.reach;
                s.volume = e.volume;
                s.dopplerLevel = 0f;
                e.src = s;
                e.lp = go.AddComponent<AudioLowPassFilter>();
                e.lp.cutoffFrequency = 22000f;
                e.lp.enabled = false;
            }
            if (farSrc == null)
            {
                farClip = Resources.Load<AudioClip>("Audio/gun_rifle_far");
                if (farClip != null)
                {
                    farSrc = new AudioSource[3];
                    for (int i = 0; i < farSrc.Length; i++)
                    {
                        var go = new GameObject("Far_" + i);
                        go.transform.SetParent(transform, false);
                        var s = go.AddComponent<AudioSource>();
                        s.clip = farClip; s.playOnAwake = false;
                        s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear;
                        s.minDistance = 40f; s.maxDistance = 260f; s.dopplerLevel = 0f;
                        farSrc[i] = s;
                    }
                }
            }
            if (shoreSet && shoreSrc == null)
            {
                var clip = Resources.Load<AudioClip>("Audio/Amb/amb_sea");
                if (clip != null)
                {
                    var go = new GameObject("Amb_Sea");
                    go.transform.SetParent(transform, false);
                    var s = go.AddComponent<AudioSource>();
                    s.clip = clip; s.loop = true; s.playOnAwake = false;
                    s.spatialBlend = 0f; s.volume = 0f;
                    s.Play();
                    shoreSrc = s;
                }
            }
        }

        void Update()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 p = cam.transform.position;

            // distance culling: a source further than its reach is stopped, not played at zero volume
            int running = 0;
            for (int i = 0; i < emitters.Count; i++)
            {
                var e = emitters[i];
                if (e.src == null) continue;
                float d = Vector3.Distance(p, e.pos);
                bool want = d <= e.reach && running < cap;
                if (want && !e.src.isPlaying) e.src.Play();
                if (!want && e.src.isPlaying) e.src.Pause();
                if (want) running++;
            }

            if (shoreSrc != null)
            {
                float k = Mathf.Clamp01(1f - Mathf.Abs(p.z - shoreZ) / shoreSpan);
                shoreSrc.volume = Mathf.MoveTowards(shoreSrc.volume, k * k * shoreVolume, Time.unscaledDeltaTime * 0.5f);
            }

            DistantTick(Time.unscaledDeltaTime, p);

            // the slow tick: half a second, nearest six, nothing else pays for a raycast
            tick -= Time.unscaledDeltaTime;
            if (tick > 0f) return;
            tick = 0.5f;
            int done = 0;
            for (int i = 0; i < emitters.Count && done < 6; i++)
            {
                var e = emitters[i];
                if (e.src == null || !e.src.isPlaying) continue;
                done++;
                bool blocked = Physics.Linecast(p, e.pos, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore);
                if (blocked != e.occluded)
                {
                    e.occluded = blocked;
                    e.lp.enabled = blocked;
                    e.lp.cutoffFrequency = 800f;
                    e.src.volume = e.volume * (blocked ? 0.65f : 1f);
                }
            }
        }
    }
}
