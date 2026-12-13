using UnityEngine;

// On-device probe. It answers, on the phone itself and with no cable and no log viewer:
//   1. is the interface still drawing            -> the block in the corner blinks
//   2. are GUI mouse events reaching OnGUI       -> the GUI counter
//   3. is the Input Manager still delivering     -> the INPUT counter, and PRESS ME
//   4. is the main thread alive, and where is it -> the Update and OnGUI counters, and the step number
//   5. is the frame turning, and how slow        -> the last frame and the worst of the last ten seconds
//   6. did something throw, and was a cinematic flag left set -> the ERR line and CINEMA
//   7. how bad was the worst frame, and where was it  -> the HITCH line
//   8. which step of the path took the time      -> the five SPAN lines
// It never consumes an event, so it cannot cause the freeze it is measuring, and it is drawn from
// recorded state only, so a throw in the draw pass still leaves the numbers on screen.
// It is a diagnostic, not a feature, and it was drawing over the menu of the apk he installs. It is
// off until someone asks for it: four taps on the version line on the menu turn it on and four turn
// it off. Off, it draws nothing and counts nothing, so the apk he installs looks like a game.
public static class BlackoutProbe
{
    public static bool Show;

    static int guiDown, guiUp, repaint, btnHits, touchesSeen;
    static Vector2 lastPos;
    static string lastType = "-";
    static int drawnFrame = -1;
    static EventType drawnType;

    // first thing in OnGUI, before any control looks at the event
    public static void Begin()
    {
        if (!Show) return;
        var e = Event.current;
        if (e == null) return;
        if (e.type == EventType.Repaint) repaint++;
        if (e.type == EventType.MouseDown) { guiDown++; lastPos = e.mousePosition; }
        if (e.type == EventType.MouseUp) guiUp++;
        if (e.type == EventType.MouseDown || e.type == EventType.MouseUp || e.type == EventType.MouseDrag)
            lastType = e.type.ToString();
        if (Input.touchCount > touchesSeen) touchesSeen = Input.touchCount;
    }

    // kept small on purpose: it sits over the corner of the picture, so it carries the numbers and
    // nothing else. Everything here is read from recorded state.
    static GUIStyle sMain, sPrevStyle;
    static GUIStyle ProbeStyle(ref GUIStyle slot, int size)
    {
        if (slot == null)
        {
            slot = new GUIStyle(GUI.skin.label);
            slot.fontSize = size;
            slot.richText = false;
            slot.normal.textColor = Color.white;
        }
        return slot;
    }

    public static void End(string stateName)
    {
        if (!Show) return;
        // OnGUI runs one pass per event, and this panel was being drawn twice in each of them: once at
        // the top of OnGUI and once at the end of the body. Two panels, one on top of the other, and
        // the numbers under the second one could not be read. One draw per pass, and the pass is named
        // by the frame and the event type, so a second caller in the same pass is refused.
        var ev0 = Event.current;
        if (ev0 == null) return;
        if (drawnFrame == Time.frameCount && drawnType == ev0.type) return;
        drawnFrame = Time.frameCount; drawnType = ev0.type;
        int od = GUI.depth;
        GUI.depth = -1000;

        // 58 px taller than it was: five fixed per-frame timers are drawn under the five spans
        var r = new Rect(6f, 6f, 300f, 310f);
        var white = Texture2D.whiteTexture;
        var old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.72f);
        GUI.DrawTexture(r, white);
        GUI.color = (repaint / 20) % 2 == 0 ? new Color(0.2f, 1f, 0.35f) : new Color(0.1f, 0.35f, 0.15f);
        GUI.DrawTexture(new Rect(r.x + 4f, r.y + 4f, 10f, 10f), white);
        GUI.color = old;

        // cached: this ran two or three times a frame and allocated a style each time, which is
        // garbage on a phone for no gain - the style is the same every frame
        var s = ProbeStyle(ref sMain, 10);
        float x = r.x + 18f, w = r.width - 24f;

        bool cin = Blackout.Cinematics.CinemaHooks.Active;
        bool play = Blackout.Cinematics.CutscenePlayer.IsPlaying;
        GUI.Label(new Rect(x, r.y + 2f, w, 14f), "STATE " + stateName + "  BG " + (MenuBackdrop.Live ? "on" : "off") + "  f" + Time.frameCount + "  C" + (cin ? "1" : "0") + "/" + (play ? "1" : "0"), s);
        GUI.Label(new Rect(x, r.y + 17f, w, 14f), "GUI " + guiDown + "/" + guiUp + "  INPUT " + FpsGame.ProbeInputDown + "/" + FpsGame.ProbeInputUp + "  " + lastType, s);
        GUI.Label(new Rect(x, r.y + 32f, w, 14f), BlackoutDiag.FrameLine(), s);
        GUI.Label(new Rect(x, r.y + 47f, w, 14f), BlackoutDiag.TickLine(), s);
        GUI.Label(new Rect(x, r.y + 62f, w, 14f), BlackoutDiag.StepLine(), s);
        GUI.Label(new Rect(x, r.y + 77f, w, 14f), FpsGame.ProbeSafe, s);
        GUI.Label(new Rect(x, r.y + 92f, w, 14f), BlackoutDiag.HitchLine(), s);
        // what is switched on in the frame, and the one camera the picture is meant to come from:
        // the four numbers that would make a black screen out of a running game
        GUI.Label(new Rect(x, r.y + 107f, w, 14f), FpsGame.ProbeFx, s);
        GUI.Label(new Rect(x, r.y + 122f, w, 14f), FpsGame.ProbeCam, s);
        // the Play breakdown, on the screen and not only in the log: this is the number he is asked to
        // read back, and the log is not what reaches us from his phone
        string pl = FpsGame.ProbePlay;
        if (!string.IsNullOrEmpty(pl)) GUI.Label(new Rect(x, r.y + 176f, w, 14f), pl, s);
        string err = BlackoutDiag.ErrorLine();
        if (err != null)
        {
            s.normal.textColor = new Color(1f, 0.45f, 0.35f);
            GUI.Label(new Rect(x, r.y + 137f, w, 14f), err, s);
            s.normal.textColor = Color.white;
        }
        // A start that failed says so in full: the step it died on, the exception and the first lines of
        // the message, wrapped. The ERR line above is cut to 44 characters by design; this one is the
        // line to photograph when a press does nothing.
        string fail = BlackoutDiag.StartFail;
        if (!string.IsNullOrEmpty(fail))
        {
            s.normal.textColor = new Color(1f, 0.32f, 0.28f);
            string[] fl = fail.Split('\n');
            for (int i = 0; i < fl.Length && i < 6; i++)
                GUI.Label(new Rect(x, r.y + 196f + i * 13f, w, 14f), fl[i], s);
            s.normal.textColor = Color.white;
        }
        // the three switches: each one turns off a thing that can take the picture away on its own,
        // and every flip is written to the steps file, so the run says what was off
        float bx = x;
        if (GUI.Button(new Rect(bx, r.y + 152f, 78f, 22f), "PRESS ME " + btnHits)) btnHits++;
        bx += 82f;
        if (GUI.Button(new Rect(bx, r.y + 152f, 58f, 22f), MenuBackdrop.ForcedOff ? "BG off" : "BG on"))
            MenuBackdrop.SetForcedOff(!MenuBackdrop.ForcedOff);
        bx += 62f;
        if (GUI.Button(new Rect(bx, r.y + 152f, 64f, 22f), FpsGame.NightFxOn ? "NIGHT on" : "NIGHT off"))
            FpsGame.ToggleNightFx();
        bx += 68f;
        if (GUI.Button(new Rect(bx, r.y + 152f, 58f, 22f), FpsGame.PostFxOn ? "POST on" : "POST off"))
            FpsGame.TogglePostFx();
        for (int i = 0; i < BlackoutDiag.SpanKeep; i++)
        {
            string sp = BlackoutDiag.SpanLine(i);
            if (string.IsNullOrEmpty(sp)) continue;
            s.normal.textColor = i == 0 ? new Color(1f, 0.85f, 0.4f) : new Color(0.85f, 0.85f, 0.85f);
            GUI.Label(new Rect(x, r.y + 191f + i * 11f, w, 12f), sp, s);
            s.normal.textColor = Color.white;
        }
        // The five per-frame timers, same names every frame: this frame's value and the worst since
        // the last report. Red the moment one goes over the line the file also writes.
        for (int i = 0; i < BlackoutDiag.FrameTimerCount; i++)
        {
            string tl = BlackoutDiag.FrameTimerLine(i);
            if (string.IsNullOrEmpty(tl)) continue;
            s.normal.textColor = BlackoutDiag.FrameTimerSlow(i) ? new Color(1f, 0.45f, 0.35f)
                                                               : new Color(0.75f, 0.9f, 1f);
            GUI.Label(new Rect(x, r.y + 191f + BlackoutDiag.SpanKeep * 11f + i * 11f, w, 12f), "T " + tl, s);
            s.normal.textColor = Color.white;
        }

        // The tail of the previous run's step log: the only way a line off the phone comes back. A
        // fixed title, one line per entry, and the block is drawn even when there is nothing in it, so
        // an empty read is a read and not a missing block.
        int prev = BlackoutDiag.PrevRunCount;
        // Wrapped, not cut. A line cut at a fixed width split a number in half, and the CAMDUMP line is
        // longer than this block is wide: the whole line now takes as many rows as it needs, and a run
        // that writes more than fits ends with a count of what is still in the file.
        string[] lines2 = BlackoutDiag.PrevRunWrapped(76);
        const int MaxShown = 40;
        int shown = lines2.Length, hidden = 0;
        if (shown > MaxShown) { hidden = shown - MaxShown; shown = MaxShown; }
        int rows = Mathf.Max(1, shown) + (hidden > 0 ? 1 : 0);
        // THE FRAME RATE, MEASURED. One line, rewritten every ten seconds by PerfLog: the map, the men
        // alive, the average, the 1% low and the worst frame. A screenshot of this panel carries the
        // same numbers the steps file does, which is the fastest way a number gets off his phone.
        float perfY = r.yMax + 6f;
        if (!string.IsNullOrEmpty(PerfLog.Last))
        {
            var rp = new Rect(6f, perfY, 420f, 15f);
            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            GUI.DrawTexture(rp, white);
            GUI.color = old;
            GUI.Label(new Rect(rp.x + 6f, rp.y + 1f, rp.width - 12f, 14f), PerfLog.Last, s);
            perfY += 17f;
        }
        var r2 = new Rect(6f, perfY, 420f, 30f + rows * 12f);
        GUI.color = new Color(0f, 0f, 0f, 0.78f);
        GUI.DrawTexture(r2, white);
        GUI.color = old;
        var s2 = ProbeStyle(ref sPrevStyle, 10);
        s2.normal.textColor = new Color(1f, 0.78f, 0.45f);
        GUI.Label(new Rect(r2.x + 6f, r2.y + 3f, r2.width - 12f, 14f),
                  "LAST RUN  " + (prev > 0 ? prev + " lines" : "nothing written"), s2);
        s2.normal.textColor = new Color(1f, 0.9f, 0.75f);
        for (int i = 0; i < shown; i++)
            GUI.Label(new Rect(r2.x + 6f, r2.y + 17f + i * 12f, r2.width - 12f, 12f), lines2[i], s2);
        if (hidden > 0)
            GUI.Label(new Rect(r2.x + 6f, r2.y + 17f + shown * 12f, r2.width - 12f, 12f),
                      "+" + hidden + " more lines in the file", s2);

        GUI.depth = od;
    }
}
