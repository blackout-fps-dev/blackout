using UnityEngine;

// The numbers, on his phone, because nobody on this side can hold the device.
//
// The only phone that matters is the one we cannot touch, so the game reports on itself: frames a
// second and the frame in milliseconds, both smoothed over about half a second so the readout does
// not flicker faster than it can be read, memory and the managed heap, and the draw calls and the
// triangles, because the city is where the risk is.
//
// It costs almost nothing: one subtraction per frame, and the expensive reads (memory, the counters)
// happen twice a second. It is OFF by default: every build that reaches him is a build he plays, and a
// row of numbers over the game is not part of the game. The top left corner tap turns it on for a
// recording, and the same tap turns it off again.
public static class PerfOverlay
{
    public static bool On = false;
    // one line for whatever the build needs measured that has no home of its own; the enemy gun fit uses it
    public static string Extra = "-";

    // 0 the city alone, 1 the city with enemies, 2 everything. The point of the switch is that he can
    // stand in one place, change it, and read three numbers instead of waiting twenty minutes for a
    // build to tell us which part is heavy.
    public static int LoadMode = 2;
    public static bool DestructionOn = true;

    public static float Fps { get; private set; }
    public static float Ms { get; private set; }
    public static long MemMb { get; private set; }
    public static long HeapMb { get; private set; }
    public static long Triangles { get; private set; }

    public static string LoadName
    {
        get { return LoadMode <= 0 ? "CITY ONLY" : LoadMode == 1 ? "CITY + ENEMIES" : "EVERYTHING"; }
    }

    static float slow;
    static Unity.Profiling.ProfilerRecorder tris;
    static bool triedTris;

    public static void CycleLoad()
    {
        LoadMode = (LoadMode + 1) % 3;
        DestructionOn = LoadMode >= 2;
    }

    public static void Sample(float dt)
    {
        if (dt <= 0.0001f) return;
        // a half second of memory: this is what makes the readout steady enough to read on a phone
        float k = 1f - Mathf.Exp(-dt / 0.5f);
        float inst = 1f / dt;
        Fps = Fps <= 0f ? inst : Mathf.Lerp(Fps, inst, k);
        Ms = 1000f / Mathf.Max(0.0001f, Fps);

        slow -= dt;
        if (slow > 0f) return;
        slow = 0.5f;
        try
        {
            MemMb = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024);
            HeapMb = UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong() / (1024 * 1024);
        }
        catch (System.Exception) { }
        if (!triedTris)
        {
            triedTris = true;
            try { tris = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Triangles Count"); }
            catch (System.Exception e) { Debug.LogWarning("PERF: triangle counter unavailable: " + e.Message); }
        }
        if (tris.Valid) Triangles = tris.LastValue;
    }
}
