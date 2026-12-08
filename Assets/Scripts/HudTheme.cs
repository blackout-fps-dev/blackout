using UnityEngine;

// HUD themes. Every style draws the same elements (move, fire, aim, reload, jump, crouch, grenade,
// ammo, health, minimap, wave counter); a theme only changes colours, font, button shape and frame.
public enum HudShape { Circle, Diamond, Octagon, Square }
public enum HudFrame { Glass, Hazard, Bracket, Calligraphy }

public class HudTheme
{
    public string id, nameEn;
    public Color accent, accent2, ink, hot, panel, panelEdge, btnFill, btnRim, iconOn, mapBg;
    public HudShape fireShape, aimShape, padShape, otherShape;   // fire, aim, jump/crouch/swap, the rest
    public HudFrame frame;
    public bool round;          // rounded panels and bars, otherwise hard corners
    public bool scanlines;      // CRT overlay
    public bool boldLatin;
    public string latinFont;    // null = bundled Tajawal; "builtin"; "mono"; "naskh"

    public static readonly HudTheme[] All =
    {
        // 0  NEON ALEX (default): glass panels, cyan and magenta, round buttons
        new HudTheme {
            id = "neon", nameEn = "NEON ALEX", frame = HudFrame.Glass, round = true, boldLatin = true, latinFont = null,
            accent = new Color(0.10f, 0.92f, 0.82f), accent2 = new Color(1f, 0.30f, 0.80f),
            ink = new Color(0.94f, 0.98f, 1f), hot = new Color(1f, 0.38f, 0.82f),
            panel = new Color(0.05f, 0.03f, 0.13f, 0.78f), panelEdge = new Color(0.78f, 0.30f, 0.95f, 0.9f),
            btnFill = new Color(0.05f, 0.03f, 0.12f, 0.62f), btnRim = new Color(0.82f, 0.32f, 0.95f, 0.95f),
            iconOn = Color.white, mapBg = new Color(0.04f, 0.03f, 0.12f, 0.72f),
            fireShape = HudShape.Circle, aimShape = HudShape.Circle, padShape = HudShape.Circle, otherShape = HudShape.Circle },
        // 1  HAZARD: black and yellow, hazard stripes, diamond aim, square jump and crouch
        new HudTheme {
            id = "hazard", nameEn = "HAZARD", frame = HudFrame.Hazard, round = false, boldLatin = true, latinFont = "builtin",
            accent = new Color(1f, 0.80f, 0.04f), accent2 = new Color(1f, 0.86f, 0.20f),
            ink = new Color(1f, 0.97f, 0.88f), hot = new Color(1f, 0.80f, 0.04f),
            panel = new Color(0.03f, 0.03f, 0.03f, 0.90f), panelEdge = new Color(1f, 0.80f, 0.04f, 1f),
            btnFill = new Color(0.04f, 0.04f, 0.04f, 0.88f), btnRim = new Color(1f, 0.80f, 0.04f, 1f),
            iconOn = new Color(0.05f, 0.05f, 0.05f), mapBg = new Color(0.03f, 0.03f, 0.03f, 0.85f),
            fireShape = HudShape.Circle, aimShape = HudShape.Diamond, padShape = HudShape.Square, otherShape = HudShape.Circle },
        // 2  CRT GREEN: phosphor green, monospace, square buttons, scanlines
        new HudTheme {
            id = "crt", nameEn = "CRT GREEN", frame = HudFrame.Bracket, round = false, boldLatin = false, latinFont = "mono", scanlines = true,
            accent = new Color(0.30f, 1f, 0.60f), accent2 = new Color(0.55f, 1f, 0.75f),
            ink = new Color(0.62f, 1f, 0.78f), hot = new Color(0.40f, 1f, 0.65f),
            panel = new Color(0f, 0.08f, 0.04f, 0.72f), panelEdge = new Color(0.30f, 1f, 0.60f, 0.95f),
            btnFill = new Color(0f, 0.10f, 0.05f, 0.62f), btnRim = new Color(0.30f, 1f, 0.60f, 0.95f),
            iconOn = new Color(0f, 0.12f, 0.05f), mapBg = new Color(0f, 0.07f, 0.03f, 0.75f),
            fireShape = HudShape.Square, aimShape = HudShape.Square, padShape = HudShape.Square, otherShape = HudShape.Square },
        // 3  KHAT: Arabic calligraphy look, gold on dark, octagon fire button
        new HudTheme {
            id = "khat", nameEn = "KHAT", frame = HudFrame.Calligraphy, round = true, boldLatin = false, latinFont = "naskh",
            accent = new Color(0.88f, 0.72f, 0.32f), accent2 = new Color(1f, 0.84f, 0.45f),
            ink = new Color(0.98f, 0.94f, 0.85f), hot = new Color(0.95f, 0.78f, 0.36f),
            panel = new Color(0.05f, 0.04f, 0.04f, 0.80f), panelEdge = new Color(0.88f, 0.72f, 0.32f, 0.9f),
            btnFill = new Color(0.06f, 0.05f, 0.05f, 0.72f), btnRim = new Color(0.88f, 0.72f, 0.32f, 0.95f),
            iconOn = new Color(0.08f, 0.06f, 0.04f), mapBg = new Color(0.05f, 0.04f, 0.04f, 0.78f),
            fireShape = HudShape.Octagon, aimShape = HudShape.Circle, padShape = HudShape.Circle, otherShape = HudShape.Circle },
    };

    public static HudTheme Cur { get { return All[Mathf.Clamp(FpsSettings.hudStyle, 0, All.Length - 1)]; } }

    public static string[] Names()
    {
        var n = new string[All.Length];
        for (int i = 0; i < n.Length; i++) n[i] = All[i].nameEn;
        return n;
    }

    Font cached; bool cachedFor, cachedArabic;

    // Arabic always uses a bundled Arabic font (KHAT uses the Naskh cut); Latin follows the theme.
    public Font GetFont(bool arabic)
    {
        if (cached != null && cachedFor && cachedArabic == arabic) return cached;
        Font f = null;
        string key = arabic ? (latinFont == "naskh" ? "naskh" : null) : latinFont;
        try
        {
            if (key == "naskh") f = Resources.Load<Font>("Fonts/NotoNaskhArabic");
            else if (key == "builtin") f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            else if (key == "mono") f = Font.CreateDynamicFontFromOSFont(new[] { "Courier New", "Droid Sans Mono", "Roboto Mono", "monospace" }, 16);
        }
        catch (System.Exception) { f = null; }
        if (f == null) f = Resources.Load<Font>("Fonts/Tajawal-Regular");
        cached = f; cachedFor = true; cachedArabic = arabic;
        return f;
    }
}
