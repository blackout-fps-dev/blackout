using System.Collections.Generic;
using UnityEngine;

// The minimap, drawn from the map's own data: the same rects every map already hands the HUD are
// baked once into a texture when the level loads, so the picture on screen is the map itself and it
// stays right when a map changes. Nothing is drawn per rect per frame: one textured quad, one arrow.
// North up (+z at the top, the same way the full map screen draws it), the arrow turning with him.
public partial class FpsGame
{
    static Texture2D mmAbove, mmUnder;
    static float mmX0, mmZ0, mmX1, mmZ1;
    static int mmBakedFor = -1;

    // the palette the whole HUD uses for the map, so the minimap and the full map agree
    static readonly Color32 MMC_Ground = new Color32(24, 23, 20, 255);      // dusty dark
    static readonly Color32 MMC_Street = new Color32(86, 81, 70, 255);      // paved alley
    static readonly Color32 MMC_Block = new Color32(104, 96, 80, 255);      // building mass
    static readonly Color32 MMC_Hall = new Color32(86, 80, 66, 255);        // covered hall / room
    static readonly Color32 MMC_Pass = new Color32(120, 112, 92, 255);      // passage, stairs
    static readonly Color32 MMC_Track = new Color32(58, 52, 44, 255);       // tracks
    static readonly Color32 MMC_Plaza = new Color32(63, 59, 50, 255);       // open plaza
    static readonly Color32 MMC_Shop = new Color32(196, 176, 120, 255);     // a shop you can walk into
    static readonly Color32[] MMC_Stall =
    {
        new Color32(62, 107, 78, 255), new Color32(138, 90, 58, 255), new Color32(46, 90, 114, 255),
        new Color32(122, 46, 46, 255), new Color32(110, 106, 58, 255), new Color32(92, 84, 108, 255)
    };

    // Bake the map into a texture once. Called when a level is built; also called lazily from the
    // draw path, so a map added later without wiring anything still gets a minimap.
    public static void BakeMiniMap()
    {
        var rects = Level.Map;
        mmAbove = null; mmUnder = null;
        if (rects == null || rects.Count == 0) return;
        float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
        foreach (var m in rects)
        {
            // a rect may be written from either corner, so take each axis on its own
            float ax0 = Mathf.Min(m.x0, m.x1), ax1 = Mathf.Max(m.x0, m.x1);
            float az0 = Mathf.Min(m.z0, m.z1), az1 = Mathf.Max(m.z0, m.z1);
            if (ax0 < x0) x0 = ax0; if (ax1 > x1) x1 = ax1;
            if (az0 < z0) z0 = az0; if (az1 > z1) z1 = az1;
        }
        if (x1 - x0 < 1f || z1 - z0 < 1f) return;
        // two metres of margin so the edge of the map is not the edge of the picture
        x0 -= 2f; z0 -= 2f; x1 += 2f; z1 += 2f;
        mmX0 = x0; mmZ0 = z0; mmX1 = x1; mmZ1 = z1;
        float w = x1 - x0, h = z1 - z0;
        int px = Mathf.Clamp(Mathf.RoundToInt(448f * Mathf.Max(1f, w / h)), 64, 896);
        int pz = Mathf.Clamp(Mathf.RoundToInt(px * h / w), 64, 896);
        mmAbove = BakeOne(rects, false, px, pz);
        bool anyUnder = false;
        foreach (var m in rects) if (m.under && !m.both) { anyUnder = true; break; }
        if (anyUnder) mmUnder = BakeOne(rects, true, px, pz);
        mmBakedFor = Level.Index;
    }

    static Texture2D BakeOne(List<MapRect> rects, bool wantUnder, int w, int h)
    {
        var buf = new Color32[w * h];
        for (int i = 0; i < buf.Length; i++) buf[i] = MMC_Ground;
        var list = new List<MapRect>();
        foreach (var m in rects)
        {
            bool on = wantUnder ? (m.under || m.both) : (!m.under || m.both);
            if (on) list.Add(m);
        }
        // big shapes first, so the small ones (a shop, a stall) land on top of the block they sit in
        // big shapes first, so the small ones (a shop, a stall) land on top of the block they sit in.
        // Extents, not signed differences: a rect written from its far corner has a negative one.
        list.Sort((a, b) => Size(b).CompareTo(Size(a)));
        float mw = mmX1 - mmX0, mh = mmZ1 - mmZ0;
        foreach (var m in list)
        {
            float rx0 = Mathf.Min(m.x0, m.x1), rx1 = Mathf.Max(m.x0, m.x1);
            float rz0 = Mathf.Min(m.z0, m.z1), rz1 = Mathf.Max(m.z0, m.z1);
            int ax = Mathf.Clamp(Mathf.FloorToInt((rx0 - mmX0) / mw * w), 0, w - 1);
            int bx = Mathf.Clamp(Mathf.CeilToInt((rx1 - mmX0) / mw * w), 0, w);
            int az = Mathf.Clamp(Mathf.FloorToInt((rz0 - mmZ0) / mh * h), 0, h - 1);
            int bz = Mathf.Clamp(Mathf.CeilToInt((rz1 - mmZ0) / mh * h), 0, h);
            var c = KindCol(m, ax, az);
            for (int z = az; z < bz; z++)
            {
                int row = z * w;
                for (int x = ax; x < bx; x++) buf[row + x] = c;
            }
        }
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.name = "MiniMap";
        t.filterMode = FilterMode.Point;          // crisp blocks, no smearing between them
        t.wrapMode = TextureWrapMode.Clamp;
        t.SetPixels32(buf);
        t.Apply(false, false);
        return t;
    }

    static float Size(MapRect m)
    {
        return Mathf.Abs(m.x1 - m.x0) * Mathf.Abs(m.z1 - m.z0);
    }

    static Color32 KindCol(MapRect m, int px, int pz)
    {
        switch (m.kind)
        {
            case 0: return MMC_Block;
            case 1: return MMC_Street;
            case 2: return MMC_Hall;
            case 3: return MMC_Pass;
            case 4: return MMC_Track;
            case 5: return MMC_Plaza;
            case 6: return MMC_Stall[Mathf.Abs(px * 7 + pz * 13) % MMC_Stall.Length];   // a stall
            case 7: return MMC_Shop;
            default: return MMC_Block;
        }
    }

    void EnsureMiniMap()
    {
        if (mmAbove != null && mmBakedFor == Level.Index) return;
        BakeMiniMap();
    }

    // The picture itself: the whole map, north up, fitted into the box, with his arrow on it.
    void DrawMiniMapCore(Rect r, Color arrow)
    {
        EnsureMiniMap();
        bool under = cc.transform.position.y < -1.2f;
        var tex = (under && mmUnder != null) ? mmUnder : mmAbove;
        if (tex == null) return;
        float mw = mmX1 - mmX0, mh = mmZ1 - mmZ0;
        float sc = Mathf.Min(r.width / mw, r.height / mh);
        float dw = mw * sc, dh = mh * sc;
        var dst = new Rect(r.x + (r.width - dw) * 0.5f, r.y + (r.height - dh) * 0.5f, dw, dh);
        GUI.DrawTexture(dst, tex, ScaleMode.StretchToFill, false);
        // his place on it, and his facing
        var p = cc.transform.position;
        float ax = dst.x + Mathf.Clamp01((p.x - mmX0) / mw) * dw;
        float ay = dst.y + (1f - Mathf.Clamp01((p.z - mmZ0) / mh)) * dh;
        float a = Mathf.Max(dst.width, dst.height) * 0.085f;
        var mm = GUI.matrix;
        GUIUtility.RotateAroundPivot(yaw, new Vector2(ax, ay));
        Icon(new Rect(ax - a, ay - a, a * 2f, a * 2f), "arrow", arrow);
        GUI.matrix = mm;
    }

    // The old HUD's slot: same picture, plain panel.
    void DrawMiniMap(Rect r)
    {
        RBox(r, new Color(0.02f, 0.03f, 0.05f, 0.72f), 10);
        DrawMiniMapCore(r, new Color(0.47f, 0.86f, 0.55f));
        Txt(new Rect(r.x + 6, r.y + 2, r.width - 12, FS(0.03f)), Level.Name, sSmall, FS(0.020f), new Color(1, 1, 1, 0.55f), TextAnchor.MiddleLeft);
    }

    // The themed HUD's slot: the same picture inside its own frame.
    void DrawMiniMapThemed(Rect r)
    {
        HStyles(); var HT = HudTheme.Cur;
        HPanel(r, HT.mapBg, 10f);
        DrawMiniMapCore(r, new Color(0.47f, 0.86f, 0.55f));
        HFrame(r, 10f);
        Txt(new Rect(r.x + 6, r.y + 2, r.width - 12, FS(0.03f)), Level.Name, hSmall, FS(0.020f), new Color(1, 1, 1, 0.55f), TextAnchor.MiddleLeft);
    }
}
