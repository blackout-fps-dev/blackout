using System;
using System.Collections.Generic;
using UnityEngine;

// Persistent settings, display detection, procedural icons and placeholder audio.
public static class FpsSettings
{
    public static bool hdrOn = true;
    public static int preset = 3;          // 0 low, 1 medium, 2 high, 3 ultra, 4 custom
    public static int fpsCap = 60;
    public static float resScale = 1f;
    public static int shadows = 3;         // 0 off, 1 low, 2 medium, 3 high
    public static int msaa = 4;            // 0, 2, 4
    public static bool vignette = true;
    public static bool showFps = true;
    public static float master = 0.9f, fx = 1f, music = 0.5f, voice = 1f, sens = 1f, hud = 1f;
    public static bool musicMute = false;   // the theme's mute, separate from its slider
    public static int maxHz = 60;
    public static int perfMode = 1;        // 0 performance, 1 balanced, 2 battery, 3 auto-detect
    // gameplay, accessibility and language options
    public static int difficulty = 1, blood = 2, hudSize = 1, autoAim = 0, crosshair = 1, minimap = 1, shake = 2;
    public static int colorblind = 0, subtitles = 1, vibration = 1, language = 0, subtitleLang = 0;
    public static float fontScale = 1f, contrast = 1f, adsSens = 1f, touchSens = 1f, fov = 65f, brightness = 1f;
    public static bool invertY = false, showHitDir = true;
    // touch layout, draw distance and the footstep bus
    public static int hudLayout = 0;                     // 0 right handed, 1 left handed
    public static int hudStyle = 0;                      // 0 NEON ALEX (default), 1 HAZARD, 2 CRT GREEN, 3 KHAT
    public static int motionFeel = 0;                    // 0 the shipped movement feel, 1 the lighter one
    public static int soldierVoice = 0;                  // 0 boy (default), 1 girl: which set of ten lines the squad speaks
    public static float hudOffX = 0f, hudOffY = 0f;      // -0.06..0.06 of the screen
    public static float viewDist = 120f;                 // metres before the fog closes
    public static float particleBudget = 1f;             // share of the authored particles this level pays for
    public static int movingCap = 24;                    // moving bodies the level keeps alive
    public static int texLimit = 0;                      // mip levels dropped, 1 is half resolution
    public static bool viewDirty;                        // a preset moved the view distance, the camera applies it
    public static float footsteps = 1f;
    public static int bloom = 1;            // 0 off, 1 low, 2 high
    // the HDR tier, its own control and not a side effect of the preset: 0 off (LDR, no bloom),
    // 1 medium (HDR target, ACES, half-res bloom), 2 high (full-res bloom, five iterations).
    // Medium is the default because he asked for HDR; Off is what he switches to if the frames drop.
    public static int hdr = 1;
    public static int weaponAnim = 0;       // 0 FAST (shipped movement), 1 IDEAL (the authored pair, when it is in the build)
    public static bool grade = true;        // tonemap + colour grading
    // ---- the hour --------------------------------------------------------------------------------
    // THE ONE SWITCH THE LIGHT ANSWERS TO. It was a compile-time constant on FpsGame, so a build was one
    // hour for ever and no setting could reach it; worse, the grade wrote the night over the day rig on
    // every launch, which is the black picture he kept seeing. Persisted, and read by FpsGame.DayLight,
    // BuildLighting, the grade and the post stack, so there is exactly one answer to "what hour is it".
    public static bool nightLook = true;

    // A CHANGE OF HOUR RELIGHTS THE SCENE NOW, because a light rig cannot be recoloured after the fact:
    // the sun, the ambient, the fog and the grade were all placed at boot. FpsGame.Relight rebuilds
    // exactly those and nothing else, and if no game is running the setting simply applies next launch.
    public static void SetTimeOfDay(bool night)
    {
        nightLook = night;
        PlayerPrefs.SetInt("night", night ? 1 : 0);
        PlayerPrefs.Save();
        FpsGame.RelightNow();
    }
    public static int nativeW, nativeH;
    public static readonly List<int> caps = new List<int>();
    static int appliedW = -1, appliedH = -1;

    // The one thing the weapon code should read: IDEAL only when it was chosen AND the clips are
    // really here, so a missing or renamed clip degrades to the shipped movement instead of nothing.
    public static bool UseIdealWeaponAnim { get { return weaponAnim == 1 && WeaponAnimIdeal; } }

    // Is the authored pistol pair in this build? Probed once: the settings screen asks every frame.
    static int idealProbe = -1;
    public static bool WeaponAnimIdeal
    {
        get
        {
            if (idealProbe < 0) idealProbe = Resources.Load<AnimationClip>("Mixamo/fp_pistol_ideal") != null ? 1 : 0;
            return idealProbe == 1;
        }
    }

    public static void DetectDisplay()
    {
        int mx = 60;
        try
        {
            foreach (var r in Screen.resolutions) { int hz = Mathf.RoundToInt((float)r.refreshRateRatio.value); if (hz > mx) mx = hz; }
            int cur = Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
            if (cur > mx) mx = cur;
        }
        catch (Exception) { }
        maxHz = mx;
        caps.Clear();
        foreach (int c in new[] { 30, 60, 90, 120 }) if (c <= maxHz + 2) caps.Add(c);
        if (caps.Count == 0) caps.Add(30);
        nativeW = Display.main.systemWidth; nativeH = Display.main.systemHeight;
        if (nativeW <= 0 || nativeH <= 0) { nativeW = Screen.width; nativeH = Screen.height; }
        if (!caps.Contains(fpsCap)) { int best = caps[0]; foreach (int c in caps) if (c <= fpsCap) best = c; fpsCap = best; }
    }

    public static void Load()
    {
        preset = PlayerPrefs.GetInt("preset", 2); ApplyLevelTable(preset);
        fpsCap = PlayerPrefs.GetInt("fpsCap", 60);
        resScale = PlayerPrefs.GetFloat("resScale", 0.85f);
        shadows = PlayerPrefs.GetInt("shadows", 3);
        msaa = PlayerPrefs.GetInt("msaa", 2);
        vignette = PlayerPrefs.GetInt("vignette", 1) == 1;
        showFps = PlayerPrefs.GetInt("showFps", 1) == 1;
        weaponAnim = PlayerPrefs.GetInt("weaponAnim", 0);
        // a saved IDEAL that this build cannot honour falls back to FAST here, quietly: a setting
        // that points at a clip the build does not carry must never leave a weapon unposed
        if (weaponAnim == 1 && !WeaponAnimIdeal) weaponAnim = 0;
        master = PlayerPrefs.GetFloat("master", 0.9f); fx = PlayerPrefs.GetFloat("fx", 1f);
        music = PlayerPrefs.GetFloat("music", 0.5f); voice = PlayerPrefs.GetFloat("voice", 1f);
        musicMute = PlayerPrefs.GetInt("musicMute", 0) == 1;
        sens = PlayerPrefs.GetFloat("sens", 1f); hud = PlayerPrefs.GetFloat("hud", 1f);
        perfMode = PlayerPrefs.GetInt("perfMode", 1);
        difficulty = PlayerPrefs.GetInt("difficulty", 1); blood = PlayerPrefs.GetInt("blood", 2);
        hudSize = PlayerPrefs.GetInt("hudSize", 1); autoAim = PlayerPrefs.GetInt("autoAim", 1);
        crosshair = PlayerPrefs.GetInt("crosshair", 1); minimap = PlayerPrefs.GetInt("minimap", 1);
        shake = PlayerPrefs.GetInt("shake", 2); colorblind = PlayerPrefs.GetInt("colorblind", 0);
        subtitles = PlayerPrefs.GetInt("subtitles", 1); vibration = PlayerPrefs.GetInt("vibration", 1);
        language = PlayerPrefs.GetInt("language", 0); subtitleLang = PlayerPrefs.GetInt("subtitleLang", 0);
        fontScale = PlayerPrefs.GetFloat("fontScale", 1f); contrast = PlayerPrefs.GetFloat("contrast", 1f);
        adsSens = PlayerPrefs.GetFloat("adsSens", 1f); touchSens = PlayerPrefs.GetFloat("touchSens", 1f);
        fov = PlayerPrefs.GetFloat("fov", 65f); brightness = PlayerPrefs.GetFloat("brightness", 1f);
        invertY = PlayerPrefs.GetInt("invertY", 0) == 1; showHitDir = PlayerPrefs.GetInt("showHitDir", 1) == 1;
        hudLayout = PlayerPrefs.GetInt("hudLayout", 0);
        hudStyle = Mathf.Clamp(PlayerPrefs.GetInt("hudStyle", 0), 0, HudTheme.All.Length - 1);
        motionFeel = Mathf.Clamp(PlayerPrefs.GetInt("motionFeel", 0), 0, 1);
        soldierVoice = Mathf.Clamp(PlayerPrefs.GetInt("soldierVoice", 0), 0, 1); SoldierVoice.Apply();
        hudOffX = PlayerPrefs.GetFloat("hudOffX", 0f); hudOffY = PlayerPrefs.GetFloat("hudOffY", 0f);
        viewDist = PlayerPrefs.GetFloat("viewDist", 120f); footsteps = PlayerPrefs.GetFloat("footsteps", 1f);
        bloom = PlayerPrefs.GetInt("bloom", 1); grade = PlayerPrefs.GetInt("grade", 1) == 1;
        hdr = Mathf.Clamp(PlayerPrefs.GetInt("hdr", 1), 0, 2);
        nightLook = PlayerPrefs.GetInt("night", 1) == 1;
        DetectDisplay();
    }

    public static void Save()
    {
        PlayerPrefs.SetInt("preset", preset); PlayerPrefs.SetInt("fpsCap", fpsCap); PlayerPrefs.SetFloat("resScale", resScale);
        PlayerPrefs.SetInt("night", nightLook ? 1 : 0);
        PlayerPrefs.SetInt("shadows", shadows); PlayerPrefs.SetInt("msaa", msaa);
        PlayerPrefs.SetInt("vignette", vignette ? 1 : 0); PlayerPrefs.SetInt("showFps", showFps ? 1 : 0);
        PlayerPrefs.SetInt("weaponAnim", weaponAnim);
        PlayerPrefs.SetFloat("master", master); PlayerPrefs.SetFloat("fx", fx); PlayerPrefs.SetFloat("music", music); PlayerPrefs.SetFloat("voice", voice);
        PlayerPrefs.SetInt("musicMute", musicMute ? 1 : 0);
        PlayerPrefs.SetFloat("sens", sens); PlayerPrefs.SetFloat("hud", hud); PlayerPrefs.SetInt("perfMode", perfMode);
        PlayerPrefs.SetInt("difficulty", difficulty); PlayerPrefs.SetInt("blood", blood);
        PlayerPrefs.SetInt("hudSize", hudSize); PlayerPrefs.SetInt("autoAim", autoAim);
        PlayerPrefs.SetInt("crosshair", crosshair); PlayerPrefs.SetInt("minimap", minimap);
        PlayerPrefs.SetInt("shake", shake); PlayerPrefs.SetInt("colorblind", colorblind);
        PlayerPrefs.SetInt("subtitles", subtitles); PlayerPrefs.SetInt("vibration", vibration);
        PlayerPrefs.SetInt("language", language); PlayerPrefs.SetInt("subtitleLang", subtitleLang);
        PlayerPrefs.SetFloat("fontScale", fontScale); PlayerPrefs.SetFloat("contrast", contrast);
        PlayerPrefs.SetFloat("adsSens", adsSens); PlayerPrefs.SetFloat("touchSens", touchSens);
        PlayerPrefs.SetFloat("fov", fov); PlayerPrefs.SetFloat("brightness", brightness);
        PlayerPrefs.SetInt("invertY", invertY ? 1 : 0); PlayerPrefs.SetInt("showHitDir", showHitDir ? 1 : 0);
        PlayerPrefs.SetInt("hudLayout", hudLayout); PlayerPrefs.SetInt("hudStyle", hudStyle);
        PlayerPrefs.SetInt("motionFeel", motionFeel);
        PlayerPrefs.SetInt("soldierVoice", soldierVoice);
        PlayerPrefs.SetFloat("hudOffX", hudOffX); PlayerPrefs.SetFloat("hudOffY", hudOffY);
        PlayerPrefs.SetFloat("viewDist", viewDist); PlayerPrefs.SetFloat("footsteps", footsteps);
        PlayerPrefs.SetInt("bloom", bloom); PlayerPrefs.SetInt("grade", grade ? 1 : 0);
        PlayerPrefs.SetInt("hdr", hdr);
        PlayerPrefs.Save();
    }

    // Picks a preset the phone can actually hold: cores, RAM, GPU memory and max texture size.
    public static int AutoPreset()
    {
        int score = 0;
        score += SystemInfo.processorCount >= 8 ? 2 : SystemInfo.processorCount >= 6 ? 1 : 0;
        score += SystemInfo.systemMemorySize >= 6000 ? 2 : SystemInfo.systemMemorySize >= 4000 ? 1 : 0;
        score += SystemInfo.graphicsMemorySize >= 1500 ? 2 : SystemInfo.graphicsMemorySize >= 800 ? 1 : 0;
        score += SystemInfo.maxTextureSize >= 8192 ? 1 : 0;
        // Ultra stays in the menu but is never picked for the phone: at native resolution with 4x
        // MSAA and HDR the frame rate is the first thing to go, and frames come first here.
        // A mid phone is the phone the game is designed around, so it gets the middle level: the one
        // that has shadows, colour and particles but is not chasing the top step. Only a phone with
        // everything to spare gets high, and a weak one drops to the bottom step rather than being
        // refused. Ultra is never picked automatically.
        if (score >= 6) return 2;
        if (score >= 3) return 1;
        return 0;
    }

    public static string DeviceLine()
    {
        return SystemInfo.graphicsDeviceName + "  |  " + SystemInfo.processorCount + " cores  |  " +
               SystemInfo.systemMemorySize + " MB RAM  |  GPU " + SystemInfo.graphicsMemorySize + " MB";
    }

    // performance first, battery first, or the automatic pick
    public static void ApplyPerfMode()
    {
        switch (perfMode)
        {
            case 0: ApplyPreset(1); fpsCap = 60; resScale = 0.75f; shadows = 2; msaa = 0; break;
            case 1: ApplyPreset(AutoPreset()); fpsCap = 60; break;
            case 2: ApplyPreset(0); fpsCap = 30; resScale = 0.6f; shadows = 1; msaa = 0; break;
            default: ApplyPreset(AutoPreset()); fpsCap = 60; break;
        }
        if (!caps.Contains(fpsCap)) { int best = caps[0]; foreach (int c in caps) if (c <= fpsCap) best = c; fpsCap = best; }
    }

    // Puts gameplay, accessibility and language options back to their defaults.
    public static void ResetAll()
    {
        difficulty = 1; blood = 2; hudSize = 1; autoAim = 0; crosshair = 1; minimap = 1; shake = 2;
        colorblind = 0; subtitles = 1; vibration = 1; language = 0; subtitleLang = 0;
        fontScale = 1f; contrast = 1f; adsSens = 1f; touchSens = 1f; fov = 65f; brightness = 1f;
        invertY = false; showHitDir = true; perfMode = 1; sens = 1f; hud = 1f;
        hudLayout = 0; hudStyle = 0; motionFeel = 0; hudOffX = 0f; hudOffY = 0f; viewDist = 120f; footsteps = 1f; bloom = 1; grade = true; hdr = 1;
        soldierVoice = 0; SoldierVoice.Apply();
        master = 0.9f; fx = 1f; music = 0.5f; voice = 1f; showFps = true; vignette = true;
        ApplyPreset(2); Apply(); Save();
    }

    public static void ApplyPreset(int p)
    {
        preset = p;
        switch (p)
        {
            case 0: resScale = 0.65f; shadows = 1; msaa = 0; vignette = false; break;
            case 1: resScale = 0.85f; shadows = 2; msaa = 2; vignette = true; break;
            case 2: resScale = 0.85f; shadows = 3; msaa = 2; vignette = true; break;
            default: resScale = 1f; shadows = 3; msaa = 4; vignette = true; break;
        }
        ApplyLevelTable(p);
    }

    // Everything a level owns besides resolution and shadows. It is one table on purpose: the four
    // levels are a promise to the player, and a knob that lives somewhere else drifts away from it.
    // Not persisted: the preset is what is stored, so these follow it every time it is read back.
    public static void ApplyLevelTable(int p)
    {
        // The spread is deliberately wide. A weak phone has to survive on the bottom step, so that
        // step gives up everything it can; the top step is the one that is allowed to look like the
        // thing he asked for. The middle two are the ones most phones actually run.
        switch (p)
        {
            case 0: viewDist = 70f;  bloom = 0; particleBudget = 0.30f; movingCap = 10; texLimit = 1; resScale = 0.55f; break;
            case 1: viewDist = 130f; bloom = 1; particleBudget = 0.70f; movingCap = 16; texLimit = 0; resScale = 0.85f; break;
            case 2: viewDist = 180f; bloom = 1; particleBudget = 0.90f; movingCap = 24; texLimit = 0; resScale = 0.90f; break;
            default: viewDist = 240f; bloom = 2; particleBudget = 1f; movingCap = 32; texLimit = 0; resScale = 1f; break;
        }
        viewDirty = true;
    }

    // The scale the current preset asks for: the ceiling the adaptive scaler may climb back to once
    // the phone has headroom again. Custom returns the live value, so a manual choice is not fought.
    public static float TargetScale()
    {
        switch (preset) { case 0: return 0.65f; case 1: return 0.85f; case 2: return 0.85f; case 3: return 1f; default: return resScale; }
    }

    public static void Apply()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = fpsCap;
        QualitySettings.antiAliasing = msaa;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
        ApplySceneShadows(mood);
        // half the texture on the low level: the cheapest pixels a phone can buy, and the one the
        // adaptive scaler never touches because it is a choice, not a reaction to heat
        QualitySettings.globalTextureMipmapLimit = texLimit;
        viewDirty = true;
        ApplyResolution();
        // HDR is what makes the bloom and the tone map read on a wide range instead of clipping at
        // white. It is on from the high preset up, and the build says out loud which preset the phone
        // was given, so the setting is a log line and not a claim.
        hdrOn = preset >= 2;
        Debug.Log("PRESET: level=" + preset + " hdr=" + hdrOn + " shadows=" + shadows +
                  " shadowDistance=" + QualitySettings.shadowDistance + " pixelLights=" +
                  QualitySettings.pixelLightCount + " msaa=" + msaa + " cap=" + fpsCap);
    }

    // The scene asks for a mood; the quality level says what it can afford. Before this, map setup
    // wrote shadow numbers of its own and won every argument with the preset, so choosing Ultra still
    // left the yard on a 55 m shadow distance. The level is the authority now and the scene only
    // picks between three moods.
    public const int MoodDay = 0, MoodNight = 1, MoodPlain = 2;
    public static int mood = MoodDay;

    public static void ApplySceneShadows(int m)
    {
        mood = m;
        if (shadows <= 0) { QualitySettings.shadows = ShadowQuality.Disable; return; }
        QualitySettings.shadows = shadows == 1 ? ShadowQuality.HardOnly : ShadowQuality.All;
        QualitySettings.shadowResolution = shadows >= 3 ? ShadowResolution.High : ShadowResolution.Medium;
        // Four cascades is four passes over the same soldiers. Two covers the platform and the street
        // above it and costs half as much, and the distance is what the eye actually reads.
        QualitySettings.shadowCascades = shadows == 1 ? 1 : 2;
        // night needs the moon's shadow to reach across the open yard, the plain path is the flat
        // fallback with no stack behind it, and day sits between the two
        float mul = m == MoodNight ? 1.6f : (m == MoodPlain ? 0.45f : 1f);
        // 20 / 36 / 60: the bottom step barely shades, the top step reaches across the street and the
        // far pavement, which is the difference he will actually see between the levels
        QualitySettings.shadowDistance = Mathf.Round((shadows == 1 ? 20f : shadows == 2 ? 36f : 60f) * mul);
        int lights = preset <= 0 ? 2 : preset == 1 ? 4 : preset == 2 ? 6 : 8;
        QualitySettings.pixelLightCount = m == MoodPlain ? Mathf.Min(2, lights) : lights;
    }

    public static void ApplyResolution()
    {
        int w = Mathf.Max(640, Mathf.RoundToInt(nativeW * resScale)), h = Mathf.Max(360, Mathf.RoundToInt(nativeH * resScale));
        if (resScale >= 0.999f) { w = nativeW; h = nativeH; }
        if (w == appliedW && h == appliedH) return;
        appliedW = w; appliedH = h;
        Screen.SetResolution(w, h, FullScreenMode.FullScreenWindow);
    }
}

// ------------------------------------------------------------------ icons
// One visual language: same stroke width, drawn from lines, arcs and discs.
public static class FpsIcons
{
    const int N = 96;
    const float Stroke = 0.075f;
    static Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
    static List<Func<Vector2, float>> prims;

    static float SegD(Vector2 p, Vector2 a, Vector2 b) { var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude); return (p - (a + ab * t)).magnitude - Stroke / 2f; }
    static void Seg(float x0, float y0, float x1, float y1) { var a = new Vector2(x0, y0); var b = new Vector2(x1, y1); prims.Add(p => SegD(p, a, b)); }
    static void Poly(params float[] xy) { for (int i = 0; i + 3 < xy.Length; i += 2) Seg(xy[i], xy[i + 1], xy[i + 2], xy[i + 3]); }
    static void Ring(float cx, float cy, float r) { var c = new Vector2(cx, cy); prims.Add(p => Mathf.Abs((p - c).magnitude - r) - Stroke / 2f); }
    static void Disc(float cx, float cy, float r) { var c = new Vector2(cx, cy); prims.Add(p => (p - c).magnitude - r); }
    static void Arc(float cx, float cy, float r, float a0, float a1)
    {
        var c = new Vector2(cx, cy);
        prims.Add(p =>
        {
            var d = p - c; float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg; if (ang < a0) ang += 360f; if (ang > a1 + 360f) ang -= 360f;
            if (ang >= a0 && ang <= a1) return Mathf.Abs(d.magnitude - r) - Stroke / 2f;
            var e0 = c + new Vector2(Mathf.Cos(a0 * Mathf.Deg2Rad), Mathf.Sin(a0 * Mathf.Deg2Rad)) * r;
            var e1 = c + new Vector2(Mathf.Cos(a1 * Mathf.Deg2Rad), Mathf.Sin(a1 * Mathf.Deg2Rad)) * r;
            return Mathf.Min((p - e0).magnitude, (p - e1).magnitude) - Stroke / 2f;
        });
    }
    static void Tri(float x0, float y0, float x1, float y1, float x2, float y2)
    {
        var a = new Vector2(x0, y0); var b = new Vector2(x1, y1); var c = new Vector2(x2, y2);
        prims.Add(p =>
        {
            float d = Mathf.Min(SegD(p, a, b), Mathf.Min(SegD(p, b, c), SegD(p, c, a)));
            float s1 = Cross(b - a, p - a), s2 = Cross(c - b, p - b), s3 = Cross(a - c, p - c);
            bool inside = (s1 >= 0 && s2 >= 0 && s3 >= 0) || (s1 <= 0 && s2 <= 0 && s3 <= 0);
            return inside ? Mathf.Min(d, -0.001f) : d;
        });
    }
    static float Cross(Vector2 a, Vector2 b) { return a.x * b.y - a.y * b.x; }

    static void Define(string name)
    {
        switch (name)
        {
            case "play": Tri(0.34f, 0.24f, 0.34f, 0.76f, 0.78f, 0.5f); break;
            case "pause": Seg(0.38f, 0.28f, 0.38f, 0.72f); Seg(0.62f, 0.28f, 0.62f, 0.72f); break;
            case "gear":
                Ring(0.5f, 0.5f, 0.24f); Ring(0.5f, 0.5f, 0.09f);
                for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; Seg(0.5f + Mathf.Cos(a) * 0.27f, 0.5f + Mathf.Sin(a) * 0.27f, 0.5f + Mathf.Cos(a) * 0.37f, 0.5f + Mathf.Sin(a) * 0.37f); }
                break;
            case "restart": Arc(0.5f, 0.5f, 0.27f, 50f, 330f); Tri(0.66f, 0.84f, 0.80f, 0.66f, 0.56f, 0.66f); break;
            case "reload": Arc(0.5f, 0.5f, 0.27f, 20f, 300f); Tri(0.84f, 0.70f, 0.70f, 0.56f, 0.94f, 0.50f); break;
            case "jump": Seg(0.5f, 0.28f, 0.5f, 0.72f); Poly(0.3f, 0.52f, 0.5f, 0.74f, 0.7f, 0.52f); break;
            case "crouch": Poly(0.3f, 0.62f, 0.5f, 0.42f, 0.7f, 0.62f); Seg(0.3f, 0.28f, 0.7f, 0.28f); break;
            case "aim": Ring(0.5f, 0.5f, 0.2f); Disc(0.5f, 0.5f, 0.04f); Seg(0.5f, 0.78f, 0.5f, 0.64f); Seg(0.5f, 0.22f, 0.5f, 0.36f); Seg(0.22f, 0.5f, 0.36f, 0.5f); Seg(0.78f, 0.5f, 0.64f, 0.5f); break;
            case "fire": Ring(0.5f, 0.5f, 0.3f); Ring(0.5f, 0.5f, 0.15f); Disc(0.5f, 0.5f, 0.05f); break;
            case "swap": Seg(0.22f, 0.62f, 0.76f, 0.62f); Tri(0.84f, 0.62f, 0.7f, 0.74f, 0.7f, 0.5f); Seg(0.78f, 0.38f, 0.24f, 0.38f); Tri(0.16f, 0.38f, 0.3f, 0.5f, 0.3f, 0.26f); break;
            case "sprint": Poly(0.28f, 0.72f, 0.48f, 0.5f, 0.28f, 0.28f); Poly(0.5f, 0.72f, 0.7f, 0.5f, 0.5f, 0.28f); break;
            case "sound": Tri(0.2f, 0.4f, 0.2f, 0.6f, 0.42f, 0.5f); Tri(0.2f, 0.4f, 0.42f, 0.5f, 0.42f, 0.74f); Tri(0.2f, 0.6f, 0.42f, 0.5f, 0.42f, 0.26f); Arc(0.42f, 0.5f, 0.2f, -45f, 45f); Arc(0.42f, 0.5f, 0.33f, -45f, 45f); break;
            case "graphics": Seg(0.18f, 0.72f, 0.82f, 0.72f); Seg(0.18f, 0.5f, 0.82f, 0.5f); Seg(0.18f, 0.28f, 0.82f, 0.28f); Disc(0.36f, 0.72f, 0.075f); Disc(0.66f, 0.5f, 0.075f); Disc(0.46f, 0.28f, 0.075f); break;
            case "controls": Seg(0.5f, 0.24f, 0.5f, 0.76f); Seg(0.24f, 0.5f, 0.76f, 0.5f); Ring(0.5f, 0.5f, 0.34f); break;
            case "back": Poly(0.62f, 0.76f, 0.34f, 0.5f, 0.62f, 0.24f); break;
            case "info": Ring(0.5f, 0.5f, 0.34f); Seg(0.5f, 0.3f, 0.5f, 0.52f); Disc(0.5f, 0.68f, 0.045f); break;
            case "health": Seg(0.5f, 0.24f, 0.5f, 0.76f); Seg(0.24f, 0.5f, 0.76f, 0.5f); break;
            case "bullet": Seg(0.5f, 0.2f, 0.5f, 0.56f); Arc(0.5f, 0.56f, 0.12f, 0f, 180f); Seg(0.38f, 0.56f, 0.38f, 0.2f); Seg(0.62f, 0.56f, 0.62f, 0.2f); break;
            case "arrow": Tri(0.5f, 0.92f, 0.82f, 0.12f, 0.5f, 0.3f); Tri(0.5f, 0.92f, 0.18f, 0.12f, 0.5f, 0.3f); break;
            case "grenade": Disc(0.5f, 0.58f, 0.22f); Seg(0.5f, 0.36f, 0.5f, 0.26f); Seg(0.43f, 0.26f, 0.57f, 0.26f); Arc(0.5f, 0.58f, 0.3f, -32f, 32f); break;
            case "home": Poly(0.2f, 0.5f, 0.5f, 0.78f, 0.8f, 0.5f); Poly(0.3f, 0.5f, 0.3f, 0.24f, 0.7f, 0.24f, 0.7f, 0.5f); break;
            case "door":
                // a leaf swung open in its frame, on the floor line
                Seg(0.26f, 0.20f, 0.26f, 0.80f); Seg(0.26f, 0.80f, 0.74f, 0.80f);
                Poly(0.32f, 0.76f, 0.68f, 0.60f, 0.68f, 0.28f, 0.32f, 0.22f);
                Disc(0.62f, 0.46f, 0.045f);
                break;
            // the two lean keys: an arrow for the way the view goes. Both of them used to fall through to
            // the plain ring, so the pair read as two identical circles and nothing on screen said which
            // one leaned which way.
            case "leanl": Seg(0.80f, 0.50f, 0.36f, 0.50f); Tri(0.24f, 0.50f, 0.44f, 0.64f, 0.44f, 0.36f); break;
            case "leanr": Seg(0.20f, 0.50f, 0.64f, 0.50f); Tri(0.76f, 0.50f, 0.56f, 0.64f, 0.56f, 0.36f); break;
            default: Ring(0.5f, 0.5f, 0.3f); break;
        }
    }

    public static Texture2D Get(string name)
    {
        Texture2D t;
        if (cache.TryGetValue(name, out t)) return t;
        prims = new List<Func<Vector2, float>>();
        Define(name);
        t = new Texture2D(N, N, TextureFormat.RGBA32, true);
        t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Trilinear;
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                var p = new Vector2((x + 0.5f) / N, (y + 0.5f) / N);
                float d = 1e9f;
                foreach (var f in prims) { float v = f(p); if (v < d) d = v; }
                float a = Mathf.Clamp01(0.5f - d * N);
                px[y * N + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        t.SetPixels32(px); t.Apply(true);
        cache[name] = t;
        return t;
    }
}

// ------------------------------------------------------------------ placeholder audio
// Generated in code so the build has sound with no downloads. Replaced by real
// recordings (CC0) in a later build.
public static class ProcAudio
{
    const int SR = 44100;
    static System.Random rng = new System.Random(1234);
    static float Noise() { return (float)(rng.NextDouble() * 2.0 - 1.0); }

    static AudioClip Make(string name, float[] d, float peak)
    {
        float m = 0.0001f; for (int i = 0; i < d.Length; i++) m = Mathf.Max(m, Mathf.Abs(d[i]));
        float g = peak / m;
        for (int i = 0; i < d.Length; i++) d[i] = (float)Math.Tanh(d[i] * g * 1.1f) / 1.0f;
        var c = AudioClip.Create(name, d.Length, 1, SR, false);
        c.SetData(d, 0);
        return c;
    }

    // close transient + body + tail
    public static AudioClip Gun(int variant, float tailLen)
    {
        int n = (int)(SR * tailLen); var d = new float[n];
        float lp = 0, lp2 = 0, prev = 0; float pitch = 1f + variant * 0.06f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            float nz = Noise();
            float hp = nz - prev; prev = nz;
            float trans = hp * Mathf.Exp(-t * 520f) * 1.0f;
            lp += (nz - lp) * 0.18f;
            float body = lp * Mathf.Exp(-t * 16f) * 1.1f + Mathf.Sin(2 * Mathf.PI * (50f * pitch + 95f * Mathf.Exp(-t * 28f)) * t) * Mathf.Exp(-t * 12f) * 0.9f;
            lp2 += (nz - lp2) * 0.035f;
            float tail = t > 0.015f ? lp2 * Mathf.Exp(-(t - 0.015f) * 2.6f) * 0.55f : 0f;
            d[i] = trans + body + tail;
        }
        return Make("gun" + variant, d, 0.85f);
    }

    static float Ping(float t, float f, float decay) { return Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-t * decay); }

    public static AudioClip MagOut()
    {
        int n = (int)(SR * 0.35f); var d = new float[n]; float lp = 0;
        for (int i = 0; i < n; i++) { float t = i / (float)SR; float nz = Noise(); lp += (nz - lp) * 0.3f; d[i] = lp * Mathf.Exp(-t * 60f) * 0.9f + Ping(t, 1100f, 70f) * 0.5f + Ping(t, 2300f, 90f) * 0.3f + Ping(t, 140f, 30f) * 0.6f + (t > 0.12f ? Ping(t - 0.12f, 700f, 80f) * 0.4f : 0f); }
        return Make("magout", d, 0.9f);
    }
    public static AudioClip MagIn()
    {
        int n = (int)(SR * 0.4f); var d = new float[n]; float lp = 0;
        for (int i = 0; i < n; i++) { float t = i / (float)SR; float nz = Noise(); lp += (nz - lp) * 0.25f; d[i] = lp * Mathf.Exp(-t * 40f) * 0.7f + Ping(t, 90f, 22f) * 0.9f + Ping(t, 1500f, 80f) * 0.5f + (t > 0.09f ? Ping(t - 0.09f, 2600f, 120f) * 0.6f : 0f); }
        return Make("magin", d, 0.95f);
    }
    public static AudioClip Charge()
    {
        int n = (int)(SR * 0.35f); var d = new float[n]; float lp = 0;
        for (int i = 0; i < n; i++) { float t = i / (float)SR; float nz = Noise(); lp += (nz - lp) * 0.5f; float sl = (t < 0.12f ? lp * Mathf.Sin(t / 0.12f * Mathf.PI) * 0.5f : 0f); float c1 = t > 0.14f ? Ping(t - 0.14f, 900f, 60f) * 0.8f + Ping(t - 0.14f, 3200f, 140f) * 0.5f : 0f; d[i] = sl + c1; }
        return Make("charge", d, 0.9f);
    }
    public static AudioClip Empty()
    {
        int n = (int)(SR * 0.12f); var d = new float[n];
        for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = Ping(t, 3400f, 160f) * 0.8f + Ping(t, 1200f, 110f) * 0.5f; }
        return Make("empty", d, 0.8f);
    }
    public static AudioClip Step(bool tile, int v)
    {
        int n = (int)(SR * 0.16f); var d = new float[n]; float lp = 0; float a = tile ? 0.35f : 0.12f;
        for (int i = 0; i < n; i++) { float t = i / (float)SR; lp += (Noise() - lp) * a; d[i] = lp * Mathf.Exp(-t * (tile ? 38f : 28f)) + Ping(t, 70f + v * 8f, 30f) * 0.5f + (tile ? Ping(t, 2200f + v * 150f, 200f) * 0.15f : 0f); }
        return Make("step", d, 0.45f);
    }
    public static AudioClip Tick()
    {
        int n = (int)(SR * 0.05f); var d = new float[n];
        for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = Ping(t, 1800f, 120f); }
        return Make("tick", d, 0.7f);
    }
    public static AudioClip Hit()
    {
        int n = (int)(SR * 0.08f); var d = new float[n];
        for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = Ping(t, 2400f, 70f) * 0.7f + Noise() * Mathf.Exp(-t * 120f) * 0.3f; }
        return Make("hit", d, 0.75f);
    }
    public static AudioClip Tone(float f, float len)
    {
        int n = (int)(SR * len); var d = new float[n];
        for (int i = 0; i < n; i++) { float t = i / (float)SR; float e = Mathf.Min(1f, t / 0.01f) * Mathf.Min(1f, (len - t) / 0.05f); d[i] = Mathf.Sin(2 * Mathf.PI * f * t) * e; }
        return Make("tone", d, 0.6f);
    }
    public static AudioClip Pad()
    {
        int n = SR * 8; var d = new float[n];
        float[] fr = { 55f, 82.41f, 110f, 164.81f, 130.81f };
        for (int i = 0; i < n; i++) { float t = i / (float)SR; float s = 0; for (int k = 0; k < fr.Length; k++) s += Mathf.Sin(2 * Mathf.PI * fr[k] * t + k) * (0.5f + 0.5f * Mathf.Sin(2 * Mathf.PI * t / 8f * (k + 1))); d[i] = s * 0.2f; }
        var c = AudioClip.Create("pad", n, 1, SR, false); c.SetData(d, 0); return c;
    }
}
