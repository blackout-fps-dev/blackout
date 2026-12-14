using UnityEngine;

// PERF: the frame rate, measured on the phone and written down where it comes back from.
//
// "It stutters" is not a number and cannot be fixed. This keeps every frame's time in a rolling window
// and writes one line to the steps file every ten seconds: the map, how many men are alive, the average
// frame rate over the window, the 1% low, and the worst single frame. The same numbers go to logcat.
//
// The line is written to the file BlackoutDiag already keeps, which the game can hand to the system
// share sheet (Settings, ACCESS, SHARE THE LOG): Android 11 hides Android/data/<package> from every
// other app, so a file on disk is not a file he can send, and the share sheet is.
public static class PerfLog
{
    // five seconds at 60 fps, ten at 30: long enough for an average to mean something, short enough to
    // still be about the place he is standing in
    const int Window = 300;
    const float Every = 10f;

    static readonly float[] ms = new float[Window];
    static int at, count;
    static float sinceLine, sumMs, worstMs;
    static int frames;
    static int gcBase = -1;

    // the newest finished line, so a menu can show what was last measured
    public static string Last { get; private set; }

    public static void Frame(float frameMs, string map, string where, int men, int gui, int draws)
    {
        if (frameMs <= 0f) return;
        ms[at] = frameMs;
        at = (at + 1) % Window;
        if (count < Window) count++;
        frames++;
        sumMs += frameMs;
        if (frameMs > worstMs) worstMs = frameMs;
        sinceLine += frameMs * 0.001f;
        if (sinceLine < Every) return;

        float seconds = sinceLine;
        float avgMs = count > 0 ? Sum() / count : frameMs;
        float lowMs = Percentile(0.99f);
        int gc = System.GC.CollectionCount(0);
        int gcPerSec = gcBase < 0 ? 0 : Mathf.RoundToInt((gc - gcBase) / seconds);
        gcBase = gc;

        string line = "PERF map=" + (map ?? "-")
                    + " where=" + (where ?? "-")
                    + " men=" + men
                    + " hdr=" + FpsSettings.hdr
                    + " hdrOn=" + (Camera.main != null && Camera.main.allowHDR ? 1 : 0)
                    + " fps=" + (avgMs > 0f ? (1000f / avgMs).ToString("F1") : "-")
                    + " low1=" + (lowMs > 0f ? (1000f / lowMs).ToString("F1") : "-")
                    + " worst=" + Mathf.RoundToInt(worstMs) + "ms"
                    + " gc0=" + gcPerSec + "/s"
                    + " gui=" + gui + " dc=" + draws
                    + " frames=" + frames;
        Last = line;
        Debug.Log(line);
        try { BlackoutDiag.FileNote(line); } catch (System.Exception) { }

        // the window keeps rolling: this line describes the ten seconds that just ended, and the next
        // one describes the ten after it, so a run gives a series rather than one average over everything
        sinceLine = 0f; frames = 0; sumMs = 0f; worstMs = 0f;
    }

    static float Sum()
    {
        float s = 0f;
        for (int i = 0; i < count; i++) s += ms[i];
        return s;
    }

    // the frame time that only 1% of frames were worse than: the number that says "stutter" without
    // using the word. Sorted into a scratch array, which happens once every ten seconds, not per frame.
    static readonly float[] scratch = new float[Window];
    static float Percentile(float p)
    {
        if (count <= 0) return 0f;
        System.Array.Copy(ms, scratch, count);
        System.Array.Sort(scratch, 0, count);
        int i = Mathf.Clamp(Mathf.FloorToInt(count * p) - 1, 0, count - 1);
        return scratch[i];
    }
}
