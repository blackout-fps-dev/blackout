using UnityEngine;

// On-device probe for "the screen draws but nothing answers". It answers three questions on the
// phone itself, with no cable and no log viewer:
//   1. is the interface still drawing            -> the block in the corner blinks
//   2. are GUI mouse events reaching OnGUI       -> the GUI counter
//   3. is the Input Manager still delivering     -> the INPUT counter, and PRESS ME, which is a plain
//                                                   IMGUI button, the oldest control Unity has
// It never consumes an event, so it cannot cause the freeze it is measuring.
// Delete this file and the two calls in OnGUI when the build is healthy.
public static class BlackoutProbe
{
    public const bool Show = true;

    static int guiDown, guiUp, repaint, btnHits, touchesSeen;
    static Vector2 lastPos;
    static string lastType = "-";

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

    // last thing in OnGUI, and before every early return
    public static void End(string stateName)
    {
        if (!Show) return;
        int od = GUI.depth;
        GUI.depth = -1000;

        var r = new Rect(6f, 6f, 320f, 198f);
        var white = Texture2D.whiteTexture;
        var old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.80f);
        GUI.DrawTexture(r, white);
        GUI.color = (repaint / 20) % 2 == 0 ? new Color(0.2f, 1f, 0.35f) : new Color(0.1f, 0.35f, 0.15f);
        GUI.DrawTexture(new Rect(r.x + 6f, r.y + 6f, 16f, 16f), white);
        GUI.color = old;

        var s = new GUIStyle(GUI.skin.label);
        s.fontSize = 11;
        s.richText = false;
        s.normal.textColor = Color.white;
        GUI.Label(new Rect(r.x + 28f, r.y + 4f, 266f, 16f), "STATE " + stateName + "   f" + Time.frameCount, s);
        GUI.Label(new Rect(r.x + 6f, r.y + 24f, 288f, 16f), "GUI " + guiDown + "/" + guiUp + "   INPUT " + FpsGame.ProbeInputDown + "/" + FpsGame.ProbeInputUp + "   T" + touchesSeen, s);
        GUI.Label(new Rect(r.x + 6f, r.y + 40f, 288f, 16f), "EV " + lastType + " @ " + (int)lastPos.x + "," + (int)lastPos.y, s);
        GUI.Label(new Rect(r.x + 6f, r.y + 56f, 308f, 16f),
            "SCREEN " + Screen.width + "x" + Screen.height
            + "   CINEMA " + (Blackout.Cinematics.CinemaHooks.Active ? "1" : "0")
            + "/" + (Blackout.Cinematics.CutscenePlayer.IsPlaying ? "1" : "0"), s);
        // the two numbers that tell a slow frame from a dead one, and the reason when there is one
        GUI.Label(new Rect(r.x + 6f, r.y + 74f, 288f, 16f), BlackoutDiag.FrameLine(), s);
        GUI.Label(new Rect(r.x + 6f, r.y + 90f, 308f, 16f), BlackoutDiag.TickLine(), s);
        GUI.Label(new Rect(r.x + 6f, r.y + 106f, 308f, 16f), BlackoutDiag.StepLine(), s);
        string err = BlackoutDiag.ErrorLine();
        if (err != null)
        {
            s.normal.textColor = new Color(1f, 0.45f, 0.35f);
            GUI.Label(new Rect(r.x + 6f, r.y + 122f, 308f, 16f), err, s);
            s.normal.textColor = Color.white;
        }
        if (GUI.Button(new Rect(r.x + 6f, r.y + 142f, 150f, 46f), "PRESS ME " + btnHits)) btnHits++;

        GUI.depth = od;
    }
}
