using UnityEngine;

// Police radio, as background.
//
// The police pack is not a squad: it never speaks to the player and it never carries an order. It is a
// radio somewhere down the street, so it is quiet, it is filtered like a radio, and it comes from a
// point away from the camera rather than from the player's own head.
//
// Every take is tagged by what it says, because a line has to match the moment or it is a lie. The
// tags are in the file name:
//
//   radio_<kind>_<n>.ogg              kind is contact, kill, invest or perim
//   radio_<place>_<kind>_<n>.ogg      the same, tied to one map (radio_port_contact_02.ogg)
//
//   contact  someone is in the street with him        "Target located."  "Hold it right there."
//   kill     a man just went down                     "Target down."  "Priority one, target down."
//   invest   the shooting stopped, they are hunting   "Searching for suspect."  "We got a DB report."
//   perim    the fight is over and the street is clear "Clear, code 100."
//
// The game pushes the scene once a second and this layer decides whether it speaks at all:
//
//   - nothing while a cutscene is playing: the story is not the street's business;
//   - nothing while he is alone inside a building: there is no set to hear;
//   - nothing when no street police are alive and near enough to own the radio;
//   - nothing when nothing is happening;
//   - a search line never plays during a firefight, and a "target down" never plays without a kill.
//
// A take never repeats inside one scene: the set is cleared only when the scene itself changes kind.
// So the two "target down" takes cannot land back to back in the same fight.
//
// Nothing needs a code change when takes land: drop them in Resources/Audio/Radio with a kind in the
// name and they are picked up on the next build. A folder with nothing in it logs once and stays
// silent, so a build with no radio pack still runs.
public static class RadioChatter
{
    // measured against the barks, which play at 1.0: this is a tenth of that, and the filter takes the
    // top and the bottom off on top of it, so it cannot be mistaken for a man of the player's squad
    const float Volume = 0.11f;
    const float MinGap = 14f;
    const float MaxGap = 34f;
    const float MinDist = 16f;
    const float MaxDist = 34f;

    // kinds, in the order a scene passes through them
    public const int Contact = 0, Kill = 1, Invest = 2, Perim = 3;
    static readonly string[] KindTag = { "contact", "kill", "invest", "perim" };

    struct Take { public AudioClip clip; public string place; public int kind; }

    static Take[] takes;
    static bool loaded;
    static Host host;

    // the scene, pushed by the game once a second
    public static bool Police, AloneInside, Cinema;
    public static string Place = "";
    static float near = 999f, shot = 999f, kill = 999f;

    // which kind the last line was, and the takes already used in this scene
    static int sceneKind = -1;
    static readonly System.Collections.Generic.List<int> used = new System.Collections.Generic.List<int>();

    public static int Count { get { return takes != null ? takes.Length : 0; } }
    public static bool Ready { get { return takes != null && takes.Length > 0; } }

    // What the street is doing, once a second. near = distance to the closest living man on the other
    // side, shot = seconds since the last shot by anyone, kill = seconds since the last man went down.
    public static void Scene(bool police, bool aloneInside, bool cinema, string place,
        float enemyNear, float shotAge, float killAge)
    {
        Police = police; AloneInside = aloneInside; Cinema = cinema; Place = place ?? "";
        near = enemyNear; shot = shotAge; kill = killAge;
    }

    // the kind of line this moment calls for, or -1 when the street has nothing to say
    public static int KindFor()
    {
        if (kill < 8f) return Kill;                                  // a man just went down: that is the call
        if (near < 45f) return Contact;                              // someone is in the street with him
        if (shot > 20f && kill > 20f && near < 90f) return Invest;   // the shooting stopped, they are hunting
        if (shot >= 20f && shot < 120f && near > 60f) return Perim;  // the fight is over, the street is clear
        return -1;
    }

    // why it is quiet, for the one log line: the answer to "why did I hear nothing"
    public static string Why()
    {
        if (Cinema) return "a cutscene is playing";
        if (AloneInside) return "he is alone inside";
        if (!Police) return "no police on this street";
        int k = KindFor();
        if (k < 0) return "nothing the radio would be talking about";
        if (Pick(k) < 0) return "every " + KindTag[k] + " take has already played in this scene";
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
                int untagged = 0;
                for (int i = 0; i < clips.Length; i++)
                {
                    takes[i] = new Take { clip = clips[i], place = TagOf(clips[i].name), kind = KindOf(clips[i].name) };
                    if (takes[i].kind < 0) untagged++;
                }
                Debug.Log("RADIO: " + takes.Length + " takes loaded, volume " + Volume.ToString("F2")
                          + " filtered, " + MinGap + "-" + MaxGap + " s apart"
                          + (untagged > 0 ? ", " + untagged + " with no kind in the name (silent)" : ""));
            }
        }
        var go = new GameObject("RadioChatter");
        Object.DontDestroyOnLoad(go);
        host = go.AddComponent<Host>();
    }

    public static void Clear() { loaded = false; takes = null; sceneKind = -1; used.Clear(); }

    // the map a take is tagged for, or "" for a take that belongs anywhere. Any map name in the file
    // name does it, so radio_port_contact_02 and radio_contact_02_port both read as PORT.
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

    // which kind of line this take is. A name with no kind tag is never played: an untagged take is one
    // nobody has listened to, and guessing what it says is how the wrong line lands in the wrong scene.
    static int KindOf(string clipName)
    {
        if (string.IsNullOrEmpty(clipName)) return -1;
        string n = clipName.ToLowerInvariant();
        for (int k = 0; k < KindTag.Length; k++)
            if (n.Contains(KindTag[k])) return k;
        return -1;
    }

    static bool Fits(Take t)
    {
        if (t.kind < 0) return false;                            // no kind in the name: never played
        if (string.IsNullOrEmpty(t.place)) return true;           // belongs anywhere
        return t.place == Place.ToLowerInvariant();
    }

    // a take of this kind that has not already played in this scene, or -1
    static int Pick(int kind)
    {
        if (takes == null) return -1;
        int n = 0;
        for (int i = 0; i < takes.Length; i++)
            if (takes[i].kind == kind && Fits(takes[i]) && !used.Contains(i)) n++;
        if (n == 0) return -1;
        int pick = Random.Range(0, n);
        for (int i = 0; i < takes.Length; i++)
        {
            if (!(takes[i].kind == kind && Fits(takes[i]) && !used.Contains(i))) continue;
            if (pick-- == 0) return i;
        }
        return -1;
    }

    static void Play(int idx)
    {
        var cam = Camera.main;
        if (cam == null) return;
        var clip = takes[idx].clip;
        if (clip == null) return;
        Vector3 p = cam.transform.position;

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
            if (Cinema || AloneInside || !Police)
            {
                Note();
                next = Time.time + 2f;
                return;
            }
            int k = KindFor();
            if (k < 0)
            {
                sceneKind = -1; used.Clear();
                Note();
                next = Time.time + 2f;
                return;
            }
            // a new kind of scene starts a new set: the same take may come back, but never twice in
            // the same scene
            if (k != sceneKind) { sceneKind = k; used.Clear(); }
            int idx = Pick(k);
            if (idx < 0)
            {
                Note();
                next = Time.time + 2f;
                return;
            }
            said = false;
            used.Add(idx);
            Play(idx);
            next = Time.time + Random.Range(MinGap, MaxGap);
        }

        void Note()
        {
            if (said) return;
            said = true;
            string w = Why();
            if (w.Length > 0) Debug.Log("RADIO: quiet, " + w);
        }
    }
}
