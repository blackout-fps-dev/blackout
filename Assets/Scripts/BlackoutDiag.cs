using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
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

    // ---- the step log, for a main thread that stops instead of stalling.
    // A SPAN only prints when the call returns, so a thread that never comes back leaves nothing. Every
    // step is therefore written to a file as it happens; a watchdog thread notices that the main thread
    // has stopped beating and writes the step it stopped in; and the next launch reads the tail of that
    // file and draws it on the probe panel, which is the only way a log leaves his phone.
    public static string LastStep = "-";
    // Two counters, because a main thread that is alive while the picture is dead is a different bug
    // from a main thread that has stopped: Update runs before the draw, the end-of-frame step runs
    // after it. If Update climbs and this one does not, the wait is in the render side, not in the code.
    public static int UpdateBeats;
    public static int FrameEndBeats;
    static readonly object fileLock = new object();
    static int lastBeat = Environment.TickCount;
    static bool watchdogOn;
    static float traceUntil = -1f;
    static readonly List<string> prevRun = new List<string>();

    // Application.persistentDataPath is a player-loop API and the watchdog reads this path from its
    // own thread. Reading it there threw, and the catch around the write swallowed the failure, so the
    // STALLED line could be missing from the only log that can be read off the phone. Both paths are
    // cached on the main thread at StartWatchdog, before the thread exists.
    static string stepsPath, diagPath;
    static string StepsPath
    {
        get
        {
            if (stepsPath == null) stepsPath = Path.Combine(Application.persistentDataPath, "blackout-steps.txt");
            return stepsPath;
        }
    }
    static string DiagPath
    {
        get
        {
            if (diagPath == null) diagPath = Path.Combine(Application.persistentDataPath, "blackout-diag.txt");
            return diagPath;
        }
    }

    // the main thread says it is alive; the watchdog reads the clock, not Time, because Time is not
    // legal off the main thread
    public static void Beat() { UpdateBeats++; lastBeat = Environment.TickCount; }

    public static void EndOfFrameBeat() { FrameEndBeats++; }

    public static void TraceOn(float seconds) { traceUntil = Time.realtimeSinceStartup + seconds; }

    static void Append(string text)
    {
        try { lock (fileLock) File.AppendAllText(StepsPath, DateTime.Now.ToString("HH:mm:ss.fff") + " " + text + "\n"); }
        catch (Exception) { }
    }

    public static void StepLog(string text)
    {
        try { LastStep = text; } catch (Exception) { }
        try { if (Time.realtimeSinceStartup > traceUntil) return; } catch (Exception) { return; }
        Append(text);
    }

    // THE LOG HAS TO BE SENDABLE FROM INSIDE THE GAME. On Android 11 and later Android/data/<package> is
    // hidden from every other app, so the file this writes cannot be reached with a file manager: the
    // player has no PC and no path. This returns the tail of both files as one string for the share sheet.
    public static string Tail(int lines)
    {
        var sb = new System.Text.StringBuilder();
        try
        {
            sb.Append("BLACKOUT ").Append(Application.version).Append(" steps, last ").Append(lines).Append(" lines\n");
            if (File.Exists(StepsPath))
            {
                var l = File.ReadAllLines(StepsPath);
                // THE BOOT IS THE PART THAT ANSWERS THE QUESTION, AND THE TAIL IS WHAT HE PRESSES THE
                // BUTTON DURING. The first share was the last 1200 lines, which by then was nothing but
                // "gui enter Settings" repeats: the rig builds at boot and had scrolled out long before.
                // So the head is always included, with the tail after it, and the join says where the
                // cut is so nobody reads a jump in time as a gap in the run.
                int head = Mathf.Min(400, l.Length);
                for (int i = 0; i < head; i++) sb.Append(l[i]).Append('\n');
                int from = Mathf.Max(head, l.Length - lines);
                if (from > head) sb.Append("--- ").Append(from - head).Append(" lines skipped ---\n");
                for (int i = from; i < l.Length; i++) sb.Append(l[i]).Append('\n');
            }
            else sb.Append("no steps file at ").Append(StepsPath).Append('\n');
            if (File.Exists(DiagPath))
            {
                var d = File.ReadAllText(DiagPath);
                if (d.Length > 6000) d = d.Substring(d.Length - 6000);
                sb.Append("\n--- diag ---\n").Append(d);
            }
        }
        catch (System.Exception e) { sb.Append("log read failed: ").Append(e.Message); }
        return sb.ToString();
    }

    // read before the file is truncated for this run
    public static void LoadPrevRun()
    {
        try
        {
            if (!File.Exists(StepsPath)) return;
            string all = File.ReadAllText(StepsPath);
            // 24 lines, not 12: a run that reaches the match has more than twelve facts in it, and the
            // tail that was being shown ended before the interesting part had even started
            if (all.Length > 14000) all = all.Substring(all.Length - 14000);
            string[] l = all.Split('\n');
            for (int i = Mathf.Max(0, l.Length - 24); i < l.Length; i++)
                if (l[i].Trim().Length > 0) prevRun.Add(l[i].Trim());
        }
        catch (Exception) { }
    }

    public static int PrevRunCount { get { return prevRun.Count; } }

    public static string PrevRunLine(int i)
    {
        if (i < 0 || i >= prevRun.Count) return "";
        // The line is handed over whole. Cutting it at a fixed width split a number in half, and half a
        // number reads as a different number: the panel wraps it onto more lines instead of losing it.
        return prevRun[i];
    }

    // The tail of the previous run, wrapped to the panel's width instead of cut. Cached, because the
    // previous run's lines never change while this run is going: it is wrapped once and handed out.
    static string[] prevWrap;
    static int prevWrapCount = -1, prevWrapWidth = -1;

    public static string[] PrevRunWrapped(int width)
    {
        if (width < 8) width = 8;
        if (prevWrap != null && prevWrapCount == prevRun.Count && prevWrapWidth == width) return prevWrap;
        var outp = new List<string>();
        for (int i = 0; i < prevRun.Count; i++)
        {
            var w = Wrap(prevRun[i], width);
            for (int k = 0; k < w.Count; k++)
                // a continuation is indented, so the start of each entry is still visible in the block
                outp.Add(k == 0 ? w[k] : "  " + w[k]);
        }
        prevWrap = outp.ToArray(); prevWrapCount = prevRun.Count; prevWrapWidth = width;
        return prevWrap;
    }

    // Greedy word wrap: break at a space, and break inside a word only when the word itself is longer
    // than the line, so a key=value pair stays in one piece wherever it can.
    public static List<string> Wrap(string s, int width)
    {
        var res = new List<string>();
        if (string.IsNullOrEmpty(s)) { res.Add(""); return res; }
        s = s.Replace("\t", " ");
        int at = 0;
        while (at < s.Length)
        {
            if (s.Length - at <= width) { res.Add(s.Substring(at)); break; }
            int cut = -1;
            for (int i = at + width; i > at; i--)
                if (s[i] == ' ') { cut = i; break; }
            if (cut <= at)
            {
                // one word longer than the whole line: breaking it beats losing its end
                cut = at + width;
                res.Add(s.Substring(at, cut - at));
                at = cut;
            }
            else
            {
                res.Add(s.Substring(at, cut - at));
                at = cut + 1;
            }
        }
        if (res.Count == 0) res.Add("");
        return res;
    }

    public static void StartWatchdog()
    {
        // prime both paths here, on the main thread, before the watchdog thread is started
        var stepsPrimed = StepsPath; var diagPrimed = DiagPath;
        try { File.WriteAllText(stepsPrimed, "== run " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ==\n"); } catch (Exception) { }
        if (watchdogOn) return;
        watchdogOn = true;
        var th = new Thread(() =>
        {
            while (true)
            {
                Thread.Sleep(700);
                try
                {
                    int gap = Environment.TickCount - lastBeat;
                    if (gap < 2500) continue;
                    Append("!! STALLED " + gap + "ms in [" + LastStep + "] U=" + UpdateBeats + " E=" + FrameEndBeats);
                    while (Environment.TickCount - lastBeat > 2500) Thread.Sleep(1000);
                    Append("-- main thread back");
                }
                catch (Exception) { }
            }
        });
        th.IsBackground = true;
        th.Name = "blackout-watchdog";
        th.Start();
    }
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
        // The numbered marks used to live in the overlay only, so a run that froze showed the number
        // on screen and nothing in the file. They go in the file too now, while the trace is on.
        try { if (Time.realtimeSinceStartup <= traceUntil) Append("step " + n + " " + label); } catch (Exception) { }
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
        // the diag file never leaves the phone: this file does, so a caught exception has to land in
        // both. Until now an exception was silent in the only log that can be read back.
        Append("!! " + LastError);
        Flush();
    }

    public static void Record(string where, Exception ex)
    {
        string msg = ex == null ? "null" : ex.GetType().Name + ": " + ex.Message;
        // the panel cuts the message to 44 characters and the log never leaves the phone, so the stack
        // goes to the steps file. Only the first time a given throw is seen: a throw every frame would
        // otherwise fill the file with the same fourteen lines.
        bool fresh = (where + "|" + msg) != lastKey;
        Record(where, msg);
        if (!fresh || ex == null) return;
        Append("!! at " + where + " " + ex.GetType().Name);
        string st = ex.StackTrace;
        if (!string.IsNullOrEmpty(st))
        {
            string[] sl = st.Split('\n');
            for (int i = 0; i < sl.Length && i < 14; i++) Append("   " + sl[i].Trim());
        }
        if (ex.InnerException != null) Append("   inner " + ex.InnerException.GetType().Name + ": " + ex.InnerException.Message);
        Flush();
    }

    // A start that failed is the one failure that looks like nothing happened: the exception was caught
    // inside the start path, the state never changed, the menu stayed on screen and the only trace was a
    // line the panel cuts to 44 characters. This writes the whole thing - the step the start path had
    // reached, the type, the entire message, the stack and the inner exception - and says it on the
    // screen, so a press that does nothing can be read instead of guessed at.
    public static string StartFail { get; private set; }

    // a new attempt starts clean: the old message would otherwise sit there after a start that worked
    public static void ClearStartFail() { StartFail = null; }

    public static void StartFailed(string where, Exception ex)
    {
        string head = "STARTFAIL " + where + " step " + StepNo + " [" + StepLabel + "] at "
                    + Mathf.RoundToInt(NowMs) + "ms";
        string type = ex == null ? "no exception object" : ex.GetType().Name;
        string msg = ex == null ? "none" : (ex.Message ?? "");
        string[] ml = msg.Split('\n');
        Append(head);
        Append("STARTFAIL type " + type);
        for (int i = 0; i < ml.Length && i < 10; i++) Append("STARTFAIL msg " + ml[i]);
        if (ex != null)
        {
            string st = ex.StackTrace;
            if (!string.IsNullOrEmpty(st))
            {
                string[] sl = st.Split('\n');
                for (int i = 0; i < sl.Length && i < 14; i++) Append("STARTFAIL at " + sl[i].Trim());
            }
            if (ex.InnerException != null)
            {
                Append("STARTFAIL inner " + ex.InnerException.GetType().Name + ": " + ex.InnerException.Message);
                string it = ex.InnerException.StackTrace;
                if (!string.IsNullOrEmpty(it))
                {
                    string[] il = it.Split('\n');
                    for (int i = 0; i < il.Length && i < 8; i++) Append("STARTFAIL inner at " + il[i].Trim());
                }
            }
        }
        Flush();
        LastError = where + ": " + type + ": " + msg;
        ErrorCount++;
        lines.Add("!! " + LastError + "\n");
        Debug.LogError("STARTFAIL " + head + " " + type + ": " + msg
                       + (ex != null && !string.IsNullOrEmpty(ex.StackTrace) ? "\n" + ex.StackTrace : ""));
        // what the panel shows: the step, the type, and the first two lines of the message
        var sb = new StringBuilder();
        sb.Append("START FAILED step ").Append(StepNo).Append(" [").Append(StepLabel).Append("] ").Append(type).Append(": ");
        for (int i = 0; i < ml.Length && i < 2; i++) { if (i > 0) sb.Append(' '); sb.Append(ml[i]); }
        // 34 characters: the same text is drawn on the probe at font 10 and across the screen at a
        // readable size, and this is the width that fits both without a second wrap
        var wl = Wrap(sb.ToString(), 34);
        var shown = new StringBuilder();
        for (int i = 0; i < wl.Count && i < 6; i++) { if (i > 0) shown.Append('\n'); shown.Append(wl[i]); }
        StartFail = shown.ToString();
    }

    // a fact worth keeping that is not an error: a long frame, a state change, a copy that took a
    // second. Same file, same log, no exception formatting around it.
    // a line written to the steps file whatever the trace window says: the beat lines use this, so a
    // frame that stopped is still described after the window has expired
    public static void FileNote(string text) { Append(text); }

    public static void Note(string text)
    {
        lines.Add("-- " + text + "\n");
        Append("-- " + text);
        Debug.LogWarning("DIAG " + text);
        Flush();
    }

    public static void Flush()
    {
        if (lines.Count == 0) return;
        // No debounce: this used to skip every write inside half a second of the last one, so a run
        // that ended right after a record kept its last lines in memory and never wrote them. The
        // lines only accumulate on real events, so the writes are as rare as those are.
        lastWrite = Time.realtimeSinceStartup;
        var sb = new StringBuilder(16384);
        sb.Append("BLACKOUT diag  ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))
          .Append("  screen ").Append(Screen.width).Append('x').Append(Screen.height)
          .Append('\n');
        for (int i = 0; i < lines.Count; i++) sb.Append(lines[i]);
        lines.Clear();
        try { File.AppendAllText(DiagPath, sb.ToString()); }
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
            // the panel keeps five of these; the file keeps the ones long enough to be the freeze, so
            // a run that never gets a screenshot still says which step took the time
            if (ms >= SpanFileMs) Append(SpanLines[0]);
        }
        catch (Exception) { }
    }

    public static string SpanLine(int i)
    {
        if (i >= 0 && i < SpanShown && SpanLines[i] != null) return SpanLines[i];
        if (i == 0) return "SPAN none over " + Mathf.RoundToInt(SpanMinMs) + "ms";
        return "";
    }

    // ---- per-frame timers, fixed slots, five second window ----------------------------------
    // A SPAN is a shifting list of whichever five calls were slowest, so it cannot answer "how long
    // does the enemy update take, on average, every frame". These five slots have fixed names, and each
    // one keeps a five second history in 200 ms buckets: the average over the last five seconds, the
    // worst single frame inside them, and how many frames that average is over. A single frame that
    // goes over the line gets its own line in the file as well, because an average hides the one frame
    // that froze the picture.
    public const int FrameTimerCount = 5;
    public const float FrameTimerFileMs = 6f;   // 6 ms of a 40 ms frame is a sixth of it
    const int FrameTimerBuckets = 25;           // 25 x 200 ms = the last five seconds
    const float FrameTimerBucketSec = 0.2f;
    public static readonly string[] FrameTimerNames = new string[FrameTimerCount];
    static readonly float[] ftSum = new float[FrameTimerCount * FrameTimerBuckets];
    static readonly int[] ftN = new int[FrameTimerCount * FrameTimerBuckets];
    static readonly float[] ftPeak = new float[FrameTimerCount * FrameTimerBuckets];
    static readonly float[] ftAvg = new float[FrameTimerCount];
    static readonly float[] ftWorst = new float[FrameTimerCount];
    static readonly int[] ftCount = new int[FrameTimerCount];
    static int ftHead;
    static float ftBucketStart, ftNextReport;
    static bool ftStarted;

    // roll the window forward to now, clearing the buckets the clock has moved past
    static void FtAdvance(float now)
    {
        if (!ftStarted) { ftStarted = true; ftBucketStart = now; ftNextReport = now + 5f; return; }
        int steps = (int)((now - ftBucketStart) / FrameTimerBucketSec);
        if (steps <= 0) return;
        if (steps > FrameTimerBuckets) steps = FrameTimerBuckets;
        for (int s = 0; s < steps; s++)
        {
            ftHead = (ftHead + 1) % FrameTimerBuckets;
            for (int slot = 0; slot < FrameTimerCount; slot++)
            {
                int idx = slot * FrameTimerBuckets + ftHead;
                ftSum[idx] = 0f; ftN[idx] = 0; ftPeak[idx] = 0f;
            }
        }
        ftBucketStart += steps * FrameTimerBucketSec;
    }

    static void FtRoll(int slot)
    {
        float sum = 0f, peak = 0f;
        int n = 0;
        int baseIdx = slot * FrameTimerBuckets;
        for (int b = 0; b < FrameTimerBuckets; b++)
        {
            int idx = baseIdx + b;
            sum += ftSum[idx]; n += ftN[idx];
            if (ftPeak[idx] > peak) peak = ftPeak[idx];
        }
        ftAvg[slot] = n > 0 ? sum / n : 0f;
        ftWorst[slot] = peak;
        ftCount[slot] = n;
    }

    public static void FrameTimer(int slot, string name, float ms)
    {
        try
        {
            if (slot < 0 || slot >= FrameTimerCount) return;
            float now = Time.realtimeSinceStartup;
            FtAdvance(now);
            FrameTimerNames[slot] = name;
            int idx = slot * FrameTimerBuckets + ftHead;
            ftSum[idx] += ms; ftN[idx]++;
            if (ms > ftPeak[idx]) ftPeak[idx] = ms;
            FtRoll(slot);
            // one frame over the line is its own line in the file
            if (ms >= FrameTimerFileMs) Append("SLOW " + name + " " + Mathf.RoundToInt(ms) + "ms");
            // and one line every five seconds with all five: name, the average over the last five
            // seconds, the worst frame inside them, and the number of frames
            if (now >= ftNextReport)
            {
                ftNextReport = now + 5f;
                var sb = new StringBuilder("AVG5");
                for (int i = 0; i < FrameTimerCount; i++)
                {
                    if (FrameTimerNames[i] == null) continue;
                    sb.Append(' ').Append(FrameTimerNames[i]).Append(' ')
                      .Append(ftAvg[i].ToString("F1")).Append("ms pk ")
                      .Append(Mathf.RoundToInt(ftWorst[i])).Append(" n").Append(ftCount[i]);
                }
                Append(sb.ToString());
            }
        }
        catch (Exception) { }
    }

    public static bool FrameTimerSlow(int slot)
    {
        return slot >= 0 && slot < FrameTimerCount && ftAvg[slot] >= FrameTimerFileMs;
    }

    // one line per stage for the panel: the name, the five second average, the worst frame in it, and
    // how many frames that average covers
    public static string FrameTimerLine(int slot)
    {
        if (slot < 0 || slot >= FrameTimerCount || FrameTimerNames[slot] == null) return "";
        return FrameTimerNames[slot] + " avg " + ftAvg[slot].ToString("F1") + "ms pk "
             + Mathf.RoundToInt(ftWorst[slot]) + " n" + ftCount[slot];
    }

    public static void Hitch(float ms, string where)
    {
        // an instrument that throws would take down the very thing it is measuring
        try
        {
            HitchCount++;
            if (ms >= HitchMs)
            {
                HitchMs = ms; HitchWhere = where; hitchAt = Time.unscaledTime;
                // a new worst frame is one line in the file: the panel shows it, the file survives
                Append("HITCH " + Mathf.RoundToInt(ms) + "ms in [" + where + "]");
            }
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
        // U and E are the two counters that tell a stuck thread from a running thread with no picture:
        // U moves in Update, E moves at the end of a frame that actually finished. U climbing while E
        // stands still is the render side, not the game loop.
        return "FRAME " + LastMs.ToString("F0") + "ms  WORST10 " + WorstMs.ToString("F0") + "ms  U " + UpdateBeats + "  E " + FrameEndBeats;
    }

    public static string StepLine() { return "STEP " + StepNo + " " + StepLabel; }

    // ---- the heartbeat, into the file and not only onto the panel.
    // The panel is read off a screenshot; a phone that has frozen gives no screenshot, and the file is
    // the only thing that comes back from that run. U moves in Update, E at the end of a frame that
    // actually finished: U climbing while E stands still is the render side, both standing still is the
    // main thread itself. While the counters move the line is written every few beats; the moment one
    // stops moving it is written on every beat, so the file keeps the second before the picture died.
    public const float BeatEverySec = 0.5f;
    public const float SpanFileMs = 200f;
    static float nextBeatAt = -1f;
    static int lastU = -1, lastE = -1, quietBeats;

    public static void Heartbeat(string stateName)
    {
        try
        {
            float now = Time.unscaledTime;
            if (nextBeatAt > 0f && now < nextBeatAt) return;
            nextBeatAt = now + BeatEverySec;
            bool moved = UpdateBeats != lastU || FrameEndBeats != lastE;
            lastU = UpdateBeats; lastE = FrameEndBeats;
            if (moved) { if (++quietBeats < 4) return; quietBeats = 0; }
            else quietBeats = 0;
            Append("BEAT " + stateName + " f" + Time.frameCount
                   + " U=" + UpdateBeats + " E=" + FrameEndBeats
                   + " ms=" + LastMs.ToString("F0")
                   + " play=" + (PlayFrame < 0 ? "-" : PlayFrame.ToString())
                   + " step=" + StepNo + " [" + LastStep + "]");
        }
        catch (Exception) { }
    }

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
