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
        st.normal.textColor = HudPalette.Ink;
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
        if (!HudPalette.Scanlines) return;      // the other three styles do not pay for an overlay they never show
        if (scanTex == null)
        {
            scanTex = new Texture2D(1, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            scanTex.SetPixels(new[] { HudPalette.Scanline, new Color(0, 0, 0, 0f), new Color(0, 0, 0, 0f), new Color(0, 0, 0, 0f) });
            scanTex.Apply();
        }
        GUI.DrawTextureWithTexCoords(ScreenRect(), scanTex, new Rect(0, 0, 1f, Screen.height / 4f));
    }

    // amber on charcoal, the same family as the rest of the hud, in the top left where nothing is
    // aimed at. Six short lines: the frame, the frame in milliseconds, memory, the heap, the draw calls
    // and the triangles, plus which load level is running.
    void DrawPerf(float W, float H)
    {
        float pw = W * 0.46f, ph = H * 0.225f;
        float x = W * 0.012f, y = H * 0.012f;
        Fill(new Rect(x, y, pw, ph), HudPalette.Alpha(HudPalette.PerfPanel, 0.78f));
        Color amber = HudPalette.PerfText;
        float lh = ph / 8f;
        int fs = FS(0.020f);
        Txt(new Rect(x + W * 0.012f, y + lh * 0.2f, pw, lh), Mathf.RoundToInt(PerfOverlay.Fps) + " FPS", hSmall, fs, amber, TextAnchor.MiddleLeft);
        Txt(new Rect(x + W * 0.012f, y + lh * 1.2f, pw, lh), PerfOverlay.Ms.ToString("0.0") + " ms", hSmall, fs, amber, TextAnchor.MiddleLeft);
        Txt(new Rect(x + W * 0.012f, y + lh * 2.2f, pw, lh), "mem " + PerfOverlay.MemMb + " MB", hSmall, fs, amber, TextAnchor.MiddleLeft);
        Txt(new Rect(x + W * 0.012f, y + lh * 3.2f, pw, lh), "heap " + PerfOverlay.HeapMb + " MB", hSmall, fs, amber, TextAnchor.MiddleLeft);
        Txt(new Rect(x + W * 0.012f, y + lh * 4.2f, pw, lh), "dc " + DrawCalls + "  tri " + PerfOverlay.Triangles, hSmall, fs, amber, TextAnchor.MiddleLeft);
        Txt(new Rect(x + W * 0.012f, y + lh * 5.2f, pw, lh), PerfOverlay.LoadName, hSmall, fs, HudPalette.Ink, TextAnchor.MiddleLeft);
        Txt(new Rect(x + W * 0.012f, y + lh * 6.2f, pw, lh), handsRig != null ? handsRig.PerfLine : "hands: none", hSmall, fs, amber, TextAnchor.MiddleLeft);
        Txt(new Rect(x + W * 0.012f, y + lh * 7.2f, pw * 1.6f, lh), PerfOverlay.Extra, hSmall, fs, HudPalette.Alpha(HudPalette.Ink, 0.75f), TextAnchor.MiddleLeft);
    }

    // The viewmodel readout, under the perf box: the rig state, the material the arms and the rifle really
    // ended up with (name, shader, colour map and its size), the rifle's measured length, and how far the
    // receiver sits from the eye. Short lines on purpose: it is read off a phone screenshot.
    void DrawHandsDiag(float W, float H)
    {
        // The owner line comes first, because everything under it describes one rig and a rig that is
        // switched off still reports itself: the white hands in build 1007 were a readout of the rifle rig
        // while the pistol package was the thing on screen. Which of the three is drawing is a fact, not a
        // deduction, so it is printed every frame next to the numbers.
        var lines = new List<string>();
        lines.Add("OWNER rig" + (rigInUse ? 1 : 0)
            + " arms" + (armRoot != null && armRoot.gameObject.activeSelf ? 1 : 0)
            + " tt" + (tt33 != null && tt33.gameObject.activeSelf ? 1 : 0)
            + " w" + curW
            + " vmL " + (vmLight != null ? vmLight.intensity.ToString("F2") + (vmLight.enabled ? "on" : "off") : "none"));
        // the size in pixels, straight under the owner line: hip, sights, mid-reload, and how far the
        // sights differ from the hip in percent. This is the number that was promised not to move.
        lines.Add(VmPxLine());
        if (handsRig != null && handsRig.Diag != null) lines.AddRange(handsRig.Diag);
        // The body under the camera is drawn on purpose (layer 9), with its arms and head cut out of the
        // mesh. If that cut did not run, the whole body is set to shadows only. So "his own arms are in the
        // frame" is answered by this one line: cut 1 means the arms were removed from the mesh.
        lines.Add("BODY cut " + (PlayerBody.CutOk ? 1 : 0) + " layer " + PlayerBody.BodyLayer);
        // the root the game's own weapon meshes hang off: when the rig is not the thing drawing, this is, and
        // an object that is off, at zero scale, or on a layer the camera skips draws nothing at all
        {
            int wren = 0, wtot = 0;
            if (weapon != null)
                foreach (var wr in weapon.GetComponentsInChildren<Renderer>(true))
                { wtot++; if (wr != null && wr.enabled && wr.gameObject.activeInHierarchy) wren++; }
            lines.Add("WPN " + (weapon == null ? "none" : (weapon.gameObject.activeSelf ? "act" : "OFF")
                + " sc " + weapon.localScale.x.ToString("F3") + " layer " + weapon.gameObject.layer
                + " rend " + wren + "/" + wtot));
        }
        if (tt33 != null && tt33.Diag != null) lines.AddRange(tt33.Diag);
        // and when there is no rig at all, the reason it did not build: that is the case where the player
        // holds an empty pair of hands, and it used to be the one case with nothing on the screen
        else lines.Add("TT33 none " + Tt33Rig.LastFail);
        // THE FRAME AUDIT. Every renderer the camera will draw, one line each: which rig it belongs to, its
        // name, its slots, the material and shader it really carries, whether the colour map is bound, and
        // whether it is switched on. The arms of the rig model are one skinned mesh, so a white hand next to
        // a coloured one is a second object in the frame - and this is the list that says which object it is.
        // Switched-off weapon and glove renderers are left out: they draw nothing, so they cannot be the
        // white hand, and their lines would push the ones that matter off the screen.
        if (cam != null)
        {
            var rs = cam.GetComponentsInChildren<Renderer>(true);
            int shown = 0, total = 0;
            for (int i = 0; i < rs.Length; i++)
            {
                var r = rs[i];
                if (r == null) continue;
                string tag = AuditTag(r);
                bool draws = r.enabled && r.gameObject.activeInHierarchy;
                if (!draws && (tag == "WPN" || tag == "GLOVE")) continue;
                total++;
                if (shown >= 9) continue;
                lines.Add(HandsRig.Audit(r, tag));
                shown++;
            }
            if (total > shown) lines.Add("A +" + (total - shown) + " more, all in the steps log");
        }
        if (lines.Count == 0) return;
        float lh = H * 0.022f;
        float pw = W * 0.94f;
        float x = W * 0.012f;
        float y = H * 0.012f + H * 0.20f + H * 0.010f;
        Fill(new Rect(x, y, pw, lh * lines.Count + H * 0.008f), HudPalette.Alpha(HudPalette.PerfPanel, 0.80f));
        int fs = FS(0.0145f);
        for (int i = 0; i < lines.Count; i++)
        {
            Color c = i <= 2 ? HudPalette.PerfText : HudPalette.Ink;
            Txt(new Rect(x + W * 0.010f, y + H * 0.004f + lh * i, pw, lh), lines[i], hSmall, fs, c, TextAnchor.MiddleLeft);
        }
    }

    void DrawTouchControlsThemed()
    {
        HStyles(); var HT = HudTheme.Cur;
        float H = Screen.height;
        // floating stick
        float R = H * 0.10f;
        // the stick is drawn only while a thumb is on it: a resting disc tells the player nothing the
        // thumb does not already know, and the one on the left was a quarter of the screen
        if (moveFinger >= 0)
        {
            Vector2 o = moveOrigin;
            HShape(HudShape.Circle, o, R, new Color(HT.btnRim.r, HT.btnRim.g, HT.btnRim.b, 0.85f));
            HShape(HudShape.Circle, o, R - Mathf.Max(2f, R * 0.035f), new Color(HT.btnFill.r, HT.btnFill.g, HT.btnFill.b, 0.55f));
            Vector2 k = o + new Vector2(moveVec.x, -moveVec.y) * R; float kr = R * 0.42f;
            HShape(HT.padShape == HudShape.Square ? HudShape.Square : HudShape.Circle, k, kr, new Color(HT.accent.r, HT.accent.g, HT.accent.b, 0.95f));
            if (sprinting) Icon(new Rect(o.x - R * 0.3f, o.y - R * 1.45f, R * 0.6f, R * 0.6f), "sprint", HT.accent);
        }
        string[] ic = { "fire", "aim", "jump", "crouch", "reload", "swap", "pause", "fire", "info", "grenade", "door", "leanl", "leanr" };
        for (int b = 0; b < NBtn; b++)
        {
            if (!OnHud(b)) continue;   // the map opens from the pause menu; one fire disc is enough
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
            string lb = BtnLabel(b);
            if (lb != null)
                Txt(new Rect(c.x - r * 1.7f, c.y + r + r * 0.05f, r * 3.4f, r * 0.62f), lb, hSmall, FS(0.019f), new Color(HT.ink.r, HT.ink.g, HT.ink.b, 0.75f), TextAnchor.UpperCenter);
        }
        if (HT.scanlines) HScanlines();
    }

    void DrawHudThemed()
    {
        HStyles(); var HT = HudTheme.Cur;
        float W = Screen.width, H = Screen.height;
        if (FpsSettings.vignette) { if (vigTex == null) vigTex = MakeVignette(); var o = GUI.color; GUI.color = new Color(1, 1, 1, 0.55f); GUI.DrawTexture(ScreenRect(), vigTex); GUI.color = o; }
        // crosshair reacts to spread
        float cx = W / 2, cy = H / 2, gap = H * 0.008f + spread * H * 0.011f, len = H * 0.018f, th = Mathf.Max(2, H * 0.003f);
        // with a scope on, the crosshair goes away and the scope takes over - except on the ACR, whose optic
        // is hidden while aiming, so there the crosshair IS the sight: it stays lit and the gap the spread
        // sets is the aim, tightening with the aim value.
        bool acrSight = acrVm != null && acrVm.Ready;
        float scopeK = (attScope && !acrSight) ? Mathf.Clamp01((adsT - 0.5f) * 2f) : 0f;
        float ca = acrSight ? 1f : (1f - 0.5f * adsT) * (1f - scopeK); Color ch = new Color(1, 1, 1, 0.9f * ca);
        Fill(new Rect(cx - gap - len, cy - th / 2, len, th), ch); Fill(new Rect(cx + gap, cy - th / 2, len, th), ch);
        Fill(new Rect(cx - th / 2, cy - gap - len, th, len), ch); Fill(new Rect(cx - th / 2, cy + gap, th, len), ch);
        Fill(new Rect(cx - th / 2, cy - th / 2, th, th), ch);
        if (scopeK > 0.01f) DrawScope(W, H, scopeK);
        if (hitMarkerT > 0)
        {
            Color hm = hitKill ? HudPalette.Danger : Color.white; float a = hitMarkerT / 0.18f; hm.a = a;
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
        // hit flash: the same edge vignette the low-health warning uses, at low alpha. A full-screen
        // fill at 0.6 alpha turned the whole view red and hid the fight behind it.
        if (hurtT > 0)
        {
            if (vigTex == null) vigTex = MakeVignette();
            float fhA = Mathf.Clamp01(hurtT / 0.35f) * (FpsSettings.vignette ? 0.45f : 0.22f);
            var fhO = GUI.color; GUI.color = HudPalette.Alpha(HudPalette.DamageStrong, fhA);
            GUI.DrawTexture(ScreenRect(), vigTex); GUI.color = fhO;
        }

        // blood vignette: a red edge that stays while health is low and pulses faster as it drops
        if (!dead && health > 0f && health < 40f)
        {
            float lowv = Mathf.Clamp01((40f - health) / 40f);
            float pl = 0.55f + 0.45f * Mathf.Sin(Time.time * (2.2f + lowv * 3.5f));
            float al = lowv * (0.28f + 0.32f * pl);
            if (vigTex == null) vigTex = MakeVignette();
            var o3 = GUI.color; GUI.color = HudPalette.Alpha(HudPalette.DamageLight, al);
            GUI.DrawTexture(ScreenRect(), vigTex); GUI.color = o3;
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
        Txt(new Rect(W * 0.55f, H * 0.843f, W * 0.30f, H * 0.030f), wpns[curW].name, hSmall, FS(0.024f), HudPalette.Alpha(HudPalette.Ink, 0.7f), TextAnchor.MiddleRight);
        if (curW == 4) Txt(new Rect(W * 0.55f, H * 0.905f, ax2 - W * 0.55f, H * 0.070f), Loc.T("hud.knife"), hBig, FS(0.048f), HT.ink, TextAnchor.MiddleRight);
        else if (reloadT > 0) Txt(new Rect(W * 0.55f, H * 0.905f, ax2 - W * 0.55f, H * 0.070f), Loc.T("hud.reloading"), hBig, FS(0.048f), HT.hot, TextAnchor.MiddleRight);
        else
        {
            // the loaded rounds read as one number, the reserve as a thin red line beside it
            float apulse = 0.62f + 0.38f * Mathf.Sin(Time.time * 9f);
            Color acol = ammo <= LowAmmo() ? HudPalette.Alpha(HudPalette.LowAmmo, apulse) : HT.ink;
            Txt(new Rect(W * 0.735f, H * 0.898f, W * 0.160f, H * 0.078f), ammo.ToString(), hBig, FS(0.068f), acol, TextAnchor.MiddleRight);
            Txt(new Rect(W * 0.900f, H * 0.905f, W * 0.09f, H * 0.050f), "| " + reserve, hMid, FS(0.028f), new Color(HT.hot.r, HT.hot.g, HT.hot.b, 0.9f), TextAnchor.MiddleLeft);
        }
        // what he just picked up: the box is gone by then, so this line is the only thing that says what it
        // was. The weapon's own name and the amount, no sentence, so it reads in either language.
        if (pickupT > 0f)
            Txt(new Rect(W * 0.40f, H * 0.792f, W * 0.55f, H * 0.034f), pickupMsg, hSmall, FS(0.024f),
                HudPalette.Alpha(HudPalette.Pickup, Mathf.Clamp01(pickupT)), TextAnchor.MiddleRight);
        // health meter on the ammo's left, its number in the label above the bar
        float hbw = W * 0.115f, hbh = H * 0.013f, hbx = W * 0.615f;
        Txt(new Rect(hbx, H * 0.862f, hbw, H * 0.026f), Loc.F("hud.health", Mathf.CeilToInt(health)), hSmall, FS(0.018f), HudPalette.Alpha(HudPalette.Ink, 0.6f), TextAnchor.MiddleLeft);
        RBox(new Rect(hbx, H * 0.892f, hbw, hbh), new Color(0, 0, 0, 0.55f), HT.round ? hbh / 2 : 0f);
        HFrame(new Rect(hbx - 2, H * 0.892f - 2, hbw + 4, hbh + 4), 0f);
        RBox(new Rect(hbx, H * 0.892f, Mathf.Max(hbh, hbw * Mathf.Clamp01(health / 100f)), hbh), health > 35 ? HT.accent : HudPalette.Bad, HT.round ? hbh / 2 : 0f);
        Icon(new Rect(W * 0.520f, H * 0.882f, H * 0.030f, H * 0.030f), "grenade", grenCount > 0 ? HudPalette.Ink : HudPalette.Alpha(HudPalette.Ink, 0.25f));
        Txt(new Rect(W * 0.556f, H * 0.877f, W * 0.07f, H * 0.036f), "x" + grenCount, hSmall, FS(0.024f), grenCount > 0 ? HudPalette.Ink : HudPalette.Alpha(HudPalette.Ink, 0.35f), TextAnchor.MiddleLeft);

        // squad score
        int a0 = Alive(TeamPlayer), a1 = Alive(TeamRival);
        float tw = W * 0.40f, tx0 = W * 0.5f - tw * 0.5f, ty0 = H * 0.030f, th0 = H * 0.075f, hgap = W * 0.004f;
        HPanel(new Rect(tx0, ty0, tw * 0.5f - hgap, th0), HT.panel, th0 * 0.16f);
        Fill(new Rect(tx0 + 10, ty0 + th0 - Mathf.Max(2f, H * 0.0035f), tw * 0.5f - hgap - 20, Mathf.Max(2f, H * 0.0035f)), HT.hot);
        HPanel(new Rect(tx0 + tw * 0.5f + hgap, ty0, tw * 0.5f - hgap, th0), HT.panel, th0 * 0.16f);
        Txt(new Rect(tx0, ty0, tw * 0.5f - hgap, th0 * 0.62f), Loc.F("hud.metro", teamKills[TeamPlayer]), hBig, FS(0.040f), Color.white, TextAnchor.MiddleCenter);
        Txt(new Rect(tx0, ty0 + th0 * 0.58f, tw * 0.5f - hgap, th0 * 0.40f), a0 + " / " + AllyCount + " ALIVE", hSmall, FS(0.019f), HudPalette.Alpha(HudPalette.Ink, 0.75f), TextAnchor.MiddleCenter);
        Txt(new Rect(tx0 + tw * 0.5f + hgap, ty0, tw * 0.5f - hgap, th0 * 0.62f), Loc.F("hud.street", teamKills[TeamRival]), hBig, FS(0.040f), Color.white, TextAnchor.MiddleCenter);
        Txt(new Rect(tx0 + tw * 0.5f + hgap, ty0 + th0 * 0.58f, tw * 0.5f - hgap, th0 * 0.40f), a1 + " / " + PerTeam + " ALIVE", hSmall, FS(0.019f), HudPalette.Alpha(HudPalette.Ink, 0.75f), TextAnchor.MiddleCenter);

        HFrame(new Rect(tx0, ty0, tw * 0.5f - hgap, th0), th0 * 0.16f); HFrame(new Rect(tx0 + tw * 0.5f + hgap, ty0, tw * 0.5f - hgap, th0), th0 * 0.16f);

        // kill feed, top right and under the pause and map buttons so the text is never behind them
        DrawKillFeed(W, H);

        // stamina, low centre: the left column belongs to the stick and the minimap block
        if (stamina < 0.999f) { float sw = W * 0.13f; Fill(new Rect(W * 0.30f, H * 0.955f, sw, H * 0.008f), HudPalette.Alpha(HudPalette.Ink, 0.15f)); Fill(new Rect(W * 0.30f, H * 0.955f, sw * stamina, H * 0.008f), staminaLock ? HudPalette.Bad : HT.accent); }

        // minimap block, bottom left: the objective, the compass and the map, which is how BF4
        // keeps them, and it leaves the top left free for the match text
        float mmS = H * 0.22f, mmX = W * 0.025f, mmY = H * 0.985f - mmS;
        Txt(new Rect(mmX, mmY - H * 0.112f, mmS * 2.6f, H * 0.026f), Loc.T("hud.objective"), hSmall, FS(0.019f), HT.hot, TextAnchor.MiddleLeft);
        Txt(new Rect(mmX, mmY - H * 0.088f, mmS * 2.6f, H * 0.026f), HudObjectiveLine(), hSmall, FS(0.019f), HudPalette.Alpha(HudPalette.Ink, 0.6f), TextAnchor.MiddleLeft);
        // the district's second number: the building is the thing that can be lost, so it is on the
        // hud next to the wave count rather than hidden in a menu
        if (matchMode == Mode.District)
            Txt(new Rect(mmX, mmY - H * 0.114f, mmS * 2.6f, H * 0.026f), "العمارة " + Mathf.RoundToInt(buildingHp) + "%  |  موجة " + Mathf.Min(objWaves + 1, DistrictWaves) + "/" + DistrictWaves + (decisionTag.Length > 0 ? "  |  " + decisionTag : ""), hSmall, FS(0.019f),
                buildingHp > 40f ? HudPalette.Alpha(HudPalette.Good, 0.7f) : HudPalette.Alpha(HudPalette.Bad, 0.9f), TextAnchor.MiddleLeft);
        CompassThemed(new Rect(mmX, mmY - H * 0.040f, mmS, H * 0.028f));
        DrawMiniMapThemed(new Rect(mmX, mmY, mmS, mmS));

        // temporary ground readout, first fifteen seconds of a match only
        if (DevHud && groundDbgT > 0f && groundDbgN > 0)
        {
            for (int i = 0; i < groundDbgN; i++)
                Txt(new Rect(W * 0.02f, H * 0.20f + i * H * 0.022f, W * 0.6f, H * 0.022f), groundDbg[i], hSmall, FS(0.016f), new Color(1f, 0.95f, 0.4f, 0.85f), TextAnchor.MiddleLeft);
            Txt(new Rect(W * 0.02f, H * 0.20f - H * 0.024f, W * 0.6f, H * 0.022f), "GROUND CHECK (temporary, 15 s)", hSmall, FS(0.016f), new Color(1f, 0.6f, 0.3f, 0.9f), TextAnchor.MiddleLeft);
        }

        // the decision panel: three answers, the fight still running underneath it. It sits above the
        // compass where a thumb is not already resting on a control.
        if (matchMode == Mode.District && decisionOpenT > 0f)
        {
            float pw = Mathf.Min(W * 0.62f, H * 1.10f), ph = H * 0.195f;
            float px = W * 0.5f - pw * 0.5f, py = H * 0.135f;
            Fill(new Rect(px, py, pw, ph), new Color(0.03f, 0.03f, 0.045f, 0.84f));
            Fill(new Rect(px, py, pw, Mathf.Max(2f, H * 0.004f)), CRedHot);
            Txt(new Rect(px, py + ph * 0.055f, pw, ph * 0.26f), decisionTitle, sSmall, FS(0.026f), CInk, TextAnchor.MiddleCenter);
            string[] lbl = { "اهجم", "انسحب", "استنى" };
            float pad = ph * 0.07f, bw2 = (pw - pad * 4f) / 3f, bh2 = ph * 0.34f, by = py + ph * 0.40f;
            for (int i = 0; i < 3; i++)
                if (ParaBtn(new Rect(px + pad + i * (bw2 + pad), by, bw2, bh2), lbl[i], i == 0, false)) ApplyDecision(i);
            Txt(new Rect(px, py + ph * 0.80f, pw, ph * 0.16f), "لو سبتها، تتحسب استنى", hSmall, FS(0.016f), CDim, TextAnchor.MiddleCenter);
        }
        // fps overlay
        if (FpsSettings.showFps)
        {
            int cap = FpsSettings.fpsCap; bool ok = fps1s >= cap * 0.92f;
            // ONE SMALL NUMBER IN THE CORNER, which is what he asked for: the last second's average, nothing
            // else. It sits top right because the minimap owns the bottom left, the ammo the bottom right and
            // the sticks the bottom corners; the long line with the cap and the low percentile stays behind
            // the dev overlay where it is useful to me and noise to him.
            Txt(new Rect(W * 0.780f, H * 0.028f, W * 0.200f, H * 0.032f), Mathf.RoundToInt(fps1s) + " FPS", hSmall, FS(0.024f), ok ? new Color(0.55f, 1f, 0.6f) : new Color(1f, 0.78f, 0.35f), TextAnchor.MiddleRight);
            if (DevHud)
                Txt(new Rect(W * 0.35f, H * 0.950f, W * 0.30f, H * 0.035f), Mathf.RoundToInt(avgFps) + " FPS  |  cap " + cap + "  |  low " + Mathf.RoundToInt(lowFps) + "  |  dc " + DrawCalls, hSmall, FS(0.022f), ok ? new Color(0.5f, 1f, 0.55f) : new Color(1f, 0.75f, 0.3f), TextAnchor.MiddleCenter);
            if (DevHud && holdWarn.Length > 0) Txt(new Rect(W * 0.2f, H * 0.115f, W * 0.6f, H * 0.04f), holdWarn, hSmall, FS(0.024f), new Color(1f, 0.75f, 0.3f), TextAnchor.MiddleCenter);
        }
        if (DevHud) Txt(new Rect(W * 0.012f, H * 0.008f, W * 0.6f, H * 0.03f), Version, hSmall, FS(0.02f), HudPalette.Alpha(HudPalette.Ink, 0.35f), TextAnchor.MiddleLeft);

        DrawTouchControlsThemed();
        PerfOverlay.Sample(Time.unscaledDeltaTime);
        if (PerfOverlay.On) DrawPerf(W, H);
        // the viewmodel block is what a screenshot from the phone is read for, so it goes with the perf box
        // on the same corner tap rather than living on every frame of every build: it covers the left half
        // of the screen, and a build he plays is not a build he is reading diagnostics off
        if (PerfOverlay.On) DrawHandsDiag(W, H);
        if (dead)
        {
            Dim(0.6f);
            Txt(new Rect(0, H * 0.4f, W, H * 0.2f), Loc.T("hud.died"), hBig, FS(0.12f), HudPalette.Danger, TextAnchor.MiddleCenter);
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
            Fill(new Rect(x, r.yMax - r.height * (card ? 0.34f : 0.20f), Mathf.Max(1f, r.width * 0.004f), r.height * (card ? 0.32f : 0.18f)), HudPalette.Alpha(HudPalette.Ink, card ? 0.55f : 0.3f));
            if (card) Txt(new Rect(x - r.width * 0.09f, r.y, r.width * 0.18f, r.height * 0.72f), names[deg / 90], hSmall, FS(0.019f), HudPalette.Alpha(HudPalette.Ink, 0.9f), TextAnchor.MiddleCenter);
        }
        Fill(new Rect(r.x + r.width * 0.5f - Mathf.Max(1f, r.width * 0.003f), r.y, Mathf.Max(2f, r.width * 0.006f), r.height), HT.accent);
    }

}
