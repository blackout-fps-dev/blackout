using System.Collections.Generic;
using UnityEngine;

// The minimap, drawn from the map's own data: the same rects every map already hands the HUD are
// baked once into a texture when the level loads, so the picture on screen is the map itself and it
// stays right when a map changes. Nothing is drawn per rect per frame: one textured quad, one arrow.
// North up (+z at the top, the same way the full map screen draws it), the arrow turning with him.
//
// A map with floors (the block you can walk into) gets one picture per floor, each fitted to its own
// walls so the rooms are big enough to name, plus the room names and the doors of the floor he is
// standing on. Nothing here is drawn by hand: add a room to a map and it appears on its own.
public partial class FpsGame
{
    static Texture2D mmAbove, mmUnder;
    static float mmX0, mmZ0, mmX1, mmZ1;
    static int mmBakedFor = -1;
    static int mmBakedStyle = -1;

    // interiors: one picture per floor, each with its own bounds
    const int MMFloors = 4;
    static Texture2D[] mmFloorTex = new Texture2D[MMFloors];
    static float[] mmFa = new float[MMFloors], mmFb = new float[MMFloors];
    static float[] mmFc = new float[MMFloors], mmFd = new float[MMFloors];
    static int mmFloorCount = 1;
    static readonly List<MapRect> mmScratch = new List<MapRect>();

    // The map palette, read from the HUD style. Each entry keeps the brightness it had in the old earth
    // palette and takes its colour from the style's ink, so the picture keeps its structure and still
    // belongs to the style the player picked. Properties, not fields, because they are read at bake time
    // and the style can change between one match and the next.
    static Color32 MMC_Ground { get { return HudPalette.MapTone(0.09f); } }   // dusty dark
    static Color32 MMC_Street { get { return HudPalette.MapTone(0.32f); } }   // paved alley
    static Color32 MMC_Block { get { return HudPalette.MapTone(0.38f); } }    // building mass
    static Color32 MMC_Hall { get { return HudPalette.MapTone(0.31f); } }     // covered hall / room
    static Color32 MMC_Pass { get { return HudPalette.MapTone(0.44f); } }     // passage, stairs
    static Color32 MMC_Track { get { return HudPalette.MapTone(0.20f); } }    // tracks
    static Color32 MMC_Plaza { get { return HudPalette.MapTone(0.23f); } }    // open plaza
    static Color32 MMC_Shop { get { return HudPalette.MapTone(0.71f); } }     // a shop you can walk into
    static Color32 MMC_Roof { get { return HudPalette.MapTone(0.51f); } }     // the roof, in the sun
    static Color32 MMC_Edge { get { return HudPalette.MapTone(0.075f); } }    // the line round a room
    static Color32 MMC_Water { get { return HudPalette.MapWater; } }          // the sea
    // one quiet tone for the stalls. Six saturated colours picked per pixel by a hash painted the whole
    // map as coloured stripes and buried the streets and the blocks under them.
    static Color32 MMC_Stall { get { return HudPalette.MapTone(0.40f); } }    // a kiosk, a step above the street

    // Bake the map into a texture once. Called when a level is built; also called lazily from the
    // draw path, so a map added later without wiring anything still gets a minimap.
    public static void BakeMiniMap()
    {
        var rects = Level.Map;
        mmAbove = null; mmUnder = null;
        mmFloorCount = 1;
        mmFloorTex = new Texture2D[MMFloors];
        if (rects == null || rects.Count == 0) return;
        float ax0, ax1, az0, az1;
        if (!Extent(rects, out ax0, out ax1, out az0, out az1)) return;
        // two metres of margin so the edge of the map is not the edge of the picture
        mmX0 = ax0 - 2f; mmZ0 = az0 - 2f; mmX1 = ax1 + 2f; mmZ1 = az1 + 2f;
        int w, h; Fit(mmX0, mmX1, mmZ0, mmZ1, out w, out h);
        bool anyUnder = false;
        foreach (var m in rects) if (m.under && !m.both) { anyUnder = true; break; }
        if (anyUnder) mmUnder = BakeOne(rects, true, w, h, mmX0, mmZ0, mmX1, mmZ1, MMC_Ground);

        int floors = MapKit.FloorY.Count;
        if (floors > 1)
        {
            mmFloorCount = Mathf.Min(floors, MMFloors);
            // one window for the whole building: its upper floors are its own footprint, plus a margin
            // wide enough to keep the street at the door in the picture. Every floor uses it, so the
            // picture does not jump scale when he walks upstairs.
            float a, b, c, d;
            mmScratch.Clear();
            foreach (var m in rects) if (m.floor > 0 && !m.under) mmScratch.Add(m);
            if (mmScratch.Count == 0) mmScratch.AddRange(rects);
            if (!Extent(mmScratch, out a, out b, out c, out d)) return;
            a -= 6.5f; b += 6.5f; c -= 6.5f; d += 6.5f;
            int fw, fh; Fit(a, b, c, d, out fw, out fh);
            for (int f = 0; f < mmFloorCount; f++)
            {
                mmScratch.Clear();
                foreach (var m in rects) if (m.floor == f && !m.under) mmScratch.Add(m);
                if (mmScratch.Count == 0) continue;
                mmFa[f] = a; mmFb[f] = b; mmFc[f] = c; mmFd[f] = d;
                // the block itself is a rect on every floor, so the background is always the
                // darkness outside the building and the floor plan reads as a plan
                mmFloorTex[f] = BakeOne(mmScratch, false, fw, fh, a, c, b, d, MMC_Ground, true);
            }
            mmAbove = mmFloorTex[0];
            if (mmAbove != null) { mmBakedFor = Level.Index; mmBakedStyle = FpsSettings.hudStyle; return; }
        }
        mmAbove = BakeOne(rects, false, w, h, mmX0, mmZ0, mmX1, mmZ1, MMC_Ground);
        mmBakedFor = Level.Index; mmBakedStyle = FpsSettings.hudStyle;
    }

    static Texture2D BakeOne(List<MapRect> rects, bool wantUnder, int w, int h,
                             float bx0, float bz0, float bx1, float bz1, Color32 bg, bool plan = false)
    {
        var buf = new Color32[w * h];
        for (int i = 0; i < buf.Length; i++) buf[i] = bg;
        var list = new List<MapRect>();
        foreach (var m in rects)
        {
            bool on = wantUnder ? (m.under || m.both) : (!m.under || m.both);
            if (on) list.Add(m);
        }
        // big shapes first, so the small ones (a shop, a room, a stall) land on top of the block they
        // sit in. Extents, not signed differences: a rect written from its far corner has a negative one.
        list.Sort((a, b) => Size(b).CompareTo(Size(a)));
        float mw = Mathf.Max(1f, bx1 - bx0), mh = Mathf.Max(1f, bz1 - bz0);
        foreach (var m in list)
        {
            float rx0 = Mathf.Min(m.x0, m.x1), rx1 = Mathf.Max(m.x0, m.x1);
            float rz0 = Mathf.Min(m.z0, m.z1), rz1 = Mathf.Max(m.z0, m.z1);
            int ax = Mathf.Clamp(Mathf.FloorToInt((rx0 - bx0) / mw * w), 0, w - 1);
            int bx = Mathf.Clamp(Mathf.CeilToInt((rx1 - bx0) / mw * w), 0, w);
            int az = Mathf.Clamp(Mathf.FloorToInt((rz0 - bz0) / mh * h), 0, h - 1);
            int bz = Mathf.Clamp(Mathf.CeilToInt((rz1 - bz0) / mh * h), 0, h);
            var c = KindCol(m, ax, az);
            // a named room gets a hairline round it, so the plan reads like a plan
            bool edge = plan && m.label != null && m.kind != 0 && m.kind != 1;
            for (int z = az; z < bz; z++)
            {
                int row = z * w;
                bool zEdge = edge && (z == az || z == bz - 1);
                for (int x = ax; x < bx; x++)
                    buf[row + x] = (zEdge || (edge && (x == ax || x == bx - 1))) ? MMC_Edge : c;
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

    static bool Extent(List<MapRect> rects, out float x0, out float x1, out float z0, out float z1)
    {
        x0 = float.MaxValue; x1 = float.MinValue; z0 = float.MaxValue; z1 = float.MinValue;
        foreach (var m in rects)
        {
            float a = Mathf.Min(m.x0, m.x1), b = Mathf.Max(m.x0, m.x1);
            float c = Mathf.Min(m.z0, m.z1), d = Mathf.Max(m.z0, m.z1);
            if (a < x0) x0 = a; if (b > x1) x1 = b;
            if (c < z0) z0 = c; if (d > z1) z1 = d;
        }
        return x1 - x0 >= 1f && z1 - z0 >= 1f;
    }

    static void Fit(float x0, float x1, float z0, float z1, out int w, out int h)
    {
        float mw = Mathf.Max(1f, x1 - x0), mh = Mathf.Max(1f, z1 - z0);
        w = Mathf.Clamp(Mathf.RoundToInt(448f * Mathf.Max(1f, mw / mh)), 64, 896);
        h = Mathf.Clamp(Mathf.RoundToInt(w * mh / mw), 64, 896);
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
            case 6: return MMC_Stall;   // a stall
            case 7: return MMC_Shop;
            case 8: return MMC_Roof;
            case 9: return MMC_Water;
            default: return MMC_Block;
        }
    }

    void EnsureMiniMap()
    {
        if (mmAbove != null && mmBakedFor == Level.Index && mmBakedStyle == FpsSettings.hudStyle) return;
        BakeMiniMap();
        // The minimap slot drew an empty themed frame for a whole build and nothing in the log said why.
        // One line per bake names what came out of it.
        Debug.Log("MINIMAP: baked level=" + Level.Index + " floors=" + mmFloorCount
            + " above=" + (mmAbove != null) + " under=" + (mmUnder != null)
            + " floor0=" + (mmFloorTex != null && mmFloorTex.Length > 0 && mmFloorTex[0] != null));
    }

    // The picture itself: the map (or the floor he is on), north up, fitted into the box, with his
    // arrow on it. On a floor with rooms, the doors and the room names of that floor go on top.
    void DrawMiniMapCore(Rect r, Color arrow)
    {
        EnsureMiniMap();
        var p = cc.transform.position;
        Texture2D tex; float bx0, bz0, bx1, bz1; int fl = 0;
        if (mmFloorCount > 1)
        {
            fl = Mathf.Clamp(MapKit.FloorAt(p.y), 0, mmFloorCount - 1);
            tex = mmFloorTex[fl];
            if (tex == null) { fl = 0; tex = mmFloorTex[0]; }
            if (tex == null) { NoMap(r); return; }
            bx0 = mmFa[fl]; bz0 = mmFc[fl]; bx1 = mmFb[fl]; bz1 = mmFd[fl];
        }
        else
        {
            bool under = p.y < -1.2f;
            tex = (under && mmUnder != null) ? mmUnder : mmAbove;
            if (tex == null) { NoMap(r); return; }
            bx0 = mmX0; bz0 = mmZ0; bx1 = mmX1; bz1 = mmZ1;
        }
        float mw = Mathf.Max(1f, bx1 - bx0), mh = Mathf.Max(1f, bz1 - bz0);
        float sc = Mathf.Min(r.width / mw, r.height / mh);
        float dw = mw * sc, dh = mh * sc;
        var dst = new Rect(r.x + (r.width - dw) * 0.5f, r.y + (r.height - dh) * 0.5f, dw, dh);
        GUI.DrawTexture(dst, tex, ScaleMode.StretchToFill, false);
        if (mmFloorCount > 1) FloorMarks(fl, dst, bx0, bz0, mw, mh);
        // his place on it, and his facing
        float ax = dst.x + Mathf.Clamp01((p.x - bx0) / mw) * dw;
        float ay = dst.y + (1f - Mathf.Clamp01((p.z - bz0) / mh)) * dh;
        float a = Mathf.Max(dst.width, dst.height) * 0.085f;
        var mm = GUI.matrix;
        GUIUtility.RotateAroundPivot(yaw, new Vector2(ax, ay));
        Icon(new Rect(ax - a, ay - a, a * 2f, a * 2f), "arrow", arrow);
        GUI.matrix = mm;
    }

    // No picture: say so. An empty themed frame reads as a purple bar and hides the bug; this block
    // names the floor and points north, so a missing map is visible as a missing map.
    void NoMap(Rect r)
    {
        RBox(r, HudPalette.Alpha(HudPalette.MapPanel, 0.92f), 8);
        // THE LINES AND THE ARROW DO NOT SHARE A ROW ANY MORE. The arrow disc sat at 70% of the height and
        // covered the name and NORTH under it, which is the purple circle over the labels in his frame.
        Txt(new Rect(r.x + 4, r.y + r.height * 0.16f, r.width - 8, FS(0.03f)), "NO MAP", sSmall, FS(0.017f), HudPalette.Danger, TextAnchor.MiddleCenter);
        string fl = mmFloorCount > 1
            ? MapKit.FloorAt(cc.transform.position.y).ToString()
            : (Level.Name != null ? Level.Name : "-");
        Txt(new Rect(r.x + 4, r.y + r.height * 0.34f, r.width - 8, FS(0.03f)), fl, sSmall, FS(0.016f), HudPalette.Alpha(HudPalette.Ink, 0.95f), TextAnchor.MiddleCenter);
        Txt(new Rect(r.x + 4, r.y + r.height * 0.50f, r.width - 8, FS(0.03f)), "NORTH", sSmall, FS(0.014f), HudPalette.Alpha(HudPalette.Ink, 0.7f), TextAnchor.MiddleCenter);
        // the arrow last and lowest, smaller than the text block is wide, so it cannot reach the lines above
        float a = Mathf.Min(r.width, r.height) * 0.055f;
        Icon(new Rect(r.x + r.width * 0.5f - a, r.y + r.height * 0.80f - a, a * 2f, a * 2f), "arrow", HudPalette.Alpha(HudPalette.MapSelf, 0.95f));
    }

    // The doors and the room names of the floor he is standing on.
    void FloorMarks(int fl, Rect dst, float bx0, float bz0, float mw, float mh)
    {
        var was = GUI.color;
        GUI.color = HudPalette.Alpha(HudPalette.MapObjective, 0.95f);
        foreach (var d in MapKit.Doors)
        {
            if ((int)d.y != fl) continue;
            float px = dst.x + Mathf.Clamp01((d.x - bx0) / mw) * dst.width;
            float py = dst.y + (1f - Mathf.Clamp01((d.z - bz0) / mh)) * dst.height;
            GUI.DrawTexture(new Rect(px - 1.5f, py - 1.5f, 3f, 3f), Texture2D.whiteTexture);
        }
        GUI.color = was;
        var ink = HudPalette.Alpha(HudPalette.Ink, 0.82f);
        foreach (var m in Level.Map)
        {
            if (m.floor != fl || m.label == null || m.kind == 0) continue;
            float rx0 = Mathf.Min(m.x0, m.x1), rx1 = Mathf.Max(m.x0, m.x1);
            float rz0 = Mathf.Min(m.z0, m.z1), rz1 = Mathf.Max(m.z0, m.z1);
            var box = new Rect(dst.x + (rx0 - bx0) / mw * dst.width,
                               dst.y + (1f - (rz1 - bz0) / mh) * dst.height,
                               (rx1 - rx0) / mw * dst.width, (rz1 - rz0) / mh * dst.height);
            if (box.width < 24f || box.height < 11f) continue;     // no room for it: leave it out
            Txt(box, m.label, sSmall, FS(0.0115f), ink, TextAnchor.MiddleCenter);
        }
    }

    // The old HUD's slot: same picture, plain panel.
    void DrawMiniMap(Rect r)
    {
        RBox(r, HudPalette.MapPanel, 10);
        DrawMiniMapCore(r, HudPalette.MapFriend);
        MiniMapBlips(r);
        Txt(new Rect(r.x + 6, r.y + 2, r.width - 12, FS(0.03f)), Level.Name, sSmall, FS(0.020f), HudPalette.Alpha(HudPalette.Ink, 0.55f), TextAnchor.MiddleLeft);
        MiniMapFloorName(r);
    }

    // The themed HUD's slot: the same picture inside its own frame.
    void DrawMiniMapThemed(Rect r)
    {
        HStyles(); var HT = HudTheme.Cur;
        HPanel(r, HT.mapBg, 10f);
        DrawMiniMapCore(r, HudPalette.MapFriend);
        MiniMapBlips(r);
        HFrame(r, 10f);
        Txt(new Rect(r.x + 6, r.y + 2, r.width - 12, FS(0.03f)), Level.Name, hSmall, FS(0.020f), HudPalette.Alpha(HudPalette.Ink, 0.55f), TextAnchor.MiddleLeft);
        MiniMapFloorName(r);
    }

    // Inside a block: which floor the picture is showing, so nobody wonders where the street went.
    void MiniMapFloorName(Rect r)
    {
        if (mmFloorCount < 2) return;
        int fl = Mathf.Clamp(MapKit.FloorAt(cc.transform.position.y), 0, mmFloorCount - 1);
        if (fl >= MapKit.FloorName.Count || string.IsNullOrEmpty(MapKit.FloorName[fl])) return;
        Txt(new Rect(r.x + 6, r.y + 2, r.width - 12, FS(0.03f)), MapKit.FloorName[fl], sSmall, FS(0.014f), HudPalette.Alpha(HudPalette.Ink, 0.6f), TextAnchor.MiddleRight);
    }
}
