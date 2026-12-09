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
