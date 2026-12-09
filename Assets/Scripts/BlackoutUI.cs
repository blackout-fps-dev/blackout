using UnityEngine;

// The BLACKOUT visual identity, in one place: the palette, the type scale and the handful of widgets
// every screen is built from. Anything that draws reads these instead of its own colours, so the
// interface and the runtime HUD cannot drift apart.
//
// Values come straight from the design kit:
//   charcoal #11161A  slate #273139  olive #58645D  amber #E6A83A  white #E9ECE9
// Amber is the one accent: selection, warnings, mission highlights. Charcoal is every panel.
public static class Bk
{
    public static readonly Color Charcoal = new Color(0.067f, 0.086f, 0.102f);
    public static readonly Color Slate = new Color(0.153f, 0.192f, 0.224f);
    public static readonly Color Olive = new Color(0.345f, 0.392f, 0.365f);
    public static readonly Color Amber = new Color(0.902f, 0.659f, 0.227f);
    public static readonly Color White = new Color(0.914f, 0.925f, 0.914f);

    // the same colours with the alpha the kit uses for layered surfaces
    public static Color Panel(float a = 0.92f) { return new Color(Charcoal.r, Charcoal.g, Charcoal.b, a); }
    public static Color Dim(float a) { return new Color(White.r, White.g, White.b, a); }
    public static Color AmberA(float a) { return new Color(Amber.r, Amber.g, Amber.b, a); }

    // Type scale, as a fraction of screen height, so it is the same shape on every phone.
    // Taken off the 1440-tall mockups: wordmark 96, screen title 64, menu item 34, row label 22,
    // mono caption 14.
    public const float Wordmark = 0.0667f;
    public const float Title = 0.0444f;
    public const float Item = 0.0236f;
    public const float Row = 0.0153f;
    public const float Mono = 0.0097f;

    // spacing, also as a fraction of height: the kit keeps one rhythm through every screen
    public const float Pad = 0.024f;
    public const float Gap = 0.010f;
    public const float Rule = 0.0014f;      // a hairline; anything thicker reads as a bar

    public static Texture2D mark, word, loadingArt;
    static bool loaded;
    public static void Load()
    {
        if (loaded) return;
        loaded = true;
        mark = Resources.Load<Texture2D>("Blackout/logo_mark");
        word = Resources.Load<Texture2D>("Blackout/logo_word");
        loadingArt = Resources.Load<Texture2D>("Blackout/loading_art");
    }
}

public partial class FpsGame
{
    // ---------------------------------------------------------------- primitives
    void BkFill(Rect r, Color c) { Fill(r, c); }

    // a hairline: the kit draws every separation as a one-pixel rule, never a shadow
    void BkRule(float x, float y, float w, float a = 0.18f)
    { Fill(new Rect(x, y, w, Mathf.Max(1f, H0() * Bk.Rule)), Bk.Dim(a)); }

    float H0() { return Screen.height; }

    void BkPanel(Rect r, float a = 0.92f)
    {
        Fill(r, Bk.Panel(a));
        Fill(new Rect(r.x, r.y, r.width, Mathf.Max(1f, H0() * Bk.Rule)), Bk.Dim(0.10f));
    }

    // ---------------------------------------------------------------- type
    // The kit tracks its capitals wide. IMGUI has no letter spacing, so a caption that needs it is
    // drawn a character at a time; everything else is plain text.
    void BkTracked(Rect r, string s, int size, Color c, float track, TextAnchor a)
    {
        if (string.IsNullOrEmpty(s)) return;
        float cw = size * 0.62f + track;
        float total = cw * s.Length - track;
        float x = a == TextAnchor.MiddleRight ? r.xMax - total
                : a == TextAnchor.MiddleCenter ? r.x + (r.width - total) * 0.5f : r.x;
        for (int i = 0; i < s.Length; i++)
        {
            Txt(new Rect(x + i * cw, r.y, size, r.height), s[i].ToString(), sSmall, size, c, TextAnchor.MiddleCenter);
        }
    }

    // Wide tracking is a Latin habit. Arabic is joined script: drawing it a character at a time would
    // break every word, so an Arabic caption is drawn whole.
    static bool BkLatin(string s)
    {
        for (int i = 0; i < s.Length; i++) if (s[i] > 0x058F) return false;
        return true;
    }

    void BkCaption(Rect r, string s, Color c, TextAnchor a)
    {
        if (!BkLatin(s)) { Txt(r, s, sSmall, FS(Bk.Mono * 1.30f), c, a); return; }
        BkTracked(r, s, FS(Bk.Mono), c, FS(Bk.Mono) * 0.42f, a);
    }

    // ---------------------------------------------------------------- the wordmark
    // The kit's logo is an SVG; it is rasterised once at 1600 wide and drawn to whatever height a
    // screen asks for. A missing texture falls back to the word alone, so a build without the asset
    // still reads as BLACKOUT instead of as nothing.
    void BkLogo(float x, float y, float h)
    {
        Bk.Load();
        if (Bk.word != null)
        {
            float w = h * (Bk.word.width / (float)Bk.word.height);
            GUI.color = new Color(1f, 1f, 1f, 1f);
            GUI.DrawTexture(new Rect(x, y, w, h), Bk.word, ScaleMode.ScaleToFit, true);
            return;
        }
        Txt(new Rect(x, y, h * 8f, h), "BLACKOUT", sBig, Mathf.RoundToInt(h * 0.72f), Bk.White, TextAnchor.MiddleLeft);
    }

    float BkLogoW(float h)
    {
        Bk.Load();
        return Bk.word != null ? h * (Bk.word.width / (float)Bk.word.height) : h * 8f;
    }

    void BkMark(float x, float y, float h, float a = 1f)
    {
        Bk.Load();
        if (Bk.mark == null) return;
        GUI.color = new Color(1f, 1f, 1f, a);
        GUI.DrawTexture(new Rect(x, y, h, h), Bk.mark, ScaleMode.ScaleToFit, true);
        GUI.color = Color.white;
    }

    // ---------------------------------------------------------------- the menu rail
    // A selected row is a charcoal plate with an amber border and an amber chevron; the rest are
    // white capitals over a hairline. The whole rail is one column, left aligned, as in the kit.
    // disabled: the row is drawn but cannot be taken (a mode that is not in the build yet). tag: a
    // small amber plate at the end of the row away from the arrow, so the reason sits beside the name.
    bool BkItem(Rect r, string label, bool selected, bool chevron, bool disabled = false, string tag = null)
    {
        var e = Event.current;
        bool over = r.Contains(ToUi(e.mousePosition)) && !disabled;
        if (disabled) selected = false;
        if (selected)
        {
            Fill(r, new Color(Bk.Charcoal.r, Bk.Charcoal.g, Bk.Charcoal.b, 0.94f));
            Fill(new Rect(r.x, r.y, r.width, Mathf.Max(2f, r.height * 0.045f)), Bk.Amber);
            Fill(new Rect(r.x, r.yMax - Mathf.Max(2f, r.height * 0.045f), r.width, Mathf.Max(2f, r.height * 0.045f)), Bk.Amber);
            Fill(new Rect(r.x, r.y, Mathf.Max(2f, r.width * 0.006f), r.height), Bk.Amber);
            Fill(new Rect(r.xMax - Mathf.Max(2f, r.width * 0.006f), r.y, Mathf.Max(2f, r.width * 0.006f), r.height), Bk.Amber);
        }
        else BkRule(r.x, r.yMax, r.width, 0.14f);

        var c = selected ? Bk.Amber : disabled ? Bk.Dim(0.30f) : (over ? Bk.White : Bk.Dim(0.80f));
        // Arabic reads right to left: the label sits against the right edge of its row and the arrow
        // against the left, so the arrow never lands on the text. A tag takes the right end and the
        // label moves over to make room for it.
        float labX = r.x + r.width * 0.14f;
        float labR = r.xMax - r.width * 0.035f;
        if (!string.IsNullOrEmpty(tag))
        {
            // the tag is Arabic, so it is drawn whole: tracking it a character at a time would break
            // the joining. The width comes from the glyph count, which is close enough for a short word.
            float ts = FS(Bk.Mono * 1.55f);
            float tw = ts * 0.56f * tag.Length + r.height * 0.36f;
            var tr = new Rect(r.xMax - r.width * 0.030f - tw, r.center.y - r.height * 0.23f, tw, r.height * 0.46f);
            Fill(tr, Bk.AmberA(0.10f));
            float tt = Mathf.Max(1f, r.height * 0.022f);
            Fill(new Rect(tr.x, tr.y, tr.width, tt), Bk.Amber);
            Fill(new Rect(tr.x, tr.yMax - tt, tr.width, tt), Bk.Amber);
            Fill(new Rect(tr.x, tr.y, tt, tr.height), Bk.Amber);
            Fill(new Rect(tr.xMax - tt, tr.y, tt, tr.height), Bk.Amber);
            Txt(tr, tag, sSmall, Mathf.RoundToInt(ts), Bk.Amber, TextAnchor.MiddleCenter);
            labR = tr.x - r.width * 0.022f;
        }
        Txt(new Rect(labX, r.y, Mathf.Max(1f, labR - labX), r.height), label, sBig, FS(Bk.Item), c, TextAnchor.MiddleRight);
        if (selected && chevron)
        {
            float a = r.height * 0.16f, cx = r.x + r.width * 0.045f, cy = r.center.y;
            // a chevron drawn as two strokes, so it needs no glyph from the font
            float t = Mathf.Max(2f, r.height * 0.030f);
            for (int i = 0; i < 8; i++)
            {
                float f = i / 7f;
                Fill(new Rect(cx + a - f * a, cy - a + f * a, t, t), Bk.Amber);
                Fill(new Rect(cx + a - f * a, cy + a - f * a, t, t), Bk.Amber);
            }
        }
        return e.type == EventType.MouseDown && over && !disabled;
    }

    // ---------------------------------------------------------------- buttons
    // The kit's buttons are outlined plates with tracked capitals: amber for the one that commits,
    // grey for the way out.
    bool BkBtn(Rect r, string label, bool primary)
    {
        var e = Event.current;
        bool over = r.Contains(ToUi(e.mousePosition));
        var edge = primary ? Bk.Amber : Bk.Dim(0.34f);
        Fill(r, primary ? new Color(Bk.Amber.r, Bk.Amber.g, Bk.Amber.b, over ? 0.16f : 0.06f)
                        : new Color(1f, 1f, 1f, over ? 0.08f : 0.03f));
        float t = Mathf.Max(1f, r.height * 0.020f);
        Fill(new Rect(r.x, r.y, r.width, t), edge); Fill(new Rect(r.x, r.yMax - t, r.width, t), edge);
        Fill(new Rect(r.x, r.y, t, r.height), edge); Fill(new Rect(r.xMax - t, r.y, t, r.height), edge);
        Txt(r, label, sBig, FS(Bk.Item), primary ? Bk.Amber : Bk.White, TextAnchor.MiddleCenter);
        return e.type == EventType.MouseDown && over;
    }

    // ---------------------------------------------------------------- slider
    // A track, a filled length, a knob and the value at the right: the same row the kit uses for
    // every volume.
    bool BkSlider(Rect r, ref float v, float min, float max, int id, string valueText)
    {
        var e = Event.current;
        float kx = r.x + r.width * 0.62f;
        float kw = r.width * 0.26f;
        var track = new Rect(kx, r.center.y - H0() * 0.0025f, kw, H0() * 0.005f);
        Fill(track, Bk.Dim(0.16f));
        float f = Mathf.InverseLerp(min, max, v);
        Fill(new Rect(track.x, track.y, track.width * f, track.height), Bk.Olive);
        float kr = r.height * 0.20f;
        Fill(new Rect(track.x + track.width * f - kr, r.center.y - kr, kr * 2f, kr * 2f), Bk.White);
        Txt(new Rect(kx + kw + r.width * 0.04f, r.y, r.width * 0.22f, r.height), valueText, sBig, FS(Bk.Row), Bk.White, TextAnchor.MiddleLeft);

        var hit = new Rect(kx - kr, r.y, kw + kr * 2f, r.height);
        bool on = activeSlider == id;
        if (e.type == EventType.MouseDown && hit.Contains(ToUi(e.mousePosition))) { activeSlider = id; on = true; }
        if (e.type == EventType.MouseUp && on) { activeSlider = 0; on = false; }
        if (on && (e.type == EventType.MouseDrag || e.type == EventType.MouseDown))
        {
            float px = ToUi(e.mousePosition).x;
            v = Mathf.Lerp(min, max, Mathf.Clamp01((px - track.x) / track.width));
            e.Use();
            return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- toggle
    // ON / OFF as one pill, amber on the side that is live.
    bool BkToggle(Rect r, ref bool on, int id, string label)
    {
        var e = Event.current;
        float pw = r.height * 1.55f, ph = r.height * 0.62f;
        var pill = new Rect(r.x, r.center.y - ph * 0.5f, pw, ph);
        float half = pw * 0.5f;
        var onR = new Rect(pill.x, pill.y, half, ph);
        var offR = new Rect(pill.x + half, pill.y, half, ph);
        Fill(pill, Bk.Dim(0.08f));
        if (on) Fill(onR, Bk.AmberA(0.85f)); else Fill(offR, Bk.Dim(0.16f));
        Txt(onR, "ON", sBig, FS(Bk.Mono * 1.15f), on ? Bk.Charcoal : Bk.Dim(0.55f), TextAnchor.MiddleCenter);
        Txt(offR, "OFF", sBig, FS(Bk.Mono * 1.15f), on ? Bk.Dim(0.55f) : Bk.White, TextAnchor.MiddleCenter);
        float t = Mathf.Max(1f, ph * 0.04f);
        Fill(new Rect(pill.x, pill.y, pw, t), Bk.Dim(0.30f)); Fill(new Rect(pill.x, pill.yMax - t, pw, t), Bk.Dim(0.30f));
        Fill(new Rect(pill.x, pill.y, t, ph), Bk.Dim(0.30f)); Fill(new Rect(pill.xMax - t, pill.y, t, ph), Bk.Dim(0.30f));
        if (e.type == EventType.MouseDown && pill.Contains(ToUi(e.mousePosition)))
        { on = !on; PlayUi(); e.Use(); return true; }
        return false;
    }

    // ---------------------------------------------------------------- progress
    // A thin track with a pale fill and the percentage beside it, as on the loading screen.
    void BkProgress(Rect r, float t)
    {
        t = Mathf.Clamp01(t);
        Fill(r, Bk.Dim(0.14f));
        // right to left, like the rest of the Arabic interface
        float w = r.width * t;
        Fill(new Rect(r.xMax - w, r.y, w, r.height), new Color(0.70f, 0.78f, 0.82f, 1f));
    }

    // ---------------------------------------------------------------- backdrop
    // Every screen sits on charcoal, with the frame's own picture behind it at low alpha when there
    // is one. The kit's stills are mockups, not art we ship on the menu, so this only dims what the
    // game already draws.
    void BkBackdrop(float dim)
    {
        Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(Bk.Charcoal.r, Bk.Charcoal.g, Bk.Charcoal.b, dim));
    }

    // ---------------------------------------------------------------- choice
    // A row of outlined segments, the live one amber: the kit uses it wherever a setting has three
    // or four named values instead of a continuous range.
    bool BkChoice(Rect r, string[] labels, ref int idx)
    {
        var e = Event.current;
        float seg = r.width / labels.Length;
        bool changed = false;
        for (int i = 0; i < labels.Length; i++)
        {
            var b = new Rect(r.x + i * seg, r.y + r.height * 0.18f, seg - r.width * 0.008f, r.height * 0.64f);
            bool on = i == idx;
            bool over = b.Contains(ToUi(e.mousePosition));
            Fill(b, on ? new Color(Bk.Amber.r, Bk.Amber.g, Bk.Amber.b, 0.85f) : new Color(1f, 1f, 1f, over ? 0.10f : 0.04f));
            float t = Mathf.Max(1f, b.height * 0.03f);
            var edge = on ? Bk.Amber : Bk.Dim(0.30f);
            Fill(new Rect(b.x, b.y, b.width, t), edge); Fill(new Rect(b.x, b.yMax - t, b.width, t), edge);
            Fill(new Rect(b.x, b.y, t, b.height), edge); Fill(new Rect(b.xMax - t, b.y, t, b.height), edge);
            Txt(b, labels[i], sBig, FS(Bk.Mono * 1.35f), on ? Bk.Charcoal : Bk.Dim(0.85f), TextAnchor.MiddleCenter);
            if (e.type == EventType.MouseDown && b.Contains(ToUi(e.mousePosition)) && !on)
            { idx = i; PlayUi(); e.Use(); changed = true; }
        }
        return changed;
    }
}
