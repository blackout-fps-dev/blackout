using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The front end from the approved art, ported onto this tree's own screens: one tab strip across the
// top, a strip of square cards under it, the first card white with dark type and the rest dark glass,
// over the blurred menu backdrop. Every card opens a screen the game already has - the campaign, the
// district match, the map picker, the loadout, the settings and the credits. Nothing here invents a
// mode, a second intro path or a settings section: it is the same calls the drawn menu makes.
public partial class FpsGame
{
    struct Bf4Card
    {
        public string title, sub;
        public Action act;
        public bool art;
    }

    const float Bf4CardW = 342f, Bf4CardH = 512f, Bf4ArtH = 240f;
    const float Bf4StripW = 1536f;   // the cards stop 64 short of the reading edge, as in the approved art
    const int Bf4PlaneW = 1600, Bf4PlaneH = 900;

    Canvas bf4Canvas;
    RectTransform bf4Safe, bf4Plane;
    RawImage bf4Back;
    Text bf4ExitHint;
    Font bf4Font;
    int bf4Tab;
    bool bf4Dirty = true;
    Vector2Int bf4Size;
    Rect bf4Area;
    int bf4VerTaps; float bf4VerTapAt = -99f;
    readonly Dictionary<string, Sprite> bf4Sprites = new Dictionary<string, Sprite>();
    readonly List<Bf4Card> bf4Cards = new List<Bf4Card>();

    // OnGUI skips the drawn menu while this is up, so the two never draw over each other.
    bool Bf4MenuShown { get { return bf4Canvas != null && bf4Canvas.gameObject.activeSelf; } }

    // Called every frame from the game loop.
    void Bf4MenuTick()
    {
        if (state != St.Menu)
        {
            if (bf4Canvas != null && bf4Canvas.gameObject.activeSelf) bf4Canvas.gameObject.SetActive(false);
            return;
        }
        if (bf4Canvas == null) Bf4Build();
        if (!bf4Canvas.gameObject.activeSelf) { bf4Canvas.gameObject.SetActive(true); bf4Dirty = true; }
        var safe = Screen.safeArea;
        if (safe.width < 1f || safe.height < 1f) safe = new Rect(0f, 0f, Screen.width, Screen.height);
        var size = new Vector2Int(Screen.width, Screen.height);
        if (bf4Dirty || size != bf4Size || safe != bf4Area) Bf4Layout();
        // the clip behind every menu is the game's own backdrop; it is drawn from a 320x180 texture,
        // so stretching it here is the blur, the same way the other menus get it
        // the clip if it ever comes back, otherwise the still the design was drawn against
        var frame = MenuBackdrop.Frame != null ? MenuBackdrop.Frame : MenuBackdrop.Still;
        if (bf4Back != null)
        {
            if (frame == null) { if (bf4Back.enabled) bf4Back.enabled = false; }
            else
            {
                if (bf4Back.texture != frame) bf4Back.texture = frame;
                if (!bf4Back.enabled) bf4Back.enabled = true;
            }
        }
        if (bf4ExitHint != null)
        {
            var c = bf4ExitHint.color;
            c.a = Time.unscaledTime - exitAskAt < 3.5f ? 0.85f : 0f;
            bf4ExitHint.color = c;
        }
    }

    void Bf4Build()
    {
        var go = new GameObject("BLACKOUT Front End", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        bf4Canvas = go.GetComponent<Canvas>();
        bf4Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        bf4Canvas.sortingOrder = 30;
        var sc = go.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(Bf4PlaneW, Bf4PlaneH);
        sc.matchWidthOrHeight = 1f;
        if (EventSystem.current == null && FindAnyObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("BLACKOUT UI Input", typeof(EventSystem), typeof(StandaloneInputModule));
            es.transform.SetParent(transform, false);
        }
        bf4Font = Resources.Load<Font>("Fonts/NotoNaskhArabic");
        if (bf4Font == null) bf4Font = Resources.Load<Font>("Fonts/Tajawal-Regular");
        if (bf4Font == null) Debug.LogError("BLACKOUT: no interface font in Resources/Fonts, the front end cannot draw its type");

        var root = (RectTransform)bf4Canvas.transform;
        var back = new GameObject("Backdrop", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        back.transform.SetParent(root, false);
        var brt = back.rectTransform;
        brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = brt.offsetMax = Vector2.zero;
        back.raycastTarget = false;
        // with the clip gone this frame is null, and a RawImage with no texture draws a white quad.
        // The card menu has its own flat backdrop under it, so the quad is simply switched off.
        back.texture = MenuBackdrop.Frame != null ? MenuBackdrop.Frame : MenuBackdrop.Still;
        back.enabled = back.texture != null;
        var wash = new GameObject("Wash", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        wash.transform.SetParent(root, false);
        var wrt = wash.rectTransform;
        wrt.anchorMin = Vector2.zero; wrt.anchorMax = Vector2.one; wrt.offsetMin = wrt.offsetMax = Vector2.zero;
        // over a moving clip a light wash is enough; with no clip it is the whole background, so it
        // goes nearly solid instead of letting the live scene show through the cards
        // the still already carries the design's own halo and bottom shade, so nothing is washed over
        // it; a moving clip would still need the light wash it had
        wash.color = MenuBackdrop.Frame != null ? new Color(0.02f, 0.03f, 0.04f, 0.42f) : new Color(0.02f, 0.03f, 0.04f, 0f);
        wash.raycastTarget = false;
        bf4Back = back;

        bf4Safe = Bf4Rect(root, "Safe area", 0, 0, Bf4PlaneW, Bf4PlaneH);
        bf4Dirty = true;
    }

    void Bf4Layout()
    {
        // A PORTRAIT SCREEN MUST NOT SCALE THIS PLANE BY HEIGHT. 1600x900 matched to the height of a
        // 1080x2400 screen is 2.67x, which makes the plane 4267 wide on a 1080 screen: the wordmark
        // runs off the right edge ("BLACKOU"), the cards read as one horizontal row, and one card fills
        // the whole visible area. Matching the height is right in landscape and wrong in portrait, so
        // the axis is chosen from the screen every time the layout runs.
        var scaler = bf4Canvas != null ? bf4Canvas.GetComponent<CanvasScaler>() : null;
        if (scaler != null) scaler.matchWidthOrHeight = Screen.height > Screen.width ? 0f : 1f;
        var safe = Screen.safeArea;
        if (safe.width < 1f || safe.height < 1f) safe = new Rect(0f, 0f, Screen.width, Screen.height);
        bf4Area = safe;
        Canvas.ForceUpdateCanvases();
        bf4Safe.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
        bf4Safe.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
        bf4Safe.offsetMin = bf4Safe.offsetMax = Vector2.zero;
        Canvas.ForceUpdateCanvases();
        float scale = Mathf.Min(bf4Safe.rect.width / Bf4PlaneW, bf4Safe.rect.height / Bf4PlaneH);
        if (scale <= 0f) scale = 1f;
        for (int i = bf4Safe.childCount - 1; i >= 0; i--)
        {
            // hidden first: Destroy lands at the end of the frame, and a rebuild must not show two planes at once
            var old = bf4Safe.GetChild(i).gameObject;
            old.SetActive(false);
            Destroy(old);
        }
        bf4Plane = Bf4Rect(bf4Safe, "1600 by 900", 0, 0, Bf4PlaneW, Bf4PlaneH);
        bf4Plane.anchorMin = bf4Plane.anchorMax = new Vector2(.5f, .5f);
        bf4Plane.pivot = new Vector2(.5f, .5f);
        bf4Plane.anchoredPosition = Vector2.zero;
        bf4Plane.localScale = Vector3.one * scale;
        bf4Size = new Vector2Int(Screen.width, Screen.height);
        bf4Dirty = false;
        Bf4Fill();
    }

    // ------------------------------------------------------------------ the screen
    void Bf4Fill()
    {
        var plane = bf4Plane;
        Bf4Image(plane, "Top bar", 0, 0, Bf4PlaneW, 96, new Color32(9, 15, 21, 205));
        Bf4Image(plane, "Bar rule", 0, 96, Bf4PlaneW, 1, new Color32(255, 255, 255, 26));

        // the approved mark, letters only: the title screen already carries the rule and the diamond
        var mark = Resources.Load<Texture2D>("Blackout/Menu/wordmark");
        if (mark != null)
        {
            var img = Bf4Image(plane, "Wordmark", 64, 31, 0, 33, Color.white);
            var sprite = Sprite.Create(mark, new Rect(0, 0, mark.width, mark.height), new Vector2(0, .5f), 100f);
            img.sprite = sprite;
            img.preserveAspect = true;
            img.rectTransform.sizeDelta = new Vector2(33f * mark.width / mark.height, 33f);
        }

        string[] tabs = { Loc.T("menu.play"), Loc.T("menu.map"), Loc.T("menu.loadout"), Loc.T("menu.settings"), Loc.T("menu.about") };
        var row = Bf4Rect(plane, "Tabs", 0, 22, Bf4PlaneW - 64, 52);
        row.anchorMin = row.anchorMax = new Vector2(1, 1); row.pivot = new Vector2(1, 1);
        row.anchoredPosition = new Vector2(-64, -22); row.sizeDelta = new Vector2(1240, 52);
        var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.childAlignment = TextAnchor.MiddleRight;
        hl.spacing = 42; hl.childControlWidth = true; hl.childControlHeight = false;
        hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
        for (int k = 0; k < tabs.Length; k++)
        {
            int i = tabs.Length - 1 - k;   // the row lays out left to right, so the first tab goes last
            var cell = new GameObject("Tab " + i, typeof(RectTransform), typeof(Button));
            cell.transform.SetParent(row, false);
            var cr = (RectTransform)cell.transform;
            cr.sizeDelta = new Vector2(120, 52);
            var btn = cell.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => { bf4Tab = i; bf4Dirty = true; PlayUi(); });
            bool sel = i == bf4Tab;
            var label = Bf4Text(cr, tabs[i], 27, 0, 0, 120, 52, TextAnchor.MiddleCenter,
                sel ? new Color32(255, 255, 255, 255) : new Color32(186, 195, 206, 210));
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            var le = cell.AddComponent<LayoutElement>();
            le.preferredWidth = Mathf.Ceil(label.preferredWidth) + 4f;
            le.preferredHeight = 52f;
            if (sel)
            {
                var line = new GameObject("Selected", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                line.transform.SetParent(cr, false);
                var lrt = line.rectTransform;
                lrt.anchorMin = new Vector2(0, 0); lrt.anchorMax = new Vector2(1, 0); lrt.pivot = new Vector2(.5f, 0);
                lrt.anchoredPosition = Vector2.zero; lrt.sizeDelta = new Vector2(0, 3);
                line.color = Color.white; line.raycastTarget = false;
                var lle = line.gameObject.AddComponent<LayoutElement>(); lle.ignoreLayout = true;
            }
        }

        Bf4CardList(bf4Tab);
        int n = bf4Cards.Count;
        var strip = Bf4Rect(plane, "Card strip", 0, 186, Bf4StripW, Bf4CardH);
        var drag = strip.gameObject.AddComponent<Image>();
        drag.raycastTarget = true;
        drag.color = new Color(0f, 0f, 0f, 0f);
        strip.gameObject.AddComponent<RectMask2D>();
        var scroll = strip.gameObject.AddComponent<ScrollRect>();
        var content = Bf4Rect(strip, "Cards", 0, 0, n * Bf4CardW, Bf4CardH);
        content.anchorMin = content.anchorMax = new Vector2(0, 1);
        content.pivot = new Vector2(0, 1);
        content.anchoredPosition = new Vector2(Mathf.Min(0f, Bf4StripW - n * Bf4CardW), 0f);
        scroll.content = content;
        scroll.viewport = strip;
        scroll.horizontal = true; scroll.vertical = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.inertia = true; scroll.decelerationRate = 0.12f; scroll.scrollSensitivity = 40f;
        for (int i = 0; i < n; i++) Bf4CardAt(content, bf4Cards[i], i, n);
        if (n * Bf4CardW > Bf4StripW)
        {
            Canvas.ForceUpdateCanvases();
            scroll.horizontalNormalizedPosition = 1f;   // starts on the first card, at the reading edge
        }

        // foot: the way out on the reading side, the build on the other
        var exit = Bf4Rect(plane, "Exit", Bf4PlaneW - 64 - 150, 816, 150, 40);
        var exitBtn = exit.gameObject.AddComponent<Button>();
        var exitHit = exit.gameObject.AddComponent<Image>();
        exitHit.color = new Color(1f, 1f, 1f, 0.001f);
        exitBtn.targetGraphic = exitHit; exitBtn.transition = Selectable.Transition.None;
        exitBtn.onClick.AddListener(Bf4Exit);
        Bf4Text(exit, Loc.T("menu.exit"), 22, 0, 0, 150, 40, TextAnchor.MiddleRight, new Color32(228, 233, 239, 220));
        bf4ExitHint = Bf4Text(plane, Loc.T("front.exit.confirm"), 18, Bf4PlaneW - 64 - 150 - 300, 816, 290, 40,
            TextAnchor.MiddleRight, new Color32(226, 148, 82, 0));

        // the build string is also the only way to the diagnostic overlay: the drawn menu carried the
        // four taps and it is skipped while this canvas is up, so the same four taps live here
        var ver = Bf4Text(plane, FrontVersion, 17, 64, 816, 420, 40, TextAnchor.MiddleLeft, new Color32(150, 158, 168, 210));
        var verBtn = ver.gameObject.AddComponent<Button>();
        var verHit = ver.gameObject.AddComponent<Image>();
        verHit.color = new Color(1f, 1f, 1f, 0.001f);
        verBtn.targetGraphic = verHit; verBtn.transition = Selectable.Transition.None;
        verBtn.onClick.AddListener(Bf4VersionTap);
    }

    void Bf4CardAt(RectTransform content, Bf4Card card, int i, int n)
    {
        bool sel = i == 0;
        float x = (n - 1 - i) * Bf4CardW;
        var root = Bf4Rect(content, "Card " + i, x, 0, Bf4CardW, Bf4CardH);
        var bg = root.gameObject.AddComponent<Image>();
        bg.color = sel ? new Color32(250, 250, 250, 255) : new Color32(10, 16, 22, 150);
        bg.raycastTarget = true;
        var btn = root.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.94f, 0.95f, 0.97f, 1f);
        colors.pressedColor = new Color(0.80f, 0.82f, 0.86f, 1f);
        colors.selectedColor = Color.white;
        btn.colors = colors;
        int pick = i;
        btn.onClick.AddListener(() => { if (bf4Cards.Count > pick) Bf4Press(bf4Cards[pick]); });

        if (card.art)
        {
            var art = Bf4Art(i);
            if (art != null)
            {
                var band = Bf4Image(root, "Art", 0, 0, Bf4CardW, Bf4ArtH, Color.white);
                band.sprite = art;
                band.color = sel ? Color.white : new Color(0.78f, 0.80f, 0.84f, 1f);
            }
            else Bf4Mark(root, sel);
        }
        else Bf4Mark(root, sel);
        if (sel)
            Bf4Image(root, "Seam", 0, Bf4ArtH - 2, Bf4CardW, 3, new Color32(0, 0, 0, 70));
        Bf4Image(root, "Edge", 0, 0, 1, Bf4CardH, new Color32(255, 255, 255, 34));

        Color ink = sel ? new Color32(10, 13, 18, 255) : new Color32(255, 255, 255, 255);
        Color subInk = sel ? new Color32(54, 58, 66, 255) : new Color32(198, 205, 214, 225);
        var title = Bf4Text(root, card.title, 30, 26, 262, Bf4CardW - 52, 44, TextAnchor.MiddleRight, ink);
        title.horizontalOverflow = HorizontalWrapMode.Overflow;
        if (!string.IsNullOrEmpty(card.sub))
        {
            var sub = Bf4Text(root, card.sub, 20, 26, 310, Bf4CardW - 52, 66, TextAnchor.UpperRight, subInk);
            sub.verticalOverflow = VerticalWrapMode.Truncate;
        }
    }

    void Bf4Press(Bf4Card card)
    {
        if (card.act == null) return;
        PlayUi();
        card.act();
        bf4Dirty = true;
    }

    // ------------------------------------------------------------------ what the tabs hold
    void Bf4CardList(int tab)
    {
        bf4Cards.Clear();
        switch (tab)
        {
            case 0:
                Bf4Add(Loc.T("menu.play"), Loc.T("menu.campaign"), true, PlayCampaign);
                Bf4Add(Loc.T("menu.defense"), Loc.T("menu.quickplay"), true, () => { matchMode = Mode.District; FrontPlay(); });
                Bf4Add(Loc.T("menu.map"), Maps.All[Mathf.Clamp(Level.Index, 0, Maps.All.Length - 1)].name, false, () => SetState(St.MapPick));
                Bf4Add(Loc.T("menu.loadout"), wpns[curW].name, false, () => SetState(St.Loadout));
                Bf4Add(Loc.T("menu.settings"), "", false, () => { settingsFrom = St.Menu; SetState(St.Settings); });
                Bf4Add(Loc.T("menu.about"), Loc.T("credits.title"), false, () => SetState(St.Credits));
                break;
            case 1:
                // the same six as the drawn map screen, in the same story order: one list, so a map
                // added to Maps.Campaign cannot appear on one screen and not the other
                for (int k = 0; k < Maps.CampaignCount; k++)
                {
                    int c = k;
                    var e = Maps.Campaign[c];
                    string sub = CampaignTagline(c);
                    if (!e.ready) sub = Loc.T("map.notready") + "  ·  " + sub;
                    int map = Maps.CampaignAt(c);
                    if (e.ready && map >= 0) Bf4Add(CampaignName(c), sub, false, () => PickMap(map));
                    else Bf4Add(CampaignName(c), sub, false, null);
                }
                break;
            case 2:
                Bf4Add(Loc.T("menu.loadout"), Loc.T("loadout.title"), false, () => SetState(St.Loadout));
                Bf4Add(Loc.T("front.custom"), Loc.T("menu.loadout"), false, () => { CapView(false); SetState(St.Customize); });
                break;
            case 3:
                // one card, one screen: this tree's settings are a single screen with no sections, so
                // there is nothing here to open a section of
                Bf4Add(Loc.T("menu.settings"), Loc.T("settings.title"), false, () => { settingsFrom = St.Menu; SetState(St.Settings); });
                break;
            default:
                Bf4Add(Loc.T("menu.about"), Loc.T("credits.title"), false, () => SetState(St.Credits));
                break;
        }
    }

    void Bf4Add(string title, string sub, bool art, Action act)
    {
        bf4Cards.Add(new Bf4Card { title = title, sub = sub, art = art, act = act });
    }

    // The way out is the drawn menu's own: one tap arms the same clock the drawn menu uses, a second
    // inside three and a half seconds closes the game.
    void Bf4Exit()
    {
        if (Time.unscaledTime - exitAskAt < 3.5f) { StopAllAudio(); Application.Quit(); return; }
        exitAskAt = Time.unscaledTime;
        PlayUi();
    }

    // Four taps on the build string turn the diagnostic overlay on, four turn it off.
    void Bf4VersionTap()
    {
        if (Time.unscaledTime - bf4VerTapAt > 2f) bf4VerTaps = 0;
        bf4VerTapAt = Time.unscaledTime;
        if (++bf4VerTaps < 4) return;
        bf4VerTaps = 0;
        BlackoutProbe.Show = !BlackoutProbe.Show;
        PlayUi();
        Debug.Log("DIAG: overlay " + (BlackoutProbe.Show ? "on" : "off"));
    }

    // ------------------------------------------------------------------ bits
    static RectTransform Bf4Rect(RectTransform parent, string name, float x, float y, float w, float h)
    {
        var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(w, h);
        return r;
    }

    static Image Bf4Image(RectTransform parent, string name, float x, float y, float w, float h, Color color)
    {
        var img = Bf4Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    Text Bf4Text(RectTransform parent, string s, int size, float x, float y, float w, float h, TextAnchor align, Color color)
    {
        var t = Bf4Rect(parent, s, x, y, w, h).gameObject.AddComponent<Text>();
        t.font = bf4Font; t.fontSize = size; t.alignment = align; t.color = color;
        t.supportRichText = false; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.text = s;
        return t;
    }

    // The card band: the approved art put a picture or a glyph there. This tree has no icon set, so a
    // card without art carries the same diamond the title screen signs with, drawn here.
    void Bf4Mark(RectTransform card, bool sel)
    {
        var d = Bf4Image(card, "Mark", 26, 74, 30, 30, sel ? new Color32(198, 112, 44, 255) : new Color32(255, 255, 255, 56));
        var rt = d.rectTransform;
        rt.pivot = new Vector2(.5f, .5f);
        rt.anchoredPosition = new Vector2(26f + 15f, -(74f + 15f));
        rt.localRotation = Quaternion.Euler(0f, 0f, 45f);
    }

    // The only picture asset this tree owns that suits the band: the approved rooftop still from the
    // title screen, cropped two ways so the two cards do not look identical.
    Sprite Bf4Art(int i)
    {
        var tex = Resources.Load<Texture2D>("Blackout/TitleStudy/rooftop");
        if (tex == null) return null;
        string key = "art" + i;
        Sprite s;
        if (bf4Sprites.TryGetValue(key, out s) && s != null) return s;
        int w = Mathf.Min((int)Bf4CardW, tex.width);
        int h = Mathf.Min((int)Bf4ArtH, tex.height);
        int x = Mathf.Clamp((i * 211) % Mathf.Max(1, tex.width - w), 0, tex.width - w);
        int y = Mathf.Clamp(tex.height - h - (i * 90) % Mathf.Max(1, tex.height - h), 0, tex.height - h);
        s = Sprite.Create(tex, new Rect(x, y, w, h), new Vector2(.5f, .5f), 100f);
        bf4Sprites[key] = s;
        return s;
    }
}
