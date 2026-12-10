using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

// On-device diagnosis for "the screen freezes when the match starts". It answers, on the phone
// itself, the two questions that tell a slow frame apart from an exception:
//   1. is the frame still turning          -> the last frame's time and the worst of the last 10s
//   2. did something throw                 -> the exception's type and message, on screen
// It also keeps the first seconds after a match starts, frame by frame, in a file, and writes that
// file the moment an exception lands, so a screenshot of the box is enough to know which it was.
// Everything here is additive: it observes, it never changes what the game does.
// Delete this file and its calls when the build is healthy.
public static class BlackoutDiag
{
    public const int RingSize = 600;              // ~10s at 60fps
    static readonly float[] ring = new float[RingSize];
    static int ringAt;

    public static int UpdateTicks { get; private set; }   // frames Update has started
    public static int GuiTicks { get; private set; }      // OnGUI passes that started
    public static int PlayFrame { get; set; } = -1;       // the frame the match first played on
    public static int StepNo { get; private set; }        // the last marked step of the start path
    public static string StepLabel = "-";
    public static float LastMs { get; private set; }
    public static float WorstMs { get; private set; }
    // The worst frame of the whole run, with the state and the step it happened in. WORST10 answers
    // "is it slow now"; by the time he has taken the screenshot a freeze has already rolled out of
    // that window, so the run-wide number is the one that is still on the screen to be read.
    public static float HitchMs { get; private set; }
    public static int HitchCount { get; private set; }
    public static string HitchWhere = "-";
    static float hitchAt = -1000f;

    // The freeze is 3.3 s in one place, and the state it lands in does not name that place: a step that
    // runs before the state changes reports the state it started in. So the path itself is timed, step
    // by step, and the last five slow ones stay on the panel to be read off a screenshot.
    public const int SpanKeep = 5;
    public static readonly string[] SpanLines = new string[SpanKeep];
    public static int SpanShown { get; private set; }
    public static float SpanMinMs = 50f;

    public static float NowMs { get { return Time.realtimeSinceStartup * 1000f; } }
    public static string LastError { get; private set; }
    public static int ErrorCount { get; private set; }

    static string lastKey;
    static float lastWrite = -10f;
    static readonly List<string> lines = new List<string>();
    static StringBuilder window;
    static float windowUntil = -1f;
    static string windowTag;
    static bool flushed;

    // A numbered marker on the way through the start path. If the thread stops, the last number drawn
    // is the step it stopped in, which is the only way to name the line without a log viewer.
    public static void Step(int n, string label)
    {
        // an instrument that throws would take the very thing it is measuring down with it
        try { StepNo = n; StepLabel = label; } catch (Exception) { }
    }

    public static void UpdateTick() { UpdateTicks++; }
    public static void GuiTick() { GuiTicks++; }

    // once per frame, with the frame that just ended
    public static void Frame(float ms)
    {
        LastMs = ms;
        ring[ringAt] = ms;
        ringAt = (ringAt + 1) % RingSize;
        float w = 0f;
        for (int i = 0; i < RingSize; i++) if (ring[i] > w) w = ring[i];
        WorstMs = w;

        if (window != null)
        {
            window.Append("f").Append(Time.frameCount).Append(" t=").Append(Time.unscaledTime.ToString("F2"))
                  .Append(" ms=").Append(ms.ToString("F1")).Append('\n');
            if (Time.unscaledTime >= windowUntil) CloseWindow();
        }
    }

    // the first seconds after a match starts are the ones that matter
    public static void BeginWindow(string tag, float seconds)
    {
        window = new StringBuilder(8192);
        window.Append("== ").Append(tag).Append(" from frame ").Append(Time.frameCount).Append('\n');
        windowTag = tag;
        windowUntil = Time.unscaledTime + seconds;
        flushed = false;
    }

    static void CloseWindow()
    {
        if (window != null) lines.Add(window.ToString());
        window = null;
        Flush();
    }

    public static void Record(string where, string message)
    {
        string key = where + "|" + message;
        if (key == lastKey) { ErrorCount++; return; }   // the same throw every frame is one fact, not a thousand
        lastKey = key;
        LastError = where + ": " + message;
        ErrorCount++;
        lines.Add("!! " + LastError + "\n");
        Debug.LogError("DIAG " + LastError);
        Flush();
    }

    public static void Record(string where, Exception ex) { Record(where, ex == null ? "null" : ex.GetType().Name + ": " + ex.Message); }

    // a fact worth keeping that is not an error: a long frame, a state change, a copy that took a
    // second. Same file, same log, no exception formatting around it.
    public static void Note(string text)
    {
        lines.Add("-- " + text + "\n");
        Debug.LogWarning("DIAG " + text);
        Flush();
    }

    public static void Flush()
    {
        if (lines.Count == 0) return;
        if (Time.realtimeSinceStartup - lastWrite < 0.5f) return;
        lastWrite = Time.realtimeSinceStartup;
        var sb = new StringBuilder(16384);
        sb.Append("BLACKOUT diag  ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))
          .Append("  screen ").Append(Screen.width).Append('x').Append(Screen.height)
          .Append('\n');
        for (int i = 0; i < lines.Count; i++) sb.Append(lines[i]);
        lines.Clear();
        try { File.AppendAllText(Path.Combine(Application.persistentDataPath, "blackout-diag.txt"), sb.ToString()); }
        catch (Exception e) { Debug.LogWarning("DIAG: cannot write the file: " + e.Message); }
    }

    // one named duration, kept only if it was long enough to matter. Newest first, five deep.
    public static void Span(string name, float ms)
    {
        // an instrument that throws would take down the very thing it is measuring
        try
        {
            if (ms < SpanMinMs) return;
            for (int i = SpanKeep - 1; i > 0; i--) SpanLines[i] = SpanLines[i - 1];
            SpanLines[0] = "SPAN " + name + " " + Mathf.RoundToInt(ms) + "ms";
            if (SpanShown < SpanKeep) SpanShown++;
            Debug.LogWarning("DIAG " + SpanLines[0]);
        }
        catch (Exception) { }
    }

    public static string SpanLine(int i)
    {
        if (i >= 0 && i < SpanShown && SpanLines[i] != null) return SpanLines[i];
        if (i == 0) return "SPAN none over " + Mathf.RoundToInt(SpanMinMs) + "ms";
        return "";
    }

    public static void Hitch(float ms, string where)
    {
        // an instrument that throws would take down the very thing it is measuring
        try
        {
            HitchCount++;
            if (ms >= HitchMs) { HitchMs = ms; HitchWhere = where; hitchAt = Time.unscaledTime; }
        }
        catch (Exception) { }
    }

    public static string HitchLine()
    {
        if (HitchCount == 0) return "HITCH none yet";
        string w = HitchWhere ?? "-";
        if (w.Length > 20) w = w.Substring(0, 20);
        int ago = Mathf.Max(0, Mathf.RoundToInt(Time.unscaledTime - hitchAt));
        return "HITCH " + Mathf.RoundToInt(HitchMs) + "ms " + ago + "s " + HitchCount + "x " + w;
    }

    public static string FrameLine()
    {
        return "FRAME " + LastMs.ToString("F0") + "ms  WORST10 " + WorstMs.ToString("F0") + "ms";
    }

    public static string StepLine() { return "STEP " + StepNo + " " + StepLabel; }

    public static string TickLine()
    {
        return "U " + UpdateTicks + "  G " + GuiTicks + "  PLAY " + (PlayFrame < 0 ? "-" : PlayFrame.ToString());
    }

    public static string ErrorLine()
    {
        if (LastError == null) return null;
        string s = LastError;
        if (s.Length > 44) s = s.Substring(0, 44);
        return "ERR " + s + (ErrorCount > 1 ? " x" + ErrorCount : "");
    }
}
