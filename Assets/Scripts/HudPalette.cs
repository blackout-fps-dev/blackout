using UnityEngine;

// The colour roles the HUD draws with, so a draw call never holds a literal.
//
// Two kinds live here, and the difference matters:
//
//   Fixed   — danger. The hit marker and the damage flash stay the same red in all four styles, because
//             a player learns a reflex from them and a recoloured reflex is a wrong one.
//   Themed  — everything else. These are properties, not fields, because they read HudTheme.Cur on every
//             access: a field would freeze the first style at class-init time, before FpsSettings loads.
//
// Nothing here is a new theme type. It is the missing vocabulary between HudTheme and the draw calls.
public static class HudPalette
{
    static HudTheme T { get { return HudTheme.Cur; } }

    // ---------------------------------------------------------------- fixed: danger
    public static readonly Color Danger        = new Color(1f, 0.18f, 0.16f);   // hit marker on a kill
    public static readonly Color DamageStrong  = new Color(1f, 0.10f, 0.08f);   // damage flash, first hit
    public static readonly Color DamageLight   = new Color(1f, 0.14f, 0.12f);   // damage flash, after

    // ---------------------------------------------------------------- themed
    public static Color Ink          { get { return T.ink; } }
    public static Color Accent       { get { return T.accent; } }
    public static Color Accent2      { get { return T.accent2; } }
    public static Color Hot          { get { return T.hot; } }
    public static Color Panel        { get { return T.panel; } }
    public static Color PanelEdge    { get { return T.panelEdge; } }
    public static Color BtnFill      { get { return T.btnFill; } }
    public static Color BtnRim       { get { return T.btnRim; } }
    public static Color IconOn       { get { return T.iconOn; } }

    // semantic names for the places that were drawing a literal
    public static Color LowAmmo      { get { return T.hot; } }                  // a warning, not a death
    public static Color Pickup       { get { return T.accent2; } }
    public static Color Good         { get { return T.accent; } }               // a bar that is fine
    public static Color Bad          { get { return T.hot; } }                  // a bar that is failing
    public static Color PerfPanel    { get { return T.panel; } }
    public static Color PerfText     { get { return T.accent; } }

    // The scanline overlay exists in one style. Zero alpha means the pass should not draw at all.
    public static Color Scanline
    {
        get { return T.scanlines ? new Color(0f, 0f, 0f, 0.22f) : new Color(0f, 0f, 0f, 0f); }
    }
    public static bool Scanlines { get { return T.scanlines; } }

    // ---------------------------------------------------------------- the map
    // The minimap had its own Color32 table that ignored the theme entirely. These are the roles that
    // table needs; each MMC_ entry maps to one of them.
    public static Color MapBg        { get { return T.mapBg; } }
    public static Color MapPanel     { get { return T.mapBg; } }
    public static Color MapSelf      { get { return T.accent; } }
    public static Color MapFriend    { get { return T.accent; } }
    public static Color MapEnemy     { get { return Danger; } }
    public static Color MapObjective { get { return T.accent2; } }
    public static Color MapWall      { get { return new Color(T.ink.r, T.ink.g, T.ink.b, 0.55f); } }
    public static Color MapFloor     { get { return new Color(T.ink.r, T.ink.g, T.ink.b, 0.10f); } }
    public static Color MapGrid      { get { return new Color(T.ink.r, T.ink.g, T.ink.b, 0.16f); } }

    // alpha rebuilds of a theme colour are fine as they are; this is here for the ones that need it
    public static Color Alpha(Color c, float a) { return new Color(c.r, c.g, c.b, a); }

    // ---------------------------------------------------------------- the minimap's baked tones
    // The map picture is baked once per level, so these are read at bake time, not per frame. Each one
    // keeps the brightness it had in the old earth palette and takes its colour from the style's ink, so
    // the streets, the blocks and the rooms still read against each other in all four styles.
    public static Color32 MapTone(float k)
    {
        Color i = T.ink;
        return new Color32(Byte(i.r * k), Byte(i.g * k), Byte(i.b * k), 255);
    }
    // the one element on the map that is not floor, so it takes the second accent instead of an ink tone
    public static Color32 MapWater { get { Color c = T.accent2; return new Color32(Byte(c.r * 0.55f), Byte(c.g * 0.55f), Byte(c.b * 0.55f), 255); } }
    static byte Byte(float v) { return (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255); }
}
