using System.Collections.Generic;
using UnityEngine;

// HUD Style: the themed HUD (NEON ALEX default, HAZARD, CRT GREEN, KHAT). Lives in its own file so
// FpsGame.cs only carries the call into it. Same elements in every style; the theme sets colours,
// font, button shape and frame.
public partial class FpsGame
{
    // Settings > Gameplay row. Call it where the HUD SIZE row is drawn: `if (HudStyleRow(lx, y, cx, cw, rh)) changed = true; y += rh * 1.14f;`
    // That tab then has one more row, so its `need` count goes from 8 to 9.
    string[] hudNames;
    bool HudStyleRow(float lx, float y, float cx, float cw, float rh)
    {
        if (hudNames == null || hudNames.Length != HudTheme.All.Length) hudNames = HudTheme.Names();
        hudNames[3] = Loc.L("KHAT");
        Row(lx, y, Loc.L("HUD STYLE"));
        int sel = Seg(new Rect(cx, y, cw, rh * 0.8f), hudNames, FpsSettings.hudStyle);
        if (sel == FpsSettings.hudStyle) return false;
        FpsSettings.hudStyle = sel;
        return true;
    }

    // ---------------------------------------------------------------- HUD theme drawing
    // The HUD has its own three text styles so a theme font never touches the menus.
    GUIStyle hBig, hMid, hSmall; int hKey = -1;

    void HStyles()
    {
        int key = FpsSettings.hudStyle * 2 + (Loc.Arabic ? 1 : 0);
        if (hKey == key && hBig != null) return;
        hKey = key;
        var t = HudTheme.Cur; var f = t.GetFont(Loc.Arabic);
        var bold = (Loc.Arabic || !t.boldLatin) ? FontStyle.Normal : FontStyle.Bold;
        hBig = MkHStyle(f, bold); hMid = MkHStyle(f, bold); hSmall = MkHStyle(f, FontStyle.Normal);
    }

    GUIStyle MkHStyle(Font f, FontStyle fs)
    {
        var st = new GUIStyle(GUI.skin.label) { fontStyle = fs, alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip, richText = false };
        if (f != null) st.font = f;
        st.normal.textColor = Color.white;
        return st;
    }

    // one shape of the theme, centred on c with radius r (half the width)
    void HShape(HudShape sh, Vector2 c, float r, Color col)
    {
        if (r <= 0f) return;
        var m0 = GUI.matrix;
        switch (sh)
        {
            case HudShape.Circle: RBox(new Rect(c.x - r, c.y - r, r * 2, r * 2), col, r); break;
            case HudShape.Square: { float q = r * 0.92f; RBox(new Rect(c.x - q, c.y - q, q * 2, q * 2), col, HudTheme.Cur.round ? q * 0.16f : 0f); } break;
            case HudShape.Diamond:
                { float q = r * 0.72f; GUIUtility.RotateAroundPivot(45f, c); RBox(new Rect(c.x - q, c.y - q, q * 2, q * 2), col, 0f); GUI.matrix = m0; }
                break;
            default: // octagon: a square turned 45 degrees, clipped by its own bounding square
                {
                    float a = r * 0.93f;
                    GUI.BeginGroup(new Rect(c.x - a, c.y - a, a * 2, a * 2));
                    var gc = new Vector2(a, a); float d = a * 1.0f;
                    var m1 = GUI.matrix; GUIUtility.RotateAroundPivot(45f, gc);
                    Fill(new Rect(gc.x - d * 1.0f, gc.y - d * 1.0f, d * 2f, d * 2f), col);
                    GUI.matrix = m1;
                    GUI.EndGroup();
                }
                break;
        }
        GUI.matrix = m0;
    }

    // a panel background, shaped by the theme frame
    void HPanel(Rect r, Color fill, float rad)
    {
        var HT = HudTheme.Cur;
        if (HT.round) RBox(r, fill, rad); else Fill(r, fill);
    }

    // the theme's edge and decoration, drawn over a panel
    void HFrame(Rect r, float rad)
    {
        var HT = HudTheme.Cur; float e = Mathf.Max(1.5f, Screen.height * 0.003f);
        var ec = HT.panelEdge;
        switch (HT.frame)
        {
            case HudFrame.Glass:
                Fill(new Rect(r.x + rad * 0.3f, r.y, r.width - rad * 0.6f, e), ec); Fill(new Rect(r.x + rad * 0.3f, r.yMax - e, r.width - rad * 0.6f, e), ec);
                Fill(new Rect(r.x, r.y + rad * 0.3f, e, r.height - rad * 0.6f), ec); Fill(new Rect(r.xMax - e, r.y + rad * 0.3f, e, r.height - rad * 0.6f), ec);
                break;
            case HudFrame.Hazard:
                {
                    float sh = Mathf.Max(5f, Screen.height * 0.014f);
                    if (r.height < Screen.height * 0.03f) { Fill(new Rect(r.x, r.y, r.width, e), ec); Fill(new Rect(r.x, r.yMax - e, r.width, e), ec); break; }
                    Fill(new Rect(r.x, r.y - sh, r.width, sh), ec);
                    int n = Mathf.Max(2, Mathf.RoundToInt(r.width / (sh * 1.6f)));
                    for (int i = 0; i < n; i += 2) Fill(new Rect(r.x + i * (r.width / n), r.y - sh, r.width / n * 0.55f, sh), new Color(0.04f, 0.04f, 0.04f, 1f));
                    Fill(new Rect(r.x, r.y, e, r.height), ec); Fill(new Rect(r.xMax - e, r.y, e, r.height), ec); Fill(new Rect(r.x, r.yMax - e, r.width, e), ec);
                }
                break;
            case HudFrame.Bracket:
                {
                    float l = Mathf.Min(r.width, r.height) * 0.28f;
                    Fill(new Rect(r.x, r.y, l, e), ec); Fill(new Rect(r.x, r.y, e, l), ec);
                    Fill(new Rect(r.xMax - l, r.y, l, e), ec); Fill(new Rect(r.xMax - e, r.y, e, l), ec);
                    Fill(new Rect(r.x, r.yMax - e, l, e), ec); Fill(new Rect(r.x, r.yMax - l, e, l), ec);
                    Fill(new Rect(r.xMax - l, r.yMax - e, l, e), ec); Fill(new Rect(r.xMax - e, r.yMax - l, e, l), ec);
                }
                break;
            default: // calligraphy: a thin gold line with a small diamond at each corner
                {
                    var m0 = GUI.matrix; float q = e * 2.2f;
                    Fill(new Rect(r.x + q, r.y, r.width - q * 2, e * 0.7f), ec); Fill(new Rect(r.x + q, r.yMax - e * 0.7f, r.width - q * 2, e * 0.7f), ec);
                    Fill(new Rect(r.x, r.y + q, e * 0.7f, r.height - q * 2), ec); Fill(new Rect(r.xMax - e * 0.7f, r.y + q, e * 0.7f, r.height - q * 2), ec);
                    Vector2[] cs = { new Vector2(r.x, r.y), new Vector2(r.xMax, r.y), new Vector2(r.x, r.yMax), new Vector2(r.xMax, r.yMax) };
                    for (int i = 0; i < 4; i++) { GUIUtility.RotateAroundPivot(45f, cs[i]); Fill(new Rect(cs[i].x - q, cs[i].y - q, q * 2, q * 2), ec); GUI.matrix = m0; }
                }
                break;
        }
    }

    Texture2D scanTex;
    void HScanlines()
    {
        if (scanTex == null)
        {
            scanTex = new Texture2D(1, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            scanTex.SetPixels(new[] { new Color(0, 0, 0, 0.22f), new Color(0, 0, 0, 0f), new Color(0, 0, 0, 0f), new Color(0, 0, 0, 0f) });
            scanTex.Apply();
        }
        GUI.DrawTextureWithTexCoords(new Rect(0, 0, Screen.width, Screen.height), scanTex, new Rect(0, 0, 1f, Screen.height / 4f));
    }

    void DrawTouchControlsThemed()
    {
        HStyles(); var HT = HudTheme.Cur;
        float H = Screen.height;
        // floating stick
        float R = H * 0.10f;
        // the resting stick sits above the minimap block, clear of the objective line
        Vector2 o = moveFinger >= 0 ? moveOrigin : new Vector2(FpsSettings.hudLayout == 1 ? Screen.width * 0.87f : Screen.width * 0.115f, H * 0.545f);
        HShape(HudShape.Circle, o, R, new Color(HT.btnRim.r, HT.btnRim.g, HT.btnRim.b, moveFinger >= 0 ? 0.85f : 0.55f));
        HShape(HudShape.Circle, o, R - Mathf.Max(2f, R * 0.035f), new Color(HT.btnFill.r, HT.btnFill.g, HT.btnFill.b, moveFinger >= 0 ? 0.55f : 0.35f));
        Vector2 k = o + new Vector2(moveVec.x, -moveVec.y) * R; float kr = R * 0.42f;
        HShape(HT.padShape == HudShape.Square ? HudShape.Square : HudShape.Circle, k, kr, new Color(HT.accent.r, HT.accent.g, HT.accent.b, moveFinger >= 0 ? 0.95f : 0.65f));
        if (sprinting) Icon(new Rect(o.x - R * 0.3f, o.y - R * 1.45f, R * 0.6f, R * 0.6f), "sprint", HT.accent);
        string[] ic = { "fire", "aim", "jump", "crouch", "reload", "swap", "pause", "fire", "info", "grenade", "door" };
        for (int b = 0; b < NBtn; b++)
        {
            if ((Btn)b == Btn.FireL) continue;   // one fire button, not a second disc in the middle of the play area
            if ((Btn)b == Btn.Open && focusDoor == null) continue;   // the door button only exists at a door
            float r; var c = BtnCenter(b, out r);
            bool on = btnFinger[b] >= 0 || (b == (int)Btn.Aim && adsTarget > 0.5f) || (b == (int)Btn.Crouch && crouchToggle) || (b == (int)Btn.Reload && reloadT > 0f);
            // style 2: a filled dark disc with a thin light rim, which is the option he picked
            float rim = Mathf.Max(2f, r * 0.055f);
            HudShape shp = b == (int)Btn.Fire ? HT.fireShape : b == (int)Btn.Aim ? HT.aimShape : (b == (int)Btn.Jump || b == (int)Btn.Crouch || b == (int)Btn.Swap) ? HT.padShape : HT.otherShape;
            if (HT.frame == HudFrame.Hazard) rim = Mathf.Max(3f, r * 0.10f);
            HShape(shp, c, r, on ? new Color(HT.accent2.r, HT.accent2.g, HT.accent2.b, 0.95f) : HT.btnRim);
            float rin = r - rim;
            HShape(shp, c, rin, on ? new Color(HT.accent.r, HT.accent.g, HT.accent.b, 0.92f) : HT.btnFill);
            if (HT.frame == HudFrame.Hazard && shp == HudShape.Circle && b == (int)Btn.Fire)
                for (int st = 0; st < 16; st++)
                {
                    var mm0 = GUI.matrix; GUIUtility.RotateAroundPivot(st * 22.5f, c);
                    Fill(new Rect(c.x - r * 0.07f, c.y - r, r * 0.14f, rim), new Color(0.04f, 0.04f, 0.04f, 1f));
                    GUI.matrix = mm0;
                }
            float ir = r * (b == (int)Btn.Fire || b == (int)Btn.FireL ? 1.1f : 1.2f);
            Icon(new Rect(c.x - ir / 2f * 1.0f, c.y - ir / 2f, ir, ir), b == (int)Btn.Map ? "controls" : ic[b], on ? HT.iconOn : new Color(HT.ink.r, HT.ink.g, HT.ink.b, 0.9f));
        }
        if (HT.scanlines) HScanlines();
    }

    void DrawHudThemed()
    {
        HStyles(); var HT = HudTheme.Cur;
        float W = Screen.width, H = Screen.height;
        if (FpsSettings.vignette) { if (vigTex == null) vigTex = MakeVignette(); var o = GUI.color; GUI.color = new Color(1, 1, 1, 0.55f); GUI.DrawTexture(new Rect(0, 0, W, H), vigTex); GUI.color = o; }
        // crosshair reacts to spread
        float cx = W / 2, cy = H / 2, gap = H * 0.008f + spread * H * 0.011f, len = H * 0.018f, th = Mathf.Max(2, H * 0.003f);
        // with a scope on, the crosshair goes away and the scope takes over
        float scopeK = attScope ? Mathf.Clamp01((adsT - 0.5f) * 2f) : 0f;
        float ca = (1f - 0.5f * adsT) * (1f - scopeK); Color ch = new Color(1, 1, 1, 0.9f * ca);
        Fill(new Rect(cx - gap - len, cy - th / 2, len, th), ch); Fill(new Rect(cx + gap, cy - th / 2, len, th), ch);
        Fill(new Rect(cx - th / 2, cy - gap - len, th, len), ch); Fill(new Rect(cx - th / 2, cy + gap, th, len), ch);
        Fill(new Rect(cx - th / 2, cy - th / 2, th, th), ch);
        if (scopeK > 0.01f) DrawScope(W, H, scopeK);
        if (hitMarkerT > 0)
        {
            Color hm = hitKill ? new Color(1, 0.2f, 0.2f, 1) : Color.white; float a = hitMarkerT / 0.18f; hm.a = a;
            var m = GUI.matrix; GUIUtility.RotateAroundPivot(45f, new Vector2(cx, cy));
            float g = H * 0.022f, l = H * 0.018f;
            Fill(new Rect(cx - g - l, cy - th / 2, l, th), hm); Fill(new Rect(cx + g, cy - th / 2, l, th), hm);
            Fill(new Rect(cx - th / 2, cy - g - l, th, l), hm); Fill(new Rect(cx - th / 2, cy + g, th, l), hm);
            GUI.matrix = m;
        }
        // damage numbers: world position lifted a little so they clear the body
        var camc = cam != null ? cam.GetComponent<Camera>() : null;
        if (camc != null)
            for (int i = 0; i < dmgNums.Count; i++)
            {
                var dn = dmgNums[i];
                Vector3 sp = camc.WorldToScreenPoint(dn.p + Vector3.up * 0.18f);
                if (sp.z <= 0.2f) continue;
                float a = Mathf.Clamp01(dn.t / 0.45f);
                float sc = dn.head > 0.5f ? 0.042f : 0.034f;
                Color dc = dn.head > 0.5f ? new Color(1f, 0.82f, 0.25f, a) : new Color(1f, 1f, 1f, a * 0.92f);
                float w2 = W * 0.16f, h2 = H * 0.05f;
                Txt(new Rect(sp.x - w2 / 2f, H - sp.y - h2 / 2f, w2, h2), Mathf.RoundToInt(dn.v).ToString() + (dn.head > 0.5f ? "!" : ""), hBig, FS(sc), dc, TextAnchor.MiddleCenter);
            }
        if (hurtT > 0 && FpsSettings.vignette) Fill(new Rect(0, 0, W, H), new Color(0.8f, 0, 0, hurtT * 0.6f));
        else if (hurtT > 0) Fill(new Rect(0, 0, W, H), new Color(0.8f, 0, 0, hurtT * 0.25f));

        // blood vignette: a red edge that stays while health is low and pulses faster as it drops
        if (!dead && health > 0f && health < 40f)
        {
            float lowv = Mathf.Clamp01((40f - health) / 40f);
            float pl = 0.55f + 0.45f * Mathf.Sin(Time.time * (2.2f + lowv * 3.5f));
            float al = lowv * (0.28f + 0.32f * pl);
            if (vigTex == null) vigTex = MakeVignette();
            var o3 = GUI.color; GUI.color = new Color(1f, 0.14f, 0.12f, al);
            GUI.DrawTexture(new Rect(0, 0, W, H), vigTex); GUI.color = o3;
        }

        // hit direction: a red bar on the ring around the crosshair, pointing at whoever shot him
        if (hitDirT > 0f)
        {
            float ha = Mathf.Clamp01(hitDirT / 1.4f);
            var m1 = GUI.matrix;
            var cen = new Vector2(W * 0.5f, H * 0.5f);
            GUIUtility.RotateAroundPivot(hitDirDeg, cen);
            float rad = H * 0.235f, bw = W * 0.085f, bh = H * 0.010f;
            RBox(new Rect(cen.x - bw * 0.5f, cen.y - rad - bh * 0.5f, bw, bh), new Color(0.95f, 0.14f, 0.11f, 0.9f * ha), bh * 0.5f);
            GUI.matrix = m1;
        }

        // bottom-right block: ammo and health together, sitting in the strip under the action
        // buttons so the thumb never covers them, which is where BF4 puts the pair
        float ax2 = W * 0.895f;
        Txt(new Rect(W * 0.55f, H * 0.843f, W * 0.30f, H * 0.030f), wpns[curW].name, hSmall, FS(0.024f), new Color(1, 1, 1, 0.7f), TextAnchor.MiddleRight);
        if (curW == 4) Txt(new Rect(W * 0.55f, H * 0.905f, ax2 - W * 0.55f, H * 0.070f), Loc.T("hud.knife"), hBig, FS(0.048f), HT.ink, TextAnchor.MiddleRight);
        else if (reloadT > 0) Txt(new Rect(W * 0.55f, H * 0.905f, ax2 - W * 0.55f, H * 0.070f), Loc.T("hud.reloading"), hBig, FS(0.048f), HT.hot, TextAnchor.MiddleRight);
        else
        {
            // the loaded rounds read as one number, the reserve as a thin red line beside it
            float apulse = 0.62f + 0.38f * Mathf.Sin(Time.time * 9f);
            Color acol = ammo <= LowAmmo() ? new Color(1f, 0.32f, 0.24f, apulse) : HT.ink;
            Txt(new Rect(W * 0.735f, H * 0.898f, W * 0.160f, H * 0.078f), ammo.ToString(), hBig, FS(0.068f), acol, TextAnchor.MiddleRight);
            Txt(new Rect(W * 0.900f, H * 0.905f, W * 0.09f, H * 0.050f), "| " + reserve, hMid, FS(0.028f), new Color(HT.hot.r, HT.hot.g, HT.hot.b, 0.9f), TextAnchor.MiddleLeft);
        }
        // health meter on the ammo's left, its number in the label above the bar
        float hbw = W * 0.115f, hbh = H * 0.013f, hbx = W * 0.615f;
        Txt(new Rect(hbx, H * 0.862f, hbw, H * 0.026f), Loc.F("hud.health", Mathf.CeilToInt(health)), hSmall, FS(0.018f), new Color(1, 1, 1, 0.6f), TextAnchor.MiddleLeft);
        RBox(new Rect(hbx, H * 0.892f, hbw, hbh), new Color(0, 0, 0, 0.55f), HT.round ? hbh / 2 : 0f);
        HFrame(new Rect(hbx - 2, H * 0.892f - 2, hbw + 4, hbh + 4), 0f);
        RBox(new Rect(hbx, H * 0.892f, Mathf.Max(hbh, hbw * Mathf.Clamp01(health / 100f)), hbh), health > 35 ? HT.accent : new Color(1f, 0.36f, 0.28f), HT.round ? hbh / 2 : 0f);
        Icon(new Rect(W * 0.520f, H * 0.882f, H * 0.030f, H * 0.030f), "grenade", grenCount > 0 ? new Color(0.85f, 0.92f, 0.75f) : new Color(1, 1, 1, 0.25f));
        Txt(new Rect(W * 0.556f, H * 0.877f, W * 0.07f, H * 0.036f), "x" + grenCount, hSmall, FS(0.024f), grenCount > 0 ? Color.white : new Color(1, 1, 1, 0.35f), TextAnchor.MiddleLeft);

        // squad score
        int a0 = Alive(TeamPlayer), a1 = Alive(TeamRival);
        float tw = W * 0.40f, tx0 = W * 0.5f - tw * 0.5f, ty0 = H * 0.030f, th0 = H * 0.075f, hgap = W * 0.004f;
        HPanel(new Rect(tx0, ty0, tw * 0.5f - hgap, th0), HT.panel, th0 * 0.16f);
        Fill(new Rect(tx0 + 10, ty0 + th0 - Mathf.Max(2f, H * 0.0035f), tw * 0.5f - hgap - 20, Mathf.Max(2f, H * 0.0035f)), HT.hot);
        HPanel(new Rect(tx0 + tw * 0.5f + hgap, ty0, tw * 0.5f - hgap, th0), HT.panel, th0 * 0.16f);
        Txt(new Rect(tx0, ty0, tw * 0.5f - hgap, th0 * 0.62f), Loc.F("hud.metro", teamKills[TeamPlayer]), hBig, FS(0.040f), Color.white, TextAnchor.MiddleCenter);
        Txt(new Rect(tx0, ty0 + th0 * 0.58f, tw * 0.5f - hgap, th0 * 0.40f), a0 + " / " + PerTeam + " ALIVE", hSmall, FS(0.019f), new Color(1, 1, 1, 0.75f), TextAnchor.MiddleCenter);
        Txt(new Rect(tx0 + tw * 0.5f + hgap, ty0, tw * 0.5f - hgap, th0 * 0.62f), Loc.F("hud.street", teamKills[TeamRival]), hBig, FS(0.040f), Color.white, TextAnchor.MiddleCenter);
        Txt(new Rect(tx0 + tw * 0.5f + hgap, ty0 + th0 * 0.58f, tw * 0.5f - hgap, th0 * 0.40f), a1 + " / " + PerTeam + " ALIVE", hSmall, FS(0.019f), new Color(1, 1, 1, 0.75f), TextAnchor.MiddleCenter);

        HFrame(new Rect(tx0, ty0, tw * 0.5f - hgap, th0), th0 * 0.16f); HFrame(new Rect(tx0 + tw * 0.5f + hgap, ty0, tw * 0.5f - hgap, th0), th0 * 0.16f);

        // kill feed, top right and under the pause and map buttons so the text is never behind them
        for (int i = 0; i < feedText.Count; i++)
            Txt(new Rect(W * 0.50f, H * 0.135f + i * H * 0.038f, W * 0.475f, H * 0.038f), feedText[i], hSmall, FS(0.026f), new Color(1, 1, 1, Mathf.Clamp01(feedT[i])), TextAnchor.MiddleRight);

        // stamina, low centre: the left column belongs to the stick and the minimap block
        if (stamina < 0.999f) { float sw = W * 0.13f; Fill(new Rect(W * 0.30f, H * 0.955f, sw, H * 0.008f), new Color(1, 1, 1, 0.15f)); Fill(new Rect(W * 0.30f, H * 0.955f, sw * stamina, H * 0.008f), staminaLock ? new Color(1, 0.4f, 0.3f) : HT.accent); }

        // minimap block, bottom left: the objective, the compass and the map, which is how BF4
        // keeps them, and it leaves the top left free for the match text
        float mmS = H * 0.22f, mmX = W * 0.025f, mmY = H * 0.985f - mmS;
        Txt(new Rect(mmX, mmY - H * 0.112f, mmS * 2.6f, H * 0.026f), Loc.T("hud.objective"), hSmall, FS(0.019f), HT.hot, TextAnchor.MiddleLeft);
        Txt(new Rect(mmX, mmY - H * 0.088f, mmS * 2.6f, H * 0.026f), Mission.Line(matchKills, objT, objWaves, lives), hSmall, FS(0.019f), new Color(1, 1, 1, 0.6f), TextAnchor.MiddleLeft);
        CompassThemed(new Rect(mmX, mmY - H * 0.040f, mmS, H * 0.028f));
        DrawMiniMapThemed(new Rect(mmX, mmY, mmS, mmS));

        // temporary ground readout, first fifteen seconds of a match only
        if (groundDbgT > 0f && groundDbgN > 0)
        {
            for (int i = 0; i < groundDbgN; i++)
                Txt(new Rect(W * 0.02f, H * 0.20f + i * H * 0.022f, W * 0.6f, H * 0.022f), groundDbg[i], hSmall, FS(0.016f), new Color(1f, 0.95f, 0.4f, 0.85f), TextAnchor.MiddleLeft);
            Txt(new Rect(W * 0.02f, H * 0.20f - H * 0.024f, W * 0.6f, H * 0.022f), "GROUND CHECK (temporary, 15 s)", hSmall, FS(0.016f), new Color(1f, 0.6f, 0.3f, 0.9f), TextAnchor.MiddleLeft);
        }

        // fps overlay
        if (FpsSettings.showFps)
        {
            int cap = FpsSettings.fpsCap; bool ok = avgFps >= cap * 0.92f;
            if (DevHud) Txt(new Rect(W * 0.35f, H * 0.950f, W * 0.30f, H * 0.035f), Mathf.RoundToInt(avgFps) + " FPS  |  cap " + cap + "  |  low " + Mathf.RoundToInt(lowFps), hSmall, FS(0.022f), ok ? new Color(0.5f, 1f, 0.55f) : new Color(1f, 0.75f, 0.3f), TextAnchor.MiddleCenter);
            if (DevHud && holdWarn.Length > 0) Txt(new Rect(W * 0.2f, H * 0.115f, W * 0.6f, H * 0.04f), holdWarn, hSmall, FS(0.024f), new Color(1f, 0.75f, 0.3f), TextAnchor.MiddleCenter);
        }
        if (DevHud) Txt(new Rect(W * 0.012f, H * 0.008f, W * 0.6f, H * 0.03f), Version, hSmall, FS(0.02f), new Color(1, 1, 1, 0.35f), TextAnchor.MiddleLeft);

        DrawTouchControlsThemed();
        if (dead)
        {
            Dim(0.6f);
            Txt(new Rect(0, H * 0.4f, W, H * 0.2f), Loc.T("hud.died"), hBig, FS(0.12f), new Color(1, 0.35f, 0.3f), TextAnchor.MiddleCenter);
        }
    }

    // A compass strip over the minimap: the letters ride with the yaw, so north is where it is.
    void CompassThemed(Rect r)
    {
        HStyles(); var HT = HudTheme.Cur;
        HPanel(r, new Color(HT.panel.r, HT.panel.g, HT.panel.b, 0.5f), r.height * 0.2f);
        float span = 120f;
        string[] names = { "N", "E", "S", "W" };
        for (int deg = 0; deg < 360; deg += 15)
        {
            float dd = Mathf.DeltaAngle(yaw, deg);
            if (Mathf.Abs(dd) > span * 0.5f) continue;
            float x = r.x + r.width * 0.5f + (dd / span) * r.width;
            bool card = deg % 90 == 0;
            Fill(new Rect(x, r.yMax - r.height * (card ? 0.34f : 0.20f), Mathf.Max(1f, r.width * 0.004f), r.height * (card ? 0.32f : 0.18f)), new Color(1, 1, 1, card ? 0.55f : 0.3f));
            if (card) Txt(new Rect(x - r.width * 0.09f, r.y, r.width * 0.18f, r.height * 0.72f), names[deg / 90], hSmall, FS(0.019f), new Color(1, 1, 1, 0.9f), TextAnchor.MiddleCenter);
        }
        Fill(new Rect(r.x + r.width * 0.5f - Mathf.Max(1f, r.width * 0.003f), r.y, Mathf.Max(2f, r.width * 0.006f), r.height), HT.accent);
    }

    void DrawMiniMapThemed(Rect r)
    {
        HStyles(); var HT = HudTheme.Cur;
        bool under = cc.transform.position.y < -1.2f;
        float s = r.width / 70f;   // 70 m across
        HPanel(r, HT.mapBg, 10f);
        GUI.BeginGroup(r);
        var pc = new Vector2(r.width / 2f, r.height / 2f);
        var m = GUI.matrix;
        GUIUtility.RotateAroundPivot(-yaw, pc);
        GUI.BeginGroup(new Rect(pc.x, pc.y, 1, 1));   // origin = player position
        var p3 = cc.transform.position; DrawMapLayer(under, new Vector2(p3.x, p3.z), s, false);
        // Hostiles, live: one small red diamond per living enemy inside the map's radius. They are
        // drawn in the same rotated frame as the map, so they move with it and cost nothing beyond a
        // handful of quads - no per-frame allocation, no raycast, no texture.
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e == null || e.hp <= 0f || e.t == null) continue;
            Vector3 d = e.t.position - p3;
            float ex = d.x * s, ey = -d.z * s;
            bool off = Mathf.Abs(ex) > r.width * 0.5f || Mathf.Abs(ey) > r.height * 0.5f;
            float since = Time.time - e.firedAt;
            if (since < 4f)
            {
                // he just fired: a blip that stays on the map for four seconds, even outside the 35 m,
                // with a ring that pulses so it is obvious rather than a dot among dots
                float ax = ex, ay = ey;
                if (off) { float m2 = Mathf.Max(Mathf.Abs(ex) / (r.width * 0.5f), Mathf.Abs(ey) / (r.height * 0.5f)); ax /= m2; ay /= m2; }
                float pulse = 1f + 0.5f * Mathf.Sin(Time.time * 16f), q = 26f * pulse, al = 1f - since / 4f;
                Fill(new Rect(ax - q / 2f, ay - q / 2f, q, q), new Color(1f, 0.15f, 0.1f, 0.30f + 0.45f * al));
                Fill(new Rect(ax - 7, ay - 7, 14, 14), new Color(1f, 0.95f, 0.4f, 1f));
            }
            if (off)
            {
                // outside the 35 m the map covers: pin him to the rim, pointing which way to turn
                float mm = Mathf.Max(Mathf.Abs(ex) / (r.width * 0.5f), Mathf.Abs(ey) / (r.height * 0.5f));
                ex /= mm; ey /= mm;
                Fill(new Rect(ex - 3, ey - 3, 6, 6), new Color(1f, 0.30f, 0.24f, 0.55f));
                continue;
            }
            Fill(new Rect(ex - 4, ey - 4, 8, 8), new Color(1f, 0.28f, 0.22f, 0.95f));
            Fill(new Rect(ex - 1, ey - 1, 2, 2), new Color(0f, 0f, 0f, 0.85f));
        }
        GUI.EndGroup();
        GUI.matrix = m;
        // player marker (fixed, always pointing up)
        Icon(new Rect(pc.x - r.height * 0.08f, pc.y - r.height * 0.08f, r.height * 0.16f, r.height * 0.16f), "arrow", HT.accent);
        GUI.EndGroup();
        HFrame(r, 10f);
        Txt(new Rect(r.x + 6, r.y + 2, r.width - 12, FS(0.03f)), !Level.HasUnderground ? "YARD" : under ? Loc.T("map.underground") : Loc.T("map.street"), hSmall, FS(0.020f), new Color(1, 1, 1, 0.55f), TextAnchor.MiddleLeft);
    }

}
