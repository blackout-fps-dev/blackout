using UnityEngine;

// The character screen: the player picks a person, not a body.
//
// It lives in its own file so it can land on a moving branch without touching the soldier editor it
// replaces: the state machine calls DrawCharsel() where it used to call DrawCustomize(), and nothing
// else in the front end changes. The old editor is left in place, unused, so this patch cannot
// conflict with it.
public partial class FpsGame
{
    // One row per character. A character is a fixed look and nothing else: no speed, no health, no
    // weapon. A character whose model does not exist yet carries ready = false and gets no card at
    // all, so the grid only ever shows people the build can draw.
    //
    // model is the index Human.Create takes: 0 is the geared soldier, 1 is the superhero body, 2 is
    // Karim's own mesh. When a real character model lands, that row changes to its new index and ready
    // becomes true.
    struct CharDef { public string id, name, role; public int model, color, gear, helmet; public bool ready; }

    static readonly CharDef[] Chars = {
        new CharDef { id = "karim",  name = "كريم",   role = "المفتش",           model = 2, color = 0, gear = 0, helmet = 1, ready = true  },
        new CharDef { id = "salma",  name = "سلمى",   role = "شريكة في التحقيق", model = 1, color = 1, gear = 0, helmet = 0, ready = true  },
        new CharDef { id = "adam",   name = "آدم",    role = "أخو كريم، غايب",   model = 0, color = 4, gear = 0, helmet = 1, ready = true  },
        new CharDef { id = "ghorab", name = "الغراب", role = "الخصم",            model = 1, color = 5, gear = 0, helmet = 0, ready = false },
        new CharDef { id = "abusaleem", name = "أبو سليم", role = "تخين وأصلع",     model = 0, color = 3, gear = 0, helmet = 0, ready = false },
    };

    static int charSel = -1;

    // The choice is kept by id, not by index, so a roster edit cannot silently move the player onto
    // somebody else. An id that no longer exists falls back to the first character that is ready.
    static void LoadChar()
    {
        if (charSel >= 0) return;
        LoadLook();
        string id = PlayerPrefs.GetString("bl_char", "");
        charSel = -1;
        for (int i = 0; i < Chars.Length; i++) if (Chars[i].ready && Chars[i].id == id) { charSel = i; break; }
        if (charSel < 0) for (int i = 0; i < Chars.Length; i++) if (Chars[i].ready) { charSel = i; break; }
        if (charSel < 0) charSel = 0;
        ApplyChar(charSel);
    }

    static void ApplyChar(int i)
    {
        LoadLook();
        var c = Chars[Mathf.Clamp(i, 0, Chars.Length - 1)];
        lookModel = c.model; lookColor = c.color; lookGear = c.gear; lookHelmet = c.helmet;
    }

    // Back drops the preview: nothing is written until the one action, so leaving must not leave a
    // character behind in memory for the next match to read.
    static void DiscardChar()
    {
        charSel = -1;
        lookLoaded = false;
        LoadLook();
    }

    static void SaveChar()
    {
        PlayerPrefs.SetString("bl_char", Chars[Mathf.Clamp(charSel, 0, Chars.Length - 1)].id);
        SaveLook();
    }

    void DrawCharsel()
    {
        float W = Screen.width, H = Screen.height;
        LoadChar();
        CrimsonBack(0.88f);
        var e = Event.current;
        if (UiBtn(new Rect(W * 0.03f, H * 0.04f, H * 0.11f, H * 0.11f), "", "back", false)) { DiscardChar(); SetState(St.Menu); return; }
        Txt(new Rect(0, H * 0.035f, W, H * 0.09f), Loc.T("front.chars"), sBig, FS(0.050f), CInk, TextAnchor.MiddleCenter);
        Divider(W * 0.5f, H * 0.145f, W * 0.026f, Mathf.Max(2f, H * 0.005f), CRedHot);

        if (pvRoot == null || pvSig != LookSig()) RebuildPreview();

        // the stage: the chosen character stands on the right, because the interface reads right to left
        float ph = H * 0.650f, pw = ph * 0.772f;
        var pr = new Rect(W * 0.975f - pw, H * 0.150f, pw, ph);
        RBox(new Rect(pr.x - 3f, pr.y - 3f, pr.width + 6f, pr.height + 6f), new Color(CRedHot.r, CRedHot.g, CRedHot.b, 0.55f), 4);
        if (pvRT != null) GUI.DrawTexture(pr, pvRT, ScaleMode.ScaleToFit, false);
        else Fill(pr, new Color(0.07f, 0.07f, 0.08f));
        // the name plate under the stage, then the line that says the stage can be turned
        var cur = Chars[Mathf.Clamp(charSel, 0, Chars.Length - 1)];
        Txt(new Rect(pr.x, pr.yMax + H * 0.014f, pr.width, H * 0.050f), cur.name, sBig, FS(0.040f), CInk, TextAnchor.MiddleCenter);
        Txt(new Rect(pr.x, pr.yMax + H * 0.064f, pr.width, H * 0.030f), cur.role, sSmall, FS(0.022f), CDim, TextAnchor.MiddleCenter);
        Txt(new Rect(pr.x, H * 0.940f, pr.width, H * 0.028f), Loc.T("front.drag"), sSmall, FS(0.018f),
            new Color(1f, 1f, 1f, 0.50f), TextAnchor.MiddleCenter);
        // drag across the stage turns him
        if (e.type == EventType.MouseDown && pr.Contains(ToUi(e.mousePosition))) activeSlider = 74;
        if (activeSlider == 74 && (e.type == EventType.MouseDrag || e.type == EventType.MouseDown))
            pvYawTo += e.delta.x * 0.7f;
        if (e.type == EventType.MouseUp && activeSlider == 74) activeSlider = 0;

        // ---------------------------------------------------------------- the cards
        // The grid follows the roster instead of being a fixed 2x2: up to three characters stand in one
        // column in the middle of the free space, four make a 2x2, and five or more go three across so a
        // card keeps a card's shape instead of stretching into a wide strip. rows is counted from the
        // real number of cards, which is what stops a fifth card from being drawn below the band and
        // over the SELECT button - the old fixed two rows would have put it there.
        int ready = 0;
        for (int i = 0; i < Chars.Length; i++) if (Chars[i].ready) ready++;
        int cols = ready >= 5 ? 3 : ready >= 4 ? 2 : 1;
        int rows = Mathf.Max(1, (ready + cols - 1) / cols);

        float gx = W * 0.035f, gw = W * 0.650f;
        float bandTop = H * 0.185f, bandH = H * 0.630f;
        float hgap = W * 0.011f, vgap = H * 0.028f;
        float chh = Mathf.Min(H * 0.340f, (bandH - (rows - 1) * vgap) / rows);
        // one column keeps a portrait card in the middle; two or three share the band evenly, so a third
        // column is the same width as the other two rather than a different shape on the same screen
        float cw = cols == 1 ? Mathf.Min(gw * 0.52f, chh * 2.36f) : (gw - (cols - 1) * hgap) / cols;
        float blockH = rows * chh + (rows - 1) * vgap;
        float y0 = bandTop + (bandH - blockH) * 0.5f;
        float xRight = gx + gw - cw;            // the first card sits on the right
        float xMid = gx + (gw - cw) * 0.5f;

        int slot = 0;
        for (int i = 0; i < Chars.Length; i++)
        {
            if (!Chars[i].ready) continue;
            int col = slot % cols, row = slot / cols;
            slot++;
            // A row that is not full keeps starting from the right, the side this language reads from.
            // Centring it was tried and pushed the last row into the stage: the stage owns the right
            // edge of the screen, so the free cell belongs at the far end of the row, not split.
            var cr = new Rect(cols == 1 ? xMid : xRight - col * (cw + hgap), y0 + row * (chh + vgap), cw, chh);
            bool sel = i == charSel;
            if (sel) RBox(new Rect(cr.x - 4f, cr.y - 4f, cr.width + 8f, cr.height + 8f), CRedHot, 10);
            RBox(cr, new Color(0.066f, 0.066f, 0.086f), 8);
            // the plate: the character's own colour behind a figure, then the name and the role below it
            // the text band never drops below a readable height, however short the row is
            float tb = Mathf.Max(chh * 0.30f, H * 0.070f), th = chh - tb;
            var tint = Color.Lerp(LookColors[Mathf.Clamp(Chars[i].color, 0, LookColors.Length - 1)], new Color(0.05f, 0.05f, 0.06f), sel ? 0.30f : 0.55f);
            RBox(new Rect(cr.x + 2f, cr.y + 2f, cr.width - 4f, th), tint, 8);
            float ih = th * 0.50f;
            MenuIcon(new Rect(cr.center.x - ih * 0.5f, cr.y + th * 0.5f - ih * 0.5f, ih, ih), "person",
                new Color(1f, 1f, 1f, sel ? 0.42f : 0.26f));
            Txt(new Rect(cr.x, cr.y + th, cr.width, tb * 0.52f), Chars[i].name, sMid, FS(chh / H * 0.095f),
                sel ? CInk : new Color(1f, 1f, 1f, 0.60f), TextAnchor.MiddleCenter);
            Txt(new Rect(cr.x, cr.y + th + tb * 0.50f, cr.width, tb * 0.44f), Chars[i].role, sSmall, FS(chh / H * 0.060f),
                new Color(1f, 1f, 1f, sel ? 0.55f : 0.34f), TextAnchor.MiddleCenter);
            if (cr.Contains(ToUi(e.mousePosition)) && e.type == EventType.MouseDown)
            {
                if (!sel) { charSel = i; ApplyChar(i); PlayUi(); }
                e.Use();
            }
        }

        // one action: keep this character and go
        if (ParaBtn(new Rect(W * 0.035f, H * 0.845f, W * 0.217f, H * 0.104f), Loc.T("front.pick"), true, false))
        { SaveChar(); LookDone(); PlayUi(); SetState(St.Menu); }
    }
}
