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

    // the long build string belongs in the log, not on a start screen
    static string FrontVersion { get { return "BLACKOUT  -  v" + Application.version; } }

    static int lookColor, lookGear, lookHelmet;
    static bool lookLoaded;

    public static Color LookUniform { get { return LookColors[Mathf.Clamp(lookColor, 0, LookColors.Length - 1)]; } }
    public static int LookGear { get { return lookGear; } }
    public static int LookHelmet { get { return lookHelmet; } }

    void LoadLook()
    {
        if (lookLoaded) return;
        lookLoaded = true;
        lookColor = Mathf.Clamp(PlayerPrefs.GetInt("bl_look_color", 0), 0, LookColors.Length - 1);
        lookGear = Mathf.Clamp(PlayerPrefs.GetInt("bl_look_gear", 0), 0, 1);
        lookHelmet = PlayerPrefs.GetInt("bl_look_helmet", 1) == 1 ? 1 : 0;
    }

    void SaveLook()
    {
        PlayerPrefs.SetInt("bl_look_color", lookColor);
        PlayerPrefs.SetInt("bl_look_gear", lookGear);
        PlayerPrefs.SetInt("bl_look_helmet", lookHelmet);
        PlayerPrefs.Save();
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
    }

    // ---------------------------------------------------------------- start screen
    // The agreed start screen: the mark, a dark military backdrop, and one instruction. Nothing else
    // is on it, because the only thing a player should do here is get in.
    void DrawFrontStart()
    {
        float W = Screen.width, H = Screen.height;
        CrimsonBack(0.68f);
        // a thin red rule over the top edge and a soft vignette: the two marks of the approved art
        Fill(new Rect(0, 0, W, Mathf.Max(2f, H * 0.004f)), new Color(CRedHot.r, CRedHot.g, CRedHot.b, 0.85f));

        float lh = H * 0.20f;
        Logo(W * 0.5f - lh * 1.45f, H * 0.315f, lh);
        Txt(new Rect(0, H * 0.525f, W, H * 0.05f), Loc.T("menu.sub"), sSmall, FS(0.022f), CDim, TextAnchor.MiddleCenter);
        Divider(W * 0.5f, H * 0.600f, W * 0.030f, Mathf.Max(2f, H * 0.005f), CRedHot);

        float pulse = 0.5f + 0.5f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 1.6f));
        Txt(new Rect(0, H * 0.660f, W, H * 0.10f), Loc.T("start.tap"), sBig, FS(0.058f),
            new Color(1f, 1f, 1f, 0.45f + 0.55f * pulse), TextAnchor.MiddleCenter);

        Txt(new Rect(W * 0.04f, H * 0.925f, W * 0.5f, H * 0.04f), FrontVersion, sSmall, FS(0.019f),
            new Color(1f, 1f, 1f, 0.28f), TextAnchor.MiddleLeft);
        Txt(new Rect(W * 0.54f, H * 0.925f, W * 0.42f, H * 0.04f), Loc.T("intro.unit"), sSmall, FS(0.019f),
            new Color(1f, 1f, 1f, 0.28f), TextAnchor.MiddleRight);

        var e = Event.current;
        if (e.type == EventType.MouseDown) { PlayUi(); SetState(St.Menu); e.Use(); }
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) SetState(St.Menu);
    }

    // ---------------------------------------------------------------- main menu
    // Four entries, one column, centred: play, the soldier, the settings, and the way out. This is
    // the list he agreed to, so there is no fifth entry and no second way into a match.
    float exitAskAt = -99f;
    void DrawFrontMenu()
    {
        float W = Screen.width, H = Screen.height;
        CrimsonBack(0.56f);
        Logo(W * 0.035f, H * 0.055f, H * 0.13f);
        Txt(new Rect(0, H * 0.115f, W, H * 0.085f), Loc.T("menu.title"), sBig, FS(0.052f), CInk, TextAnchor.MiddleCenter);
        Txt(new Rect(0, H * 0.200f, W, H * 0.045f), Loc.T("menu.sub"), sSmall, FS(0.021f), CDim, TextAnchor.MiddleCenter);
        Divider(W * 0.5f, H * 0.268f, W * 0.026f, Mathf.Max(2f, H * 0.005f), CRedHot);

        float bw = W * 0.250f, bh = H * 0.072f, gap = bh * 1.30f;
        float x = W * 0.5f - bw * 0.5f, y = H * 0.315f;
        if (ParaBtn(new Rect(x, y, bw, bh * 1.16f), Loc.T("menu.play"), true, true)) FrontPlay();
        if (ParaBtn(new Rect(x, y + gap * 1.32f, bw, bh), Loc.T("front.custom"), false, true)) { CapView(false); SetState(St.Customize); }
        if (ParaBtn(new Rect(x, y + gap * 2.32f, bw, bh), Loc.T("menu.settings"), false, true)) { settingsFrom = St.Menu; SetState(St.Settings); }
        // the way out asks once: a thumb resting on the glass should not close the game
        bool asking = Time.unscaledTime - exitAskAt < 3.5f;
        if (ParaBtn(new Rect(x, y + gap * 3.32f, bw, bh), asking ? Loc.T("front.exit.confirm") : Loc.T("front.exit"), false, false))
        {
            if (asking) { Application.Quit(); }
            else exitAskAt = Time.unscaledTime;
        }
        PlayerCard(W - W * 0.255f, H * 0.855f, W * 0.225f, H * 0.095f);
        Txt(new Rect(W * 0.035f, H * 0.925f, W * 0.4f, H * 0.04f), FrontVersion, sSmall, FS(0.019f),
            new Color(1f, 1f, 1f, 0.26f), TextAnchor.MiddleLeft);
    }

    // ---------------------------------------------------------------- settings
    // What he asked for and nothing else: the graphics preset, the frame rate, how fast the look
    // turns under a thumb, and the two audio levels. Every row applies the moment it moves.
    void DrawFrontSettings()
    {
        float W = Screen.width, H = Screen.height;
        CrimsonBack(0.86f);
        if (UiBtn(new Rect(W * 0.03f, H * 0.04f, H * 0.11f, H * 0.11f), "", "back", false)) { SetState(settingsFrom); return; }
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

        var key = new GameObject("PvKey");
        key.transform.SetParent(pvRoot, false);
        key.transform.localPosition = new Vector3(1.5f, 2.3f, 1.6f);
        var kl = key.AddComponent<Light>();
        kl.type = LightType.Point; kl.range = 9f; kl.intensity = 2.4f; kl.color = new Color(1f, 0.96f, 0.90f);

        var rim = new GameObject("PvRim");
        rim.transform.SetParent(pvRoot, false);
        rim.transform.localPosition = new Vector3(-1.8f, 1.9f, -1.8f);
        var rl = rim.AddComponent<Light>();
        rl.type = LightType.Point; rl.range = 9f; rl.intensity = 1.5f; rl.color = new Color(0.85f, 0.15f, 0.18f);

        var camGo = new GameObject("PvCam");
        camGo.transform.SetParent(pvRoot, false);
        camGo.transform.localPosition = new Vector3(0f, 1.02f, 2.55f);
        camGo.transform.localRotation = Quaternion.Euler(4f, 180f, 0f);
        pvCam = camGo.AddComponent<Camera>();
        pvCam.clearFlags = CameraClearFlags.SolidColor;
        pvCam.backgroundColor = new Color(0.055f, 0.058f, 0.068f);
        pvCam.fieldOfView = 36f;
        pvCam.nearClipPlane = 0.1f;
        pvCam.farClipPlane = 12f;
        pvCam.allowHDR = false;
        pvCam.allowMSAA = true;
        pvCam.depth = -50;
        pvRT = new RenderTexture(560, 780, 16, RenderTextureFormat.ARGB32);
        pvRT.antiAliasing = 2;
        pvRT.name = "FrontPreviewRT";
        pvCam.targetTexture = pvRT;
        Debug.Log("FRONT: preview rig built");
    }

    void RebuildPreview()
    {
        EnsurePreview();
        pvSig = lookColor * 100 + lookGear * 10 + lookHelmet;
        if (pvSoldier != null) Destroy(pvSoldier.gameObject);
        var rootGo = new GameObject("PvSoldier");
        rootGo.transform.SetParent(pvRoot, false);
        rootGo.transform.localPosition = Vector3.zero;
        rootGo.transform.localRotation = Quaternion.Euler(0f, pvYaw, 0f);
        pvSoldier = rootGo.transform;
        pvHuman = null;
        try
        {
            pvHuman = Human.Create(rootGo.transform, matSkin, matSkin, matDark, LookUniform, null);
        }
        catch (System.Exception e) { Debug.LogWarning("FRONT: preview soldier failed: " + e.Message); }
        if (pvHuman == null) { Debug.LogWarning("FRONT: no soldier model for the preview"); return; }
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
        pvHuman.SetBase(Human.A.Idle);
        pvHuman.Tick(0.4f);
        Debug.Log("FRONT: preview soldier color=" + lookColor + " gear=" + lookGear + " helmet=" + lookHelmet
            + " soldierMode=" + pvHuman.soldierMode);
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
        if (pvHuman == null) return;
        if (Time.frameCount == pvFrame) return;
        pvFrame = Time.frameCount;
        pvYaw = Mathf.Lerp(pvYaw, pvYawTo, 0.16f);
        if (pvSoldier != null) pvSoldier.localRotation = Quaternion.Euler(0f, pvYaw, 0f);
        // the clock is stopped in this screen, and the animation graph runs on game time, so the
        // soldier is stepped by hand with the real frame time
        try { pvHuman.Tick(Mathf.Min(0.05f, Time.unscaledDeltaTime)); } catch { }
    }

    void DrawCustomize()
    {
        float W = Screen.width, H = Screen.height;
        CrimsonBack(0.88f);
        if (UiBtn(new Rect(W * 0.03f, H * 0.04f, H * 0.11f, H * 0.11f), "", "back", false)) { SetState(St.Menu); return; }
        Txt(new Rect(0, H * 0.055f, W, H * 0.09f), Loc.T("front.custom"), sBig, FS(0.052f), CInk, TextAnchor.MiddleCenter);
        Divider(W * 0.5f, H * 0.152f, W * 0.026f, Mathf.Max(2f, H * 0.005f), CRedHot);

        if (pvRoot == null || pvSig != lookColor * 100 + lookGear * 10 + lookHelmet) RebuildPreview();

        // the stage: the preview texture sits in a framed panel on the left
        float ph = H * 0.70f, pw = ph * (560f / 780f);
        var pr = new Rect(W * 0.07f, H * 0.205f, pw, ph);
        RBox(new Rect(pr.x - 3f, pr.y - 3f, pr.width + 6f, pr.height + 6f), new Color(CRedHot.r, CRedHot.g, CRedHot.b, 0.55f), 4);
        if (pvRT != null) GUI.DrawTexture(pr, pvRT, ScaleMode.ScaleToFit, false);
        else Fill(pr, new Color(0.07f, 0.07f, 0.08f));
        Fill(new Rect(pr.x, pr.yMax - ph * 0.16f, pr.width, ph * 0.16f), new Color(0f, 0f, 0f, 0.45f));
        Txt(new Rect(pr.x, pr.yMax - ph * 0.145f, pr.width, ph * 0.12f), Loc.T("front.drag"), sSmall, FS(0.019f),
            new Color(1f, 1f, 1f, 0.55f), TextAnchor.MiddleCenter);
        // drag across the stage turns him
        var e = Event.current;
        if (e.type == EventType.MouseDown && pr.Contains(ToUi(e.mousePosition))) activeSlider = 74;
        if (activeSlider == 74 && (e.type == EventType.MouseDrag || e.type == EventType.MouseDown))
            pvYawTo += e.delta.x * 0.7f;
        if (e.type == EventType.MouseUp && activeSlider == 74) activeSlider = 0;

        // the controls, one column on the right
        float lx = W * 0.56f, cw = W * 0.38f, y = H * 0.215f, rh = H * 0.095f;
        uiRowH = rh;

        Txt(new Rect(lx, y, cw, rh * 0.8f), Loc.T("front.look.uniform"), sMid, FS(0.030f), CInk, TextAnchor.MiddleLeft);
        y += rh * 0.86f;
        float dw = cw / 4f - 9f, dh = rh * 0.52f;
        for (int i = 0; i < LookColors.Length; i++)
        {
            int cxi = i % 4, cyi = i / 4;
            var sr = new Rect(lx + cxi * (dw + 11f), y + cyi * (dh + 9f), dw, dh);
            RBox(sr, LookColors[i], 3);
            if (i == lookColor) RBox(new Rect(sr.x - 3f, sr.y - 3f, sr.width + 6f, sr.height + 6f), new Color(CRedHot.r, CRedHot.g, CRedHot.b, 0.95f), 4);
            bool inside = sr.Contains(ToUi(e.mousePosition));
            if (inside && e.type == EventType.MouseDown) { lookColor = i; SaveLook(); PlayUi(); e.Use(); }
            if (i == lookColor) Fill(new Rect(sr.x, sr.yMax - 4f, sr.width, 4f), CRedHot);
        }
        y += rh * 1.05f + dh;

        Txt(new Rect(lx, y, cw, rh * 0.8f), Loc.T("front.look.gear"), sMid, FS(0.030f), CInk, TextAnchor.MiddleLeft);
        y += rh * 0.86f;
        float gw = cw / 2f - 6f;
        if (ParaBtn(new Rect(lx, y, gw, rh * 0.78f), Loc.T("front.gear.tac"), lookGear == 0, false) && lookGear != 0) { lookGear = 0; SaveLook(); }
        if (ParaBtn(new Rect(lx + gw + 12f, y, gw, rh * 0.78f), Loc.T("front.gear.field"), lookGear == 1, false) && lookGear != 1) { lookGear = 1; SaveLook(); }
        y += rh * 1.05f;

        Txt(new Rect(lx, y, cw, rh * 0.8f), Loc.T("front.helmet"), sMid, FS(0.030f), CInk, TextAnchor.MiddleLeft);
        y += rh * 0.86f;
        if (ParaBtn(new Rect(lx, y, gw, rh * 0.78f), Loc.L("ON"), lookHelmet == 1, false) && lookHelmet != 1) { lookHelmet = 1; SaveLook(); }
        if (ParaBtn(new Rect(lx + gw + 12f, y, gw, rh * 0.78f), Loc.L("OFF"), lookHelmet == 0, false) && lookHelmet != 0) { lookHelmet = 0; SaveLook(); }
        y = H * 0.825f;

        float bw = cw * 0.5f - 8f;
        if (ParaBtn(new Rect(lx, y, bw, rh * 0.92f), Loc.T("front.save"), true, false)) { SaveLook(); PlayUi(); SetState(St.Menu); }
        if (ParaBtn(new Rect(lx + bw + 16f, y, bw, rh * 0.92f), Loc.T("front.back"), false, true)) SetState(St.Menu);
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
