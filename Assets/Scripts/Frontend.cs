using System.Collections.Generic;
using UnityEngine;

// The front end: the start screen, the main menu, the settings panel and the soldier customization.
// It is a partial half of the game class so it can use the same drawing kit as the rest of the
// interface, and it reaches the match only through the state machine and the capture hooks, so no
// gameplay code is touched. The intro lives in IntroSeq.cs for the same reason.
public partial class FpsGame
{
    // ---------------------------------------------------------------- the saved soldier look
    // Eight uniform colours, picked to read apart on a phone at night: the palette is the same one
    // the interface uses, so the character never looks like he belongs to another game.
    public static readonly Color[] LookColors = {
        new Color(0.13f, 0.16f, 0.12f),   // olive
        new Color(0.19f, 0.20f, 0.19f),   // grey
        new Color(0.10f, 0.13f, 0.19f),   // navy
        new Color(0.30f, 0.25f, 0.15f),   // desert
        new Color(0.08f, 0.08f, 0.09f),   // black
        new Color(0.32f, 0.11f, 0.10f),   // crimson
        new Color(0.11f, 0.20f, 0.23f),   // teal
        new Color(0.33f, 0.33f, 0.30f),   // pale
    };

    // Read from the build itself: BuildScript writes the CI build number into bundleVersion before
    // BuildPlayer, so this cannot drift from the apk it is printed in. It used to be a constant here
    // that somebody had to remember to bump, and it had already drifted once.
    static string BuildNumber
    {
        get
        {
            string v = Application.version;
            // an empty or zero version means the build never wrote one: say so on the screen instead of
            // printing a number that is not the build's
            return string.IsNullOrEmpty(v) || v == "0" || v == "0.0" ? "?" : v;
        }
    }
    // the long build string belongs in the log, not on a start screen
    static string FrontVersion { get { return "BLACKOUT  -  v" + BuildNumber + (BuildStamp.Length > 0 ? "  -  " + BuildStamp : ""); } }

    // The build the apk was cut from: BuildScript writes Assets/Resources/buildinfo.txt with the first
    // seven characters of the commit before it builds the player, so the start screen names the apk.
    // Empty when the file is not there, and the version line just leaves that part out.
    static string buildStamp;
    static string BuildStamp
    {
        get
        {
            if (buildStamp == null)
            {
                var t = Resources.Load<TextAsset>("buildinfo");
                buildStamp = t != null ? t.text.Trim() : "";
            }
            return buildStamp;
        }
    }

    static int lookModel, lookColor, lookGear, lookHelmet;
    static bool lookLoaded;

    // Everything the match reads goes through LoadLook first: the soldiers can be built before the
    // front end has ever run, and a match that dressed them in the defaults would look like the
    // choice was never saved.
    public static Color LookUniform { get { LoadLook(); return LookColors[Mathf.Clamp(lookColor, 0, LookColors.Length - 1)]; } }
    public static int LookModel { get { LoadLook(); return lookModel; } }
    // The body the chosen card is drawn with. The default card is the tactical soldier now: that is the
    // body the player wears in a match, and a preview of a different man is a preview of a different
    // game. The other cards keep the body they were authored on.
    public static int LookBody { get { LoadLook(); return lookModel == 0 ? Human.ModelTactical : lookModel; } }
    // The gear and the helmet are boxes built on the old geared soldier's bones, which came bare.
    // Adam's card is the Quantum soldier now and its kit is part of the model, so there is no card
    // left that needs them: the boxes are never drawn, and the match, the preview and the intro all
    // read this one answer.
    public static bool LookGeared { get { LoadLook(); return false; } }
    public static int LookGear { get { LoadLook(); return lookModel == 0 ? lookGear : 0; } }
    public static int LookHelmet { get { LoadLook(); return lookModel == 0 ? lookHelmet : 0; } }
    static int LookSig() { LoadLook(); return lookModel * 1000 + lookColor * 100 + lookGear * 10 + lookHelmet; }

    static void LoadLook()
    {
        if (lookLoaded) return;
        lookLoaded = true;
        // 0 soldier, 1 superhero body, 2 Karim's own mesh: the clamp has to reach the last one or a
        // saved choice comes back as the soldier
        lookModel = Mathf.Clamp(PlayerPrefs.GetInt("bl_look_model", 0), 0, 2);
        lookColor = Mathf.Clamp(PlayerPrefs.GetInt("bl_look_color", 0), 0, LookColors.Length - 1);
        lookGear = Mathf.Clamp(PlayerPrefs.GetInt("bl_look_gear", 0), 0, 1);
        lookHelmet = PlayerPrefs.GetInt("bl_look_helmet", 1) == 1 ? 1 : 0;
    }

    static void SaveLook()
    {
        PlayerPrefs.SetInt("bl_look_model", lookModel);
        PlayerPrefs.SetInt("bl_look_color", lookColor);
        PlayerPrefs.SetInt("bl_look_gear", lookGear);
        PlayerPrefs.SetInt("bl_look_helmet", lookHelmet);
        PlayerPrefs.Save();
    }

    // Written when he leaves the soldier screen, never when it opens, so a session that dies in the
    // middle of it comes back to it instead of dropping him into the menu half dressed.
    static bool LookSeen { get { return PlayerPrefs.GetInt("bl_look_seen", 0) == 1; } }
    static void LookDone() { PlayerPrefs.SetInt("bl_look_seen", 1); PlayerPrefs.Save(); }

    // The one call the match needs: dress a soldier in the saved look. It does nothing for the second
    // model, whose bones do not carry the gear, so the wiring cannot get it wrong.
    public static void DressSavedLook(Human h)
    {
        LoadLook();
        if (h == null || !LookGeared) return;
        try
        {
            if (lookGear == 0) Human.Dress(h.visual, LookUniform);
            else Human.Pack(h.visual, LookUniform);
            if (lookHelmet == 0)
            {
                var t = Deep(h.visual, "Helmet");
                if (t != null) t.gameObject.SetActive(false);
            }
        }
        catch (System.Exception e) { Debug.LogWarning("FRONT: dress saved look failed: " + e.Message); }
    }

    // ---------------------------------------------------------------- boot
    // Called at the end of Boot, once the level, the player and the soldiers exist. The intro plays
    // the first time the game is opened on a device and never again unless he asks for it.
    void FrontendStart()
    {
        LoadLook();
        bool seen = PlayerPrefs.GetInt("bl_intro_seen", 0) == 1;
        SetState(seen ? St.Title : St.Intro);
        Debug.Log("FRONT: start screen=" + state + " introSeen=" + seen);
    }

    // The one line every path into a match goes through, so the rifle and the arms are always back
    // after a menu that hid them.
    void FrontPlay()
    {
        CapView(true);
        StartGame();
    }

    // One tick per frame for the two screens that animate themselves. It runs before anything else
    // in LateUpdate, so a stopped clock in these states does not stop them.
    void FrontTick()
    {
        if (state == St.Intro)
        {
            try { IntroTick(Time.unscaledDeltaTime); }
            catch (System.Exception e) { Debug.LogWarning("FRONT: intro failed, falling through: " + e.Message); EndIntro(); }
        }
        else if (state == St.Customize) PreviewTick();
        else if (pvCam != null && pvCam.enabled) pvCam.enabled = false;
    }

    // ---------------------------------------------------------------- start screen
    // The agreed start screen: the mark, a dark military backdrop, and one instruction. Nothing else
    // is on it, because the only thing a player should do here is get in.
    void DrawFrontStart()
    {
        float W = Screen.width, H = Screen.height;
        bool rtl = Loc.Arabic;
        CrimsonBack(0.60f);
        // the wordmark sits where a title sits on the bf3 screens: top of the column, not centred
        Logo(W * 0.055f, H * 0.085f, H * 0.150f);
        Txt(new Rect(W * 0.055f, H * 0.235f, W * 0.85f, H * 0.045f), Loc.T("menu.sub"), sSmall, FS(0.021f), B3Dim,
            rtl ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
        // The version and the unit used to sit at opposite ends of the same line, which reads as two
        // captions that happen to be level rather than one line of small print. One caption, one margin,
        // one size, one colour.
        Txt(new Rect(W * 0.055f, H * 0.895f, W * 0.85f, H * 0.035f), FrontVersion + "  -  " + Loc.T("intro.unit"),
            sSmall, FS(0.018f), new Color(1f, 1f, 1f, 0.30f),
            rtl ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);

        // A tap used to change the screen on the same frame it landed, so the only feedback was the next
        // screen. It holds for a fifth of a second now: the word goes to full ink and a bar runs out
        // under it. Long enough to see the press, short enough not to feel slow.
        if (enterT < 0f && (TapAnywhere() || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)))
        {
            enterT = Time.unscaledTime;
            PlayUi();
        }
        float pulse = 0.5f + 0.5f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 1.6f));
        bool pressed = enterT >= 0f;
        Txt(new Rect(W * 0.055f, H * 0.780f, W * 0.85f, H * 0.055f), Loc.T("start.tap"), sSmall, FS(0.034f),
            pressed ? B3Ink : new Color(B3Ink.r, B3Ink.g, B3Ink.b, 0.42f + 0.58f * pulse),
            rtl ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
        if (pressed)
        {
            float pk = Mathf.Clamp01((Time.unscaledTime - enterT) / 0.20f);
            float bw2 = W * 0.30f * pk, bh2 = Mathf.Max(2f, H * 0.004f);
            Fill(rtl ? new Rect(W * 0.945f - bw2, H * 0.848f, bw2, bh2) : new Rect(W * 0.055f, H * 0.848f, bw2, bh2), B3Sel);
            if (pk >= 1f) { enterT = -1f; FrontEnter(); return; }
        }
    }

    // The first time the game is opened, the soldier screen comes before the menu: he picks the shape
    // and the colour he will play in. After that the start screen goes straight to the menu and the
    // soldier screen is one entry in it.
    void FrontEnter()
    {
        if (LookSeen) { SetState(St.Menu); return; }
        CapView(false);
        SetState(St.Customize);
    }

    // ---------------------------------------------------------------- menu icons
    // The menu icons the game did not have, drawn as solid shapes rather than the thin outlines the
    // in-game set uses: at button size on a phone a filled icon reads before an outline does. One
    // distance-free inside test per shape, rasterised once into a small texture and tinted.
    static readonly Dictionary<string, Texture2D> frontIcons = new Dictionary<string, Texture2D>();

    static bool InTri(float u, float v, float x0, float y0, float x1, float y1, float x2, float y2)
    {
        float d0 = (x1 - x0) * (v - y0) - (y1 - y0) * (u - x0);
        float d1 = (x2 - x1) * (v - y1) - (y2 - y1) * (u - x1);
        float d2 = (x0 - x2) * (v - y2) - (y0 - y2) * (u - x2);
        return (d0 >= 0f && d1 >= 0f && d2 >= 0f) || (d0 <= 0f && d1 <= 0f && d2 <= 0f);
    }

    // Distance from a point to a thick segment: the tick and any other stroke are built from these
    // instead of from a chain of rotated rectangles.
    static bool Seg(float u, float v, float x0, float y0, float x1, float y1, float w)
    {
        float vx = x1 - x0, vy = y1 - y0;
        float len = vx * vx + vy * vy;
        float t = len <= 0.0001f ? 0f : Mathf.Clamp01(((u - x0) * vx + (v - y0) * vy) / len);
        float dx = u - (x0 + vx * t), dy = v - (y0 + vy * t);
        return dx * dx + dy * dy <= w * w;
    }

    static bool FrontIconIn(string name, float u, float v)
    {
        float dx = u - 0.5f, dy = v - 0.5f;
        float r = Mathf.Sqrt(dx * dx + dy * dy);
        if (name == "play") return InTri(u, v, 0.30f, 0.14f, 0.86f, 0.50f, 0.30f, 0.86f);
        if (name == "person")
        {
            // head and shoulders: the shape everybody reads as "your soldier"
            if ((u - 0.5f) * (u - 0.5f) + (v - 0.30f) * (v - 0.30f) <= 0.19f * 0.19f) return true;
            float ex = (u - 0.5f) / 0.42f, ey = (v - 0.94f) / 0.32f;
            return v <= 0.94f && ex * ex + ey * ey <= 1f;
        }
        if (name == "gear")
        {
            if (r >= 0.15f && r <= 0.29f) return true;
            if (r > 0.29f && r <= 0.40f)
            {
                float step = Mathf.PI * 2f / 8f;
                float a = Mathf.Atan2(dy, dx);
                float m = Mathf.Repeat(a, step) - step * 0.5f;
                return Mathf.Abs(m) <= step * 0.30f;
            }
            return false;
        }
        if (name == "restart")
        {
            float deg = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
            if (r >= 0.26f && r <= 0.40f && !(deg > -75f && deg < -5f)) return true;
            return InTri(u, v, 0.46f, 0.02f, 0.78f, 0.24f, 0.46f, 0.40f);
        }
        if (name == "sliders")
        {
            // three tracks with their knobs: the settings tab that changes how the game feels
            bool bar = Mathf.Abs(v - 0.30f) <= 0.045f || Mathf.Abs(v - 0.50f) <= 0.045f || Mathf.Abs(v - 0.70f) <= 0.045f;
            bool track = bar && u >= 0.16f && u <= 0.84f;
            bool knobs = ((u - 0.62f) * (u - 0.62f) + (v - 0.30f) * (v - 0.30f) <= 0.085f * 0.085f)
                      || ((u - 0.38f) * (u - 0.38f) + (v - 0.50f) * (v - 0.50f) <= 0.085f * 0.085f)
                      || ((u - 0.70f) * (u - 0.70f) + (v - 0.70f) * (v - 0.70f) <= 0.085f * 0.085f);
            return track || knobs;
        }
        if (name == "screen")
        {
            bool screenFrame = u >= 0.10f && u <= 0.90f && v >= 0.16f && v <= 0.72f
                      && !(u >= 0.17f && u <= 0.83f && v >= 0.23f && v <= 0.65f);
            bool stand = u >= 0.42f && u <= 0.58f && v >= 0.72f && v <= 0.83f;
            bool basePlate = u >= 0.30f && u <= 0.70f && v >= 0.83f && v <= 0.90f;
            return screenFrame || stand || basePlate;
        }
        if (name == "speaker")
        {
            bool body = (u >= 0.16f && u <= 0.34f && v >= 0.38f && v <= 0.62f)
                     || InTri(u, v, 0.34f, 0.38f, 0.56f, 0.16f, 0.56f, 0.84f);
            if (body) return true;
            if (u < 0.56f) return false;
            float rr = Mathf.Sqrt((u - 0.56f) * (u - 0.56f) + dy * dy);
            float ang = Mathf.Abs(Mathf.Atan2(dy, u - 0.56f) * Mathf.Rad2Deg);
            if (ang > 55f) return false;
            return (rr >= 0.16f && rr <= 0.23f) || (rr >= 0.28f && rr <= 0.35f);
        }
        if (name == "target")
        {
            if (r <= 0.10f) return true;
            return (r >= 0.17f && r <= 0.25f) || (r >= 0.33f && r <= 0.41f);
        }
        if (name == "eye")
        {
            if (Mathf.Abs(dy) > 0.17f) return false;
            float rr = Mathf.Sqrt(dx * dx + dy * dy);
            if (rr <= 0.10f) return true;
            return rr >= 0.26f && rr <= 0.34f;
        }
        if (name == "globe")
        {
            if (r >= 0.30f && r <= 0.38f) return true;
            if (Mathf.Abs(dx) <= 0.045f && Mathf.Abs(dy) <= 0.34f) return true;
            if (Mathf.Abs(dy) <= 0.045f && Mathf.Abs(dx) <= 0.34f) return true;
            return Mathf.Abs(dx) >= 0.10f && Mathf.Abs(dx) <= 0.14f && Mathf.Abs(dy) <= 0.26f;
        }
        if (name == "check")
        {
            // a tick, two strokes thick enough to read at the size of a colour swatch
            if (Seg(u, v, 0.18f, 0.50f, 0.42f, 0.78f, 0.085f)) return true;
            return Seg(u, v, 0.42f, 0.78f, 0.84f, 0.22f, 0.085f);
        }
        if (name == "palette")
        {
            // a paint drop: a round body with the point on top that says colour
            if ((u - 0.5f) * (u - 0.5f) + (v - 0.60f) * (v - 0.60f) <= 0.24f * 0.24f) return true;
            return InTri(u, v, 0.26f, 0.54f, 0.74f, 0.54f, 0.50f, 0.06f);
        }
        if (name == "vest")
        {
            // a plate carrier: two shoulder straps over a plate with a pocket cut out of it
            bool straps = (u >= 0.26f && u <= 0.38f && v >= 0.08f && v <= 0.34f)
                       || (u >= 0.62f && u <= 0.74f && v >= 0.08f && v <= 0.34f);
            bool plate = u >= 0.24f && u <= 0.76f && v >= 0.30f && v <= 0.88f
                      && !(u >= 0.33f && u <= 0.67f && v >= 0.40f && v <= 0.58f);
            return straps || plate;
        }
        if (name == "helmet")
        {
            // a dome over a brim, the shape a helmet reads as even at twenty pixels
            bool dome = v <= 0.58f && v >= 0.14f
                     && (u - 0.5f) * (u - 0.5f) / (0.32f * 0.32f) + (v - 0.58f) * (v - 0.58f) / (0.44f * 0.44f) <= 1f;
            bool brim = v > 0.58f && v <= 0.70f && u >= 0.10f && u <= 0.90f;
            return dome || brim;
        }
        // exit: a doorway with the way out of it
        bool frame = u >= 0.18f && u <= 0.62f && v >= 0.12f && v <= 0.88f
                  && !(u >= 0.28f && u <= 0.52f && v >= 0.22f && v <= 0.78f);
        bool shaft = u >= 0.50f && u <= 0.78f && v >= 0.44f && v <= 0.56f;
        bool head = InTri(u, v, 0.74f, 0.30f, 0.96f, 0.50f, 0.74f, 0.70f);
        return frame || shaft || head;
    }

    static Texture2D FrontIcon(string name)
    {
        Texture2D got;
        if (frontIcons.TryGetValue(name, out got) && got != null) return got;
        const int N = 96;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
        {
            for (int x = 0; x < N; x++)
            {
                // four samples a pixel, so a shape this size has no staircase on its edges
                float cov = 0f;
                for (int sy = 0; sy < 2; sy++)
                    for (int sx = 0; sx < 2; sx++)
                        if (FrontIconIn(name, (x + 0.25f + sx * 0.5f) / N, (y + 0.25f + sy * 0.5f) / N)) cov += 0.25f;
                px[y * N + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(cov * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        frontIcons[name] = tex;
        return tex;
    }

    void MenuIcon(Rect r, string name, Color c)
    {
        var t = FrontIcon(name);
        if (t == null) return;
        var o = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, t, ScaleMode.ScaleToFit, true);
        GUI.color = o;
    }

    // One row of the menu: a square icon slab on the right, because that is the side the eye starts
    // on in this language, and the label beside it. The slab carries the accent on the row that
    // starts a match, so play reads first without being any bigger than the rest.
    bool MenuRow(Rect r, string icon, string label, bool primary)
    {
        float ih = r.height;
        var ir = new Rect(r.xMax - ih, r.y, ih, ih);
        var br = new Rect(r.x, r.y, r.width - ih - Mathf.Max(8f, r.height * 0.14f), r.height);
        RBox(ir, primary ? new Color(CRed.r, CRed.g, CRed.b, 0.94f) : CSlab, 3);
        Fill(new Rect(ir.x, ir.y, Mathf.Max(2f, ir.width * 0.045f), ir.height),
            primary ? CRedHot : new Color(1f, 1f, 1f, 0.10f));
        var ic = ir;
        ic.x += ir.width * 0.23f; ic.y += ir.height * 0.23f;
        ic.width = ir.width * 0.54f; ic.height = ir.height * 0.54f;
        MenuIcon(ic, icon, primary ? new Color(0.07f, 0.02f, 0.03f) : CInk);
        return ParaBtn(br, label, primary, false);
    }

    // ---------------------------------------------------------------- main menu
    // One column, centred: play, the map list, the soldier, the settings, and the way out. The map
    // row only opens the picker; it does not start a match, so play stays the single way in.
    float exitAskAt = -99f;
    // when the start screen took the tap, so the press is visible before the screen changes
    float enterT = -1f;
    // the four taps on the version line that turn the diagnostic overlay on
    float lastVerTap = -9f;
    int verTaps;
    void DrawFrontMenu()
    {
        // OnGUI runs the same body more than once a frame (layout, then repaint), so the clock is only
        // read on the pass that draws: two entries for one slow frame would fill the five slots with a
        // single step.
        bool paint = Event.current != null && Event.current.type == EventType.Repaint;
        float tAll = BlackoutDiag.NowMs, tPart = tAll;
        BlackoutDiag.StepLog("menu enter");
        float W = Screen.width, H = Screen.height;
        bool rtl = Loc.Arabic;
        menuHover = 0;      // nothing is hovered until a row says so, this frame
        CrimsonBack(0.56f);
        BlackoutDiag.StepLog("menu back done");
        if (paint) { BlackoutDiag.Span("menu_back", BlackoutDiag.NowMs - tPart); tPart = BlackoutDiag.NowMs; }
        Logo(W * 0.055f, H * 0.070f, H * 0.105f);
        BlackoutDiag.StepLog("menu logo done");
        if (paint) { BlackoutDiag.Span("menu_logo", BlackoutDiag.NowMs - tPart); tPart = BlackoutDiag.NowMs; }
        Txt(new Rect(W * 0.055f, H * 0.170f, W * 0.85f, H * 0.035f), Loc.T("menu.title"), sSmall, FS(0.023f), B3Dim,
            rtl ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
        // one column of type, no icon slabs and no coloured boxes. PLAY is the lit row and it sits at
        // the same height on every screen size, so the start is always in the same place.
        // one margin for the mark, the title and the column. The column used to sit at 7.5% while the
        // mark sat at 5.5%, so it read as pushed in, and it started at 30% of the height while the
        // title sat at 17%: a gap twice the space between two rows, right where the eye expects the
        // next row.
        float colW = W * 0.52f, rowH = H * 0.060f;
        float x = rtl ? W - W * 0.055f - colW : W * 0.055f;
        float y = H * 0.245f;
        if (B3Row(new Rect(x, y, colW, rowH * 1.30f), Loc.T("menu.play"), true, true)) FrontPlay();
        y += rowH * 1.30f + rowH * 0.60f;
        if (B3Row(new Rect(x, y, colW, rowH), Loc.T("menu.map"), false, false)) SetState(St.MapPick);
        y += rowH * 1.18f;
        if (B3Row(new Rect(x, y, colW, rowH), Loc.T("front.custom"), false, false)) { CapView(false); SetState(St.Customize); }
        y += rowH * 1.18f;
        if (B3Row(new Rect(x, y, colW, rowH), Loc.T("menu.settings"), false, false)) { settingsFrom = St.Menu; SetState(St.Settings); }
        // the way out asks once: a thumb resting on the glass should not close the game
        bool asking = Time.unscaledTime - exitAskAt < 3.5f;
        y += rowH * 1.18f;
        if (B3Row(new Rect(x, y, colW, rowH), asking ? Loc.T("front.exit.confirm") : Loc.T("front.exit"), false, false))
        {
            if (asking) { StopAllAudio(); Application.Quit(); }
            else exitAskAt = Time.unscaledTime;
        }
        // the corner block that carried the name and the running kill count is gone: on the menu it read
        // as the match HUD drawn over the menu, and the count on a menu is a number from a match that is
        // not running. Only the version stays.
        if (paint) { BlackoutDiag.Span("menu_rows", BlackoutDiag.NowMs - tPart); tPart = BlackoutDiag.NowMs; }
        BlackoutDiag.StepLog("menu rows done");
        Txt(new Rect(W * 0.055f, H * 0.895f, W * 0.4f, H * 0.035f), FrontVersion, sSmall, FS(0.018f),
            new Color(1f, 1f, 1f, 0.26f), TextAnchor.MiddleLeft);

        // Four taps on the version line turn the diagnostic overlay on, and four turn it off. Off, it
        // draws nothing and counts nothing. It is the only way to read numbers off a phone we cannot
        // attach a cable to, and it has no business being on the screen of a game.
        if (TapDownIn(new Rect(W * 0.03f, H * 0.862f, W * 0.94f, H * 0.078f)))
        {
            if (Time.unscaledTime - lastVerTap > 2f) verTaps = 0;
            lastVerTap = Time.unscaledTime;
            if (++verTaps >= 4)
            {
                verTaps = 0;
                BlackoutProbe.Show = !BlackoutProbe.Show;
                PlayUi();
                Debug.Log("DIAG: overlay " + (BlackoutProbe.Show ? "on" : "off"));
            }
        }
        if (paint) BlackoutDiag.Span("menu_draw", BlackoutDiag.NowMs - tAll);
        BlackoutDiag.StepLog("menu drawn");
    }

    // ---------------------------------------------------------------- settings
    // What he asked for and nothing else: the graphics preset, the frame rate, how fast the look
    // turns under a thumb, and the two audio levels. Every row applies the moment it moves.
    void DrawFrontSettings()
    {
        float W = Screen.width, H = Screen.height;
        CrimsonBack(0.86f);
        // THE WAY OUT GOES THROUGH LeaveSettings, NOT STRAIGHT TO settingsFrom. Opened from the pause screen
        // that field holds St.Paused, and setting it directly put him back on a screen the pause menu had
        // already left - which is the settings screen he could not get out of. LeaveSettings knows that the
        // pause screen means "back into the match" and restores the clock and the input on the way.
        if (UiBtn(new Rect(W * 0.03f, H * 0.04f, H * 0.11f, H * 0.11f), "", "back", false)) { LeaveSettings(); return; }
        Txt(new Rect(0, H * 0.055f, W, H * 0.09f), Loc.T("settings.title"), sBig, FS(0.055f), CInk, TextAnchor.MiddleCenter);
        Divider(W * 0.5f, H * 0.152f, W * 0.026f, Mathf.Max(2f, H * 0.005f), CRedHot);

        float lx = W * 0.08f, cw = W * 0.44f, cx = W * 0.50f;
        float y = H * 0.215f, rh = H * 0.088f;
        uiRowH = rh;
        bool changed = false;

        // graphics
        SectionHead(lx, y, Loc.T("front.quality"));
        y += rh * 0.86f;
        float sw = cw / 3f - 6f;
        string[] qn = { Loc.L("LOW"), Loc.L("MEDIUM"), Loc.L("HIGH") };
        for (int i = 0; i < 3; i++)
        {
            if (ParaBtn(new Rect(cx + i * (sw + 8f), y, sw, rh * 0.82f), qn[i], FpsSettings.preset == i, false) && FpsSettings.preset != i)
            {
                FpsSettings.preset = i;
                FpsSettings.ApplyPreset(i);
                FpsSettings.Save();
                changed = true;
            }
        }
        y += rh;

        // frame rate
        SectionHead(lx, y, Loc.T("front.fps"));
        int[] rates = { 30, 60, 90, 120 };
        float fw = cw / 4f - 5f;
        for (int i = 0; i < 4; i++)
        {
            int r = rates[i];
            bool on = FpsSettings.maxHz == r;
            if (ParaBtn(new Rect(cx + i * (fw + 6f), y, fw, rh * 0.82f), r.ToString(), on, false) && !on)
            {
                FpsSettings.maxHz = r;
                FpsSettings.fpsCap = r;
                FpsSettings.Save();
                FpsSettings.Apply();
                changed = true;
            }
        }
        y += rh;

        // touch sensitivity: the look speed under a finger
        SectionHead(lx, y, Loc.T("front.touch"));
        float ts = FpsSettings.touchSens;
        if (Slider(new Rect(cx, y, cw, rh * 0.82f), ref ts, 0.3f, 2.5f, 71, ts.ToString("0.00") + "x"))
        {
            FpsSettings.touchSens = ts;
            FpsSettings.Save();
            changed = true;
        }
        y += rh;

        // audio
        SectionHead(lx, y, Loc.T("front.music"));
        float mv = FpsSettings.music;
        if (Slider(new Rect(cx, y, cw, rh * 0.82f), ref mv, 0f, 1f, 72, Mathf.RoundToInt(mv * 100f) + "%"))
        {
            FpsSettings.music = mv;
            FpsSettings.Save();
            ApplyVolumes();
            changed = true;
        }
        y += rh;
        SectionHead(lx, y, Loc.T("front.sfx"));
        float fv = FpsSettings.fx;
        if (Slider(new Rect(cx, y, cw, rh * 0.82f), ref fv, 0f, 1f, 73, Mathf.RoundToInt(fv * 100f) + "%"))
        {
            FpsSettings.fx = fv;
            FpsSettings.Save();
            ApplyVolumes();
            changed = true;
        }
        y += rh * 1.10f;

        float bw2 = W * 0.20f, bh2 = H * 0.072f;
        if (ParaBtn(new Rect(W * 0.5f - bw2 - 8f, y, bw2, bh2), Loc.T("front.replay"), false, false))
        {
            PlayerPrefs.SetInt("bl_intro_seen", 0);
            PlayerPrefs.Save();
            ResetIntro();
            SetState(St.Intro);
        }
        if (ParaBtn(new Rect(W * 0.5f + 8f, y, bw2, bh2), Loc.T("settings.reset"), false, false))
        {
            FpsSettings.ResetAll();
            FpsSettings.Save();
            FpsSettings.Apply();
            ApplyVolumes();
            changed = true;
        }
        if (changed) Debug.Log("FRONT: settings preset=" + FpsSettings.preset + " hz=" + FpsSettings.maxHz
            + " touch=" + FpsSettings.touchSens.ToString("0.00") + " music=" + FpsSettings.music.ToString("0.00")
            + " fx=" + FpsSettings.fx.ToString("0.00"));
    }

    void SectionHead(float x, float y, string label)
    {
        Fill(new Rect(x, y + uiRowH * 0.16f, Mathf.Max(3f, Screen.width * 0.005f), uiRowH * 0.62f), Accent);
        Txt(new Rect(x + Screen.width * 0.016f, y, Screen.width * 0.36f, uiRowH), label, sMid, FS(0.030f), CInk, TextAnchor.MiddleLeft);
    }

    // ---------------------------------------------------------------- soldier customization
    // He plays as the man he builds here: the colour of the uniform, the gear set, and whether the
    // helmet is on. The preview is a real soldier from the same model and the same dress code the
    // enemies wear, rendered into a texture, so what he picks is what he gets.
    Transform pvRoot, pvSoldier;
    Human pvHuman;
    Camera pvCam;
    RenderTexture pvRT;
    float pvYaw = 20f, pvYawTo = 20f;
    int pvSig = -1, pvFrame = -1;
    int lookColorShown = -1, lookGearShown = -1, lookHelmetShown = -1;

    void EnsurePreview()
    {
        if (pvRoot != null) return;
        var go = new GameObject("FrontPreview");
        go.transform.position = new Vector3(0f, -3000f, 0f);
        pvRoot = go.transform;

        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var fcol = floor.GetComponent<Collider>(); if (fcol != null) Destroy(fcol);
        floor.name = "PvFloor";
        floor.transform.SetParent(pvRoot, false);
        floor.transform.localPosition = new Vector3(0f, -0.03f, 0f);
        floor.transform.localScale = new Vector3(4f, 0.06f, 4f);
        var fr = floor.GetComponent<Renderer>();
        if (fr != null) fr.sharedMaterial = matDark;

        // a backdrop behind him, so the silhouette has an edge to read against instead of the flat
        // clear colour the panel used to show
        var back = GameObject.CreatePrimitive(PrimitiveType.Quad);
        var bcol = back.GetComponent<Collider>(); if (bcol != null) Destroy(bcol);
        back.name = "PvBack";
        back.transform.SetParent(pvRoot, false);
        back.transform.localPosition = new Vector3(0f, 1.15f, -1.35f);
        back.transform.localScale = new Vector3(4.4f, 3.2f, 1f);
        var bk = back.GetComponent<Renderer>();
        if (bk != null) bk.sharedMaterial = matDark;

        // The key is directional and casts a soft shadow. A point light on a phone costs a cube map
        // and leaves no contact shadow, which is what made the soldier read as a flat cut-out.
        var key = new GameObject("PvKey");
        key.transform.SetParent(pvRoot, false);
        key.transform.localPosition = new Vector3(1.6f, 2.6f, 1.9f);
        key.transform.localRotation = Quaternion.LookRotation(new Vector3(-1.6f, -2.6f, -1.9f));
        var kl = key.AddComponent<Light>();
        kl.type = LightType.Directional;
        kl.intensity = 1.35f; kl.color = new Color(1f, 0.97f, 0.93f);
        kl.shadows = LightShadows.Soft;
        kl.shadowStrength = 0.85f;
        kl.shadowBias = 0.02f;

        // a cool fill from the other side, so the shadow side still has shape in it
        var fill = new GameObject("PvFill");
        fill.transform.SetParent(pvRoot, false);
        fill.transform.localPosition = new Vector3(-2.4f, 1.7f, 1.6f);
        fill.transform.localRotation = Quaternion.LookRotation(new Vector3(2.4f, -1.7f, -1.6f));
        var fl = fill.AddComponent<Light>();
        fl.type = LightType.Directional;
        fl.intensity = 0.45f; fl.color = new Color(0.62f, 0.70f, 0.86f);

        var rim = new GameObject("PvRim");
        rim.transform.SetParent(pvRoot, false);
        rim.transform.localPosition = new Vector3(-1.8f, 1.9f, -1.8f);
        var rl = rim.AddComponent<Light>();
        rl.type = LightType.Point; rl.range = 9f; rl.intensity = 1.1f; rl.color = new Color(0.85f, 0.15f, 0.18f);

        var camGo = new GameObject("PvCam");
        camGo.transform.SetParent(pvRoot, false);
        camGo.transform.localPosition = new Vector3(0f, 1.04f, 2.12f);
        camGo.transform.localRotation = Quaternion.Euler(3f, 180f, 0f);
        pvCam = camGo.AddComponent<Camera>();
        pvCam.clearFlags = CameraClearFlags.SolidColor;
        pvCam.backgroundColor = new Color(0.055f, 0.058f, 0.068f);
        pvCam.fieldOfView = 34f;
        pvCam.nearClipPlane = 0.1f;
        pvCam.farClipPlane = 12f;
        pvCam.allowHDR = false;
        pvCam.allowMSAA = true;
        pvCam.depth = -50;
        pvRT = new RenderTexture(700, 975, 16, RenderTextureFormat.ARGB32);
        pvRT.antiAliasing = 4;
        pvRT.name = "FrontPreviewRT";
        pvCam.targetTexture = pvRT;
        // it renders a 700x975 four-sample target every frame it is enabled, and the character screen
        // is the only place that picture is used. Off by default, on only while that screen is up.
        pvCam.enabled = false;
        Debug.Log("FRONT: preview rig built");
    }

    void RebuildPreview()
    {
        EnsurePreview();
        pvSig = LookSig();
        if (pvSoldier != null) Destroy(pvSoldier.gameObject);
        var rootGo = new GameObject("PvSoldier");
        rootGo.transform.SetParent(pvRoot, false);
        rootGo.transform.localPosition = Vector3.zero;
        rootGo.transform.localRotation = Quaternion.Euler(0f, pvYaw, 0f);
        pvSoldier = rootGo.transform;
        pvHuman = null;
        try
        {
            pvHuman = Human.Create(rootGo.transform, matSkin, matSkin, matDark, LookUniform, null, LookBody);
        }
        catch (System.Exception e) { Debug.LogWarning("FRONT: preview soldier failed: " + e.Message); }
        if (pvHuman == null) { Debug.LogWarning("FRONT: no soldier model for the preview"); return; }
        if (LookGeared)
        {
            try
            {
                if (lookGear == 0) Human.Dress(pvHuman.visual, LookUniform);
                else Human.Pack(pvHuman.visual, LookUniform);
            }
            catch (System.Exception e) { Debug.LogWarning("FRONT: preview dress failed: " + e.Message); }
            if (lookHelmet == 0)
            {
                var h = Deep(pvHuman.visual, "Helmet");
                if (h != null) h.gameObject.SetActive(false);
            }
        }
        pvHuman.SetBase(Human.A.Idle);
        pvHuman.Tick(0.4f);
        Debug.Log("FRONT: preview soldier color=" + lookColor + " gear=" + lookGear + " helmet=" + lookHelmet
            + " soldierMode=" + pvHuman.soldierMode + " model=" + lookModel + " body=" + LookBody);
    }

    static Transform Deep(Transform t, string token)
    {
        if (t == null) return null;
        if (t.name.IndexOf(token, System.StringComparison.OrdinalIgnoreCase) >= 0) return t;
        for (int i = 0; i < t.childCount; i++)
        {
            var r = Deep(t.GetChild(i), token);
            if (r != null) return r;
        }
        return null;
    }

    void PreviewTick()
    {
        if (pvCam != null && !pvCam.enabled) pvCam.enabled = true;
        if (pvHuman == null) return;
        if (Time.frameCount == pvFrame) return;
        pvFrame = Time.frameCount;
        pvYaw = Mathf.Lerp(pvYaw, pvYawTo, 0.16f);
        if (pvSoldier != null) pvSoldier.localRotation = Quaternion.Euler(0f, pvYaw, 0f);
        // the clock is stopped in this screen, and the animation graph runs on game time, so the
        // soldier is stepped by hand with the real frame time
        try { pvHuman.Tick(Mathf.Min(0.05f, Time.unscaledDeltaTime)); } catch { }
    }

    // A row of controls the second model cannot use reads as disabled instead of pretending to work:
    // the two buttons are drawn first and then veiled, so the label and the edge dim together.
    void DimRow(Rect r) { Fill(r, new Color(0.02f, 0.02f, 0.03f, 0.62f)); }

    // one way out of the character screen, so the "seen" mark and the save cannot drift apart
    void LookExit()
    {
        SaveLook();
        LookDone();
        PlayUi();
        SetState(St.Menu);
    }

    void DrawCustomize()
    {
        float W = Screen.width, H = Screen.height;
        CrimsonBack(0.88f);
        if (UiBtn(new Rect(W * 0.03f, H * 0.04f, H * 0.11f, H * 0.11f), "", "back", false)) { LookExit(); return; }
        Txt(new Rect(0, H * 0.035f, W, H * 0.09f), Loc.T("front.custom"), sBig, FS(0.050f), CInk, TextAnchor.MiddleCenter);
        Divider(W * 0.5f, H * 0.145f, W * 0.026f, Mathf.Max(2f, H * 0.005f), CRedHot);

        if (pvRoot == null || pvSig != LookSig()) RebuildPreview();

        // the stage: the soldier stands on the right, because the interface reads right to left
        // the stage keeps its 560:780 aspect but is sized from the smaller of the two screen sides, so
        // it cannot run off the left of a portrait screen: at 1080x2400 the old height-derived width
        // put pr.x at -222 and the hit rect covered the whole control column
        float ph = Mathf.Min(H * 0.74f, W * 0.60f), pw = ph * (560f / 780f);
        var pr = new Rect(W * 0.975f - pw, H * 0.17f, pw, ph);
        RBox(new Rect(pr.x - 3f, pr.y - 3f, pr.width + 6f, pr.height + 6f), new Color(CRedHot.r, CRedHot.g, CRedHot.b, 0.55f), 4);
        if (pvRT != null) GUI.DrawTexture(pr, pvRT, ScaleMode.ScaleToFit, false);
        else Fill(pr, new Color(0.07f, 0.07f, 0.08f));
        Fill(new Rect(pr.x, pr.yMax - ph * 0.14f, pr.width, ph * 0.14f), new Color(0f, 0f, 0f, 0.45f));
        Txt(new Rect(pr.x, pr.yMax - ph * 0.125f, pr.width, ph * 0.10f), Loc.T("front.drag"), sSmall, FS(0.018f),
            new Color(1f, 1f, 1f, 0.55f), TextAnchor.MiddleCenter);
        // drag across the stage turns him
        var e = Event.current;

        // the controls, one column on the left
        float lx = W * 0.035f, cw = W * 0.665f, y = H * 0.175f, rh = H * 0.088f;
        uiRowH = rh;
        bool geared = lookModel == 0;
        float bw = cw * 0.5f - 8f;

        LookHead(new Rect(lx, y, cw, rh * 0.62f), "person", Loc.T("front.look.shape"), true);
        y += rh * 0.68f;
        // right to left: the geared soldier is the first choice, so he stands on the right
        if (ParaBtn(new Rect(lx + bw + 16f, y, bw, rh * 0.74f), Loc.T("front.shape.soldier"), lookModel == 0, false) && lookModel != 0) { lookModel = 0; SaveLook(); }
        if (ParaBtn(new Rect(lx, y, bw, rh * 0.74f), Loc.T("front.shape.hero"), lookModel == 1, false) && lookModel != 1) { lookModel = 1; SaveLook(); }
        y += rh * 0.96f;

        LookHead(new Rect(lx, y, cw, rh * 0.62f), "palette", Loc.T("front.look.uniform"), true);
        y += rh * 0.68f;
        float dw = cw / 8f - 10f, dh = rh * 0.74f;
        for (int i = 0; i < LookColors.Length; i++)
        {
            // the first colour sits on the right, the way this interface reads
            var sr = new Rect(lx + (LookColors.Length - 1 - i) * (dw + 11f), y, dw, dh);
            RBox(sr, LookColors[i], 3);
            bool sel = i == lookColor;
            if (sel) RBox(new Rect(sr.x - 3f, sr.y - 3f, sr.width + 6f, sr.height + 6f), new Color(CRedHot.r, CRedHot.g, CRedHot.b, 0.95f), 4);
            if (TapDownIn(sr)) { lookColor = i; SaveLook(); PlayUi(); e.Use(); }
            if (sel)
            {
                // the frame alone is easy to lose at this size, so the chosen one also carries a tick,
                // dark on the pale colours and white on the dark ones
                float k = Mathf.Min(sr.width, sr.height) * 0.50f;
                float lum = LookColors[i].r * 0.30f + LookColors[i].g * 0.59f + LookColors[i].b * 0.11f;
                MenuIcon(new Rect(sr.center.x - k * 0.5f, sr.center.y - k * 0.5f, k, k), "check",
                    lum > 0.26f ? new Color(0.05f, 0.05f, 0.06f, 0.92f) : new Color(1f, 1f, 1f, 0.95f));
                Fill(new Rect(sr.x, sr.yMax - 4f, sr.width, 4f), CRedHot);
            }
        }
        y += rh * 0.96f;

        LookHead(new Rect(lx, y, cw, rh * 0.62f), "vest", Loc.T("front.look.gear"), geared);
        y += rh * 0.68f;
        if (ParaBtn(new Rect(lx + bw + 16f, y, bw, rh * 0.74f), Loc.T("front.gear.tac"), geared && lookGear == 0, false) && geared && lookGear != 0) { lookGear = 0; SaveLook(); }
        if (ParaBtn(new Rect(lx, y, bw, rh * 0.74f), Loc.T("front.gear.field"), geared && lookGear == 1, false) && geared && lookGear != 1) { lookGear = 1; SaveLook(); }
        if (!geared) DimRow(new Rect(lx, y, cw, rh * 0.74f));
        y += rh * 0.96f;

        LookHead(new Rect(lx, y, cw, rh * 0.62f), "helmet", Loc.T("front.helmet"), geared);
        y += rh * 0.68f;
        if (ParaBtn(new Rect(lx + bw + 16f, y, bw, rh * 0.74f), Loc.L("ON"), geared && lookHelmet == 1, false) && geared && lookHelmet != 1) { lookHelmet = 1; SaveLook(); }
        if (ParaBtn(new Rect(lx, y, bw, rh * 0.74f), Loc.L("OFF"), geared && lookHelmet == 0, false) && geared && lookHelmet != 0) { lookHelmet = 0; SaveLook(); }
        if (!geared) DimRow(new Rect(lx, y, cw, rh * 0.74f));
        y += rh * 1.06f;
        if (!geared) Txt(new Rect(lx, y, cw, rh * 0.44f), Loc.T("front.gear.only"), sSmall, FS(0.019f), CDim, TextAnchor.MiddleLeft);

        y = H * 0.845f;
        if (ParaBtn(new Rect(lx + bw + 16f, y, bw, rh * 0.86f), Loc.T("front.save"), true, false)) LookExit();
        if (ParaBtn(new Rect(lx, y, bw, rh * 0.86f), Loc.T("front.back"), false, true)) LookExit();
        // the drag is claimed last: the stage is large enough to sit under the column on a portrait
        // screen, and a press claimed by a backdrop is a press the buttons never see
        if (TapDownIn(pr)) activeSlider = 74;
        if (activeSlider == 74 && (e.type == EventType.MouseDrag || e.type == EventType.MouseDown)) pvYawTo += e.delta.x * 0.7f;
        if (TapReleased && activeSlider == 74) activeSlider = 0;
    }

    // A section head that speaks the same icon language as the menu rows: the solid mark sits on the
    // right, where the eye starts in this language, and the label runs into it from the left.
    void LookHead(Rect r, string icon, string label, bool live)
    {
        float ih = r.height;
        var ic = new Rect(r.xMax - ih, r.y, ih, ih);
        MenuIcon(new Rect(ic.x + ih * 0.20f, ic.y + ih * 0.20f, ih * 0.60f, ih * 0.60f), icon,
            live ? CRedHot : new Color(1f, 1f, 1f, 0.20f));
        Txt(new Rect(r.x, r.y, r.width - ih - 10f, r.height), label, sMid, FS(0.028f),
            live ? CInk : CDim, TextAnchor.MiddleRight);
    }

    // ---------------------------------------------------------------- capture hooks
    // The headless capture pass drives these instead of a finger: one call per screen, and the
    // intro can be parked on any second of its timeline so a still can be taken of a beat.
    public void CapFront(int screen)
    {
        try
        {
            switch (screen)
            {
                case 0: SetState(St.Title); break;
                case 1: SetState(St.Menu); break;
                case 2: settingsFrom = St.Menu; SetState(St.Settings); break;
                case 3: CapView(false); SetState(St.Customize); break;
                case 4: ResetIntro(); SetState(St.Intro); break;
            }
            Debug.Log("FRONT: capture screen " + screen + " state=" + state);
        }
        catch (System.Exception e) { Debug.LogWarning("FRONT: capture screen " + screen + " failed " + e.Message); }
    }

    public void CapIntroAt(float t)
    {
        try
        {
            ResetIntro();
            SetState(St.Intro);
            introT = Mathf.Clamp(t, 0f, IntroLen - 0.2f);
            introStarted = false;
            IntroTick(0.016f);
            introT = Mathf.Clamp(t, 0f, IntroLen - 0.2f);
            Debug.Log("FRONT: intro parked at " + introT.ToString("0.0") + "s");
        }
        catch (System.Exception e) { Debug.LogWarning("FRONT: intro park failed " + e.Message); }
    }
}
