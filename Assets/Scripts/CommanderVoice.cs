using UnityEngine;

// The commander on the radio: one voice, twenty-six recorded lines, and the discipline that keeps him
// from sounding like a machine or from stepping on the squad.
//
// Three rules live here rather than at the call sites:
//  - at least 6 s between his lines, longer than the squad's 3.5 s, because the two voices must not
//    trade places every two seconds;
//  - a line that arrives while he is still talking is dropped, never cut in. Half a shouted order is
//    worse than a missing one. The one exception is the calls that outrank everything else - a man
//    down, the last stand, the squad gone - which are allowed to interrupt a taunt;
//  - where the commander has two takes of the same call, the same take never plays twice in a row.
//
// The recordings are the twenty-six delivered files, renamed to their slots. Voice: synthetic, Piper,
// model en_GB-alba-medium (see CREDITS.md and CREDITS_AUDIO.txt for the two credit lines).
public static class CommanderVoice
{
    public enum Line
    {
        Contact = 0, OrderA = 1, OrderB = 2, Move = 3, Grenade = 4, HoldA = 5, HoldB = 6,
        Behind = 7, Flank = 8, ReloadPush = 9, Revive = 10, ManDown = 11, Losing = 12,
        Lockdown = 13, Burn = 14, SuppressA = 15, SuppressB = 16, Roof = 17, Rally = 18,
        TauntKill = 19, AloneA = 20, AloneB = 21, TauntFight = 22, LastA = 23, LastB = 24,
        LastStand = 25
    }

    const int Lines = 26;
    const string Folder = "Audio/CommanderVoices";

    // The slot names are the file names, so a re-recorded take lands in the right event with no code
    // change. The lettered pairs are the two takes of one call.
    static readonly string[] Slot =
    {
        "contact", "order_a", "order_b", "move", "grenade", "hold_a", "hold_b", "behind", "flank",
        "reload_push", "revive", "man_down", "losing", "lockdown", "burn", "suppress_a", "suppress_b",
        "roof", "rally", "taunt_kill", "alone_a", "alone_b", "taunt_fight", "last_a", "last_b",
        "last_stand"
    };

    // Measured on the files as delivered with ffmpeg volumedetect, each one's correction in dB against
    // -12.5 dB mean, so the whole set sits at one loudness and the files themselves are never touched.
    static readonly float[] Db =
    {
        2.2f, 1.4f, 0.1f, 0.4f, 1.3f, 0.7f, -0.5f, -0.4f, 0.7f, -0.4f, 1.6f, 0.2f, -0.2f, -0.5f,
        0.1f, -1.4f, -0.5f, -0.1f, -0.2f, -0.9f, -1.3f, -0.7f, 0.5f, 1.3f, -1.0f, -1.2f
    };

    const float MinGap = 6f;

    // He is a radio in a helmet and never the loudest thing in the mix: under the squad's 0.62 shelf,
    // because a commander giving orders over the man beside you reads as a mistake.
    const float BaseGain = 0.55f;

    static readonly AudioClip[] clips = new AudioClip[Lines];
    static AudioSource src;
    static AudioLowPassFilter lpF;
    static AudioDistortionFilter distF;
    static bool loaded;
    static float lastAt = -999f;
    static int lastPair = -1;
    // one pending line, never a queue that grows in a firefight
    static int queued = -1;
    static float queuedAt;

    // ---- the order lines -------------------------------------------------------------------
    // She talks about what her men are actually doing, so an order is raised on the frame the action
    // starts and dropped if it cannot be spoken while that action is still on screen. The budget is
    // what keeps her a commander and not a radio that never stops: one order every 12 s, never the
    // same slot twice in a row, and when two orders are true at once the one nearest the player wins,
    // because that is the one he can see.
    const float OrderGap = 12f;
    const float OrderLife = 2.5f;
    static int orderPending = -1;
    static float orderAt, orderDist = 1e9f;
    static int lastOrder = -1;

    // A critical call may interrupt a line already playing; nothing else may.
    static bool Critical(Line l)
    {
        return l == Line.ManDown || l == Line.Revive || l == Line.Losing || l == Line.Lockdown
            || l == Line.AloneA || l == Line.AloneB || l == Line.LastStand || l == Line.Grenade;
    }

    // The only thing that needs a frame update is the one deferred line, so it gets a component rather
    // than a second static clock threaded through the game's own update.
    class Ticker : MonoBehaviour { void Update() { CommanderVoice.Tick(); } }

    static void Ensure()
    {
        if (src == null)
        {
            var go = new GameObject("CommanderVoice");
            Object.DontDestroyOnLoad(go);
            src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            // 2D on purpose: he is talking to the player on the radio, not standing in the street
            src.spatialBlend = 0f;
            src.dopplerLevel = 0f;
            lpF = go.AddComponent<AudioLowPassFilter>();
            lpF.cutoffFrequency = 4200f;   // a touch darker than the squad set, the same radio further away
            distF = go.AddComponent<AudioDistortionFilter>();
            distF.distortionLevel = 0.06f;
            go.AddComponent<Ticker>();
        }
        if (loaded) return;
        loaded = true;
        int found = 0;
        for (int i = 0; i < Lines; i++)
        {
            clips[i] = Resources.Load<AudioClip>(Folder + "/" + Slot[i]);
            if (clips[i] != null) found++;
        }
        Debug.Log("COMMANDERVOICE: " + found + "/" + Lines + " lines in the tree");
    }

    static void Play(int i)
    {
        if (src == null || i < 0 || i >= Lines || clips[i] == null) return;
        src.clip = clips[i];
        src.volume = Mathf.Clamp01(FpsSettings.voice) * BaseGain * Mathf.Pow(10f, Db[i] / 20f);
        src.Play();
        lastAt = Time.time;
        queued = -1;
    }

    public static void Say(Line line)
    {
        Ensure();
        if (src == null) return;
        int i = (int)line;
        if (i < 0 || i >= Lines || clips[i] == null) return;
        bool crit = Critical(line);
        if (src.isPlaying && !crit) return;
        if (!crit && Time.time - lastAt < MinGap) return;
        Play(i);
    }

    // Two takes of the same call: play whichever he did not play last time.
    public static void SayEither(Line a, Line b)
    {
        Ensure();
        int pick = Pick(a, b);
        if (pick < 0) return;
        lastPair = pick;
        Say((Line)pick);
    }

    // A line that has to follow another one: the man-down call, then the squad-gone call two and a half
    // seconds later, instead of the second one being swallowed by the gap.
    public static void SaySoon(Line line, float delay)
    {
        Ensure();
        if (src == null || queued >= 0) return;
        int i = (int)line;
        if (i < 0 || i >= Lines || clips[i] == null) return;
        queued = i;
        queuedAt = Time.time + delay;
    }

    public static void SayEitherSoon(Line a, Line b, float delay)
    {
        Ensure();
        if (src == null || queued >= 0) return;
        int pick = Pick(a, b);
        if (pick < 0) return;
        lastPair = pick;
        queued = pick;
        queuedAt = Time.time + delay;
    }

    public static void Order(Line line, float distToPlayer)
    {
        Ensure();
        if (src == null) return;
        int i = (int)line;
        if (i < 0 || i >= Lines || clips[i] == null) return;
        if (i == lastOrder) return;                                  // never the same slot twice running
        if (orderPending >= 0 && distToPlayer >= orderDist) return;   // the nearer one wins
        orderPending = i; orderDist = distToPlayer; orderAt = Time.time;
    }

    public static void OrderEither(Line a, Line b, float distToPlayer)
    {
        Ensure();
        int pick = Pick(a, b);
        if (pick < 0) return;
        if (pick == lastOrder)
        {
            pick = pick == (int)a ? (int)b : (int)a;
            if (pick == lastOrder || clips[pick] == null) return;
        }
        if (orderPending >= 0 && distToPlayer >= orderDist) return;
        orderPending = pick; orderDist = distToPlayer; orderAt = Time.time;
    }

    static int Pick(Line a, Line b)
    {
        int ia = (int)a, ib = (int)b;
        if (ia < 0 || ia >= Lines || ib < 0 || ib >= Lines) return -1;
        bool aOk = clips[ia] != null, bOk = clips[ib] != null;
        if (!aOk && !bOk) return -1;
        if (!aOk) return ib;
        if (!bOk) return ia;
        return lastPair == ia ? ib : ia;
    }

    static void Tick()
    {
        if (orderPending >= 0)
        {
            // a stale order is worse than silence: the man has stopped doing it by the time she says it
            if (Time.time > orderAt + OrderLife) { orderPending = -1; orderDist = 1e9f; }
            else if (src != null && !src.isPlaying && Time.time - lastAt >= OrderGap)
            {
                lastOrder = orderPending;
                Play(orderPending);
                orderPending = -1; orderDist = 1e9f;
            }
        }
        if (queued < 0) return;
        if (Time.time < queuedAt) return;
        if (src == null || src.isPlaying) return;
        int q = queued;
        if (Time.time - lastAt < MinGap) { queuedAt = lastAt + MinGap; return; }
        Play(q);
    }
}
