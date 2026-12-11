using UnityEngine;

// Police radio, as background.
//
// The police pack is not a squad: it never speaks to the player and it never carries an order. It is a
// radio somewhere down the street, so it is quiet, it is filtered like a radio, and it comes from a
// point away from the camera rather than from the player's own head.
//
// It also has to match the street it is heard on. A dispatch about a suspect on the run has no place in
// an empty alley with nobody around, and traffic from another district is a lie about where the player
// is standing. So the game pushes a small snapshot once a second (FpsGame.RadioScene) and this layer
// decides whether it speaks at all:
//
//   - nothing while a cutscene is playing: the story is not the street's business;
//   - nothing while he is alone inside a building: there is no set to hear;
//   - nothing when no police are on the map or near enough to own the radio;
//   - nothing when nothing is happening: a quiet street stays quiet.
//
// Takes can be tagged by file name to keep one map's traffic off another map's air:
//
//   radio_03.ogg                any map
//   radio_port_03.ogg           only where the map is PORT
//   radio_nightmarket_03.ogg    only on that map
//
// A tagged take never plays anywhere else, so a line that names a street cannot land in the wrong
// district. Nothing needs a code change when takes land: drop them in Resources/Audio/Radio and they
// are picked up on the next build. A folder with nothing in it logs once and stays silent, so a build
// with no radio pack still runs.
public static class RadioChatter
{
    // measured against the barks, which play at 1.0: this is a tenth of that, and the filter takes the
    // top and the bottom off on top of it, so it cannot be mistaken for a man of the player's squad
    const float Volume = 0.11f;
    const float MinGap = 14f;
    const float MaxGap = 34f;
    const float MinDist = 16f;
    const float MaxDist = 34f;
    // how far a police man can be and still be the one whose set this is
    const float PoliceRange = 70f;

    struct Take { public AudioClip clip; public string place; }

    static Take[] takes;
    static bool loaded;
    static Host host;

    // the scene, pushed by the game
    public static bool Hot, Police, AloneInside, Cinema;
    public static string Place = "";

    public static int Count { get { return takes != null ? takes.Length : 0; } }
    public static bool Ready { get { return takes != null && takes.Length > 0; } }

    // What the street is doing, once a second. hot = a fight is live near him, police = one of the
    // street police is alive and close enough for this to be their radio, aloneInside = a roof over his
    // head and no squad mate within earshot, cinema = a cutscene is playing, place = the map's name.
    public static void Scene(bool hot, bool police, bool aloneInside, bool cinema, string place)
    {
        Hot = hot; Police = police; AloneInside = aloneInside; Cinema = cinema; Place = place ?? "";
    }

    // why it is quiet, for the one log line: this is the answer to "why did I hear nothing"
    public static string Why()
    {
        if (Cinema) return "a cutscene is playing";
        if (AloneInside) return "he is alone inside";
        if (!Police) return "no police on this street";
        if (!Hot) return "nothing is happening";
        return "";
    }

    public static void Build()
    {
        if (host != null) return;
        if (!loaded)
        {
            loaded = true;
            var clips = Resources.LoadAll<AudioClip>("Audio/Radio");
            if (clips == null || clips.Length == 0)
            {
                takes = null;
                Debug.Log("RADIO: no takes in Resources/Audio/Radio, the street stays silent");
            }
            else
            {
                takes = new Take[clips.Length];
                for (int i = 0; i < clips.Length; i++)
                    takes[i] = new Take { clip = clips[i], place = TagOf(clips[i].name) };
                Debug.Log("RADIO: " + takes.Length + " takes loaded, volume " + Volume.ToString("F2")
                          + " filtered, " + MinGap + "-" + MaxGap + " s apart");
            }
        }
        var go = new GameObject("RadioChatter");
        Object.DontDestroyOnLoad(go);
        host = go.AddComponent<Host>();
    }

    public static void Clear() { loaded = false; takes = null; }

    // the map a take is tagged for, or "" for a take that belongs anywhere. The tag is any map name in
    // the file name, so radio_port_03 and radio_03_PORT both read as PORT.
    static string TagOf(string clipName)
    {
        if (string.IsNullOrEmpty(clipName)) return "";
        string n = clipName.ToLowerInvariant();
        for (int i = 0; i < Maps.All.Length; i++)
        {
            string m = Maps.All[i].name.ToLowerInvariant();
            if (m.Length < 3) continue;
            if (n.Contains(m)) return m;
        }
        return "";
    }

    static bool Fits(Take t)
    {
        if (string.IsNullOrEmpty(t.place)) return true;          // belongs anywhere
        return t.place == Place.ToLowerInvariant();
    }

    static void Play()
    {
        if (!Ready) return;
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 p = cam.transform.position;

        // pick a take that belongs on this map; a take tagged for another district is never used here
        int n = 0;
        for (int i = 0; i < takes.Length; i++) if (Fits(takes[i])) n++;
        if (n == 0)
        {
            Debug.Log("RADIO: no take belongs to " + Place + ", the street stays silent here");
            return;
        }
        int pick = Random.Range(0, n);
        AudioClip clip = null;
        for (int i = 0; i < takes.Length; i++)
        {
            if (!Fits(takes[i])) continue;
            if (pick-- == 0) { clip = takes[i].clip; break; }
        }
        if (clip == null) return;

        // somewhere off to one side and out of sight, not at the player's feet
        float a = Random.Range(0f, Mathf.PI * 2f);
        float d = Random.Range(MinDist, MaxDist);
        Vector3 at = p + new Vector3(Mathf.Cos(a) * d, 1.6f, Mathf.Sin(a) * d);

        var go = new GameObject("Radio");
        go.transform.position = at;
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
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
        Object.Destroy(go, clip.length + 0.2f);
    }

    class Host : MonoBehaviour
    {
        float next;
        bool said;
        void Start() { next = Time.time + Random.Range(4f, MinGap); }
        void Update()
        {
            if (!Ready) return;
            if (Time.time < next) return;
            // the scene can change inside a second, so a gated cycle comes back quickly instead of
            // waiting out a full gap and missing the fight it should have been part of
            if (Cinema || AloneInside || !Police || !Hot)
            {
                if (!said)
                {
                    said = true;
                    string w = Why();
                    if (w.Length > 0) Debug.Log("RADIO: quiet, " + w);
                }
                next = Time.time + 2f;
                return;
            }
            next = Time.time + Random.Range(MinGap, MaxGap);
            Play();
        }
    }
}
