using UnityEngine;

// Police radio, as background.
//
// The police pack is not a squad: it never speaks to the player and it never carries an order. It is a
// radio somewhere down the street, so it is quiet, it is filtered like a radio, and it comes from a
// point away from the camera rather than from the player's own head.
//
// Nothing here needs a code change when the takes land: drop them in Resources/Audio/Radio and they are
// picked up on the next build. A folder with nothing in it logs once and stays silent, so a build with
// no radio pack still runs.
public static class RadioChatter
{
    // measured against the barks, which play at 1.0: this is a tenth of that, and the filter takes the
    // top and the bottom off on top of it, so it cannot be mistaken for a man of the player's squad
    const float Volume = 0.11f;
    const float MinGap = 14f;
    const float MaxGap = 34f;
    const float MinDist = 16f;
    const float MaxDist = 34f;

    static AudioClip[] clips;
    static bool loaded;
    static Host host;

    public static int Count { get { return clips != null ? clips.Length : 0; } }
    public static bool Ready { get { return clips != null && clips.Length > 0; } }

    public static void Build()
    {
        if (host != null) return;
        if (!loaded)
        {
            loaded = true;
            clips = Resources.LoadAll<AudioClip>("Audio/Radio");
            if (clips == null || clips.Length == 0)
            {
                clips = null;
                Debug.Log("RADIO: no takes in Resources/Audio/Radio, the street stays silent");
            }
            else
            {
                Debug.Log("RADIO: " + clips.Length + " takes loaded, volume " + Volume.ToString("F2")
                          + " filtered, " + MinGap + "-" + MaxGap + " s apart");
            }
        }
        var go = new GameObject("RadioChatter");
        Object.DontDestroyOnLoad(go);
        host = go.AddComponent<Host>();
    }

    public static void Clear() { loaded = false; clips = null; }

    static void Play()
    {
        if (!Ready) return;
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 p = cam.transform.position;
        // somewhere off to one side and out of sight, not at the player's feet
        float a = Random.Range(0f, Mathf.PI * 2f);
        float d = Random.Range(MinDist, MaxDist);
        Vector3 at = p + new Vector3(Mathf.Cos(a) * d, 1.6f, Mathf.Sin(a) * d);

        var go = new GameObject("Radio");
        go.transform.position = at;
        var src = go.AddComponent<AudioSource>();
        src.clip = clips[Random.Range(0, clips.Length)];
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = 4f;
        src.maxDistance = MaxDist + 8f;
        src.volume = Volume;
        src.dopplerLevel = 0f;
        src.pitch = Random.Range(0.97f, 1.03f);
        // a radio, not a man: no bottom, no top, and the squawk of a speaker
        var lp = go.AddComponent<AudioLowPassFilter>();
        lp.cutoffFrequency = 1900f;
        var hp = go.AddComponent<AudioHighPassFilter>();
        hp.cutoffFrequency = 420f;
        src.Play();
        Object.Destroy(go, src.clip.length + 0.2f);
    }

    class Host : MonoBehaviour
    {
        float next;
        void Start() { next = Time.time + Random.Range(4f, MinGap); }
        void Update()
        {
            if (!Ready) return;
            if (Time.time < next) return;
            next = Time.time + Random.Range(MinGap, MaxGap);
            Play();
        }
    }
}
