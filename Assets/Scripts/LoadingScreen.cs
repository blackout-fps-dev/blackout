using UnityEngine;
using UnityEngine.UI;

// The loading screen after he presses start, in the approved front end's language and with the
// Battlefield 3 campaign screen's indicator: no bar and no percentage anywhere. The word LOADING sits
// at the bottom right with a small cube beside it that fills, and the cube is the only thing on the
// screen that moves - the front end measured that from two real BF3 captures, and in both the
// background is a still.
//
// It is drawn on the same 1600x900 safe plane as the menu, scaled by the smaller of the two fits and
// centred in the safe area, so the two screens cannot drift apart.
//
// The cube is driven by whatever progress the caller has. The boot has thirteen named stages, so it
// fills by real work. When the caller has no figure at all it cycles on its own clock, because a
// screen where nothing moves reads as a hung game - but it never prints a number, so it cannot lie
// about how far along it is.
public class LoadingScreen : MonoBehaviour
{
    const int PlaneW = 1600, PlaneH = 900;
    // the approved menu's amber, kept for consistency rather than BF3's own #DE8629
    static readonly Color Amber = new Color32(0xE2, 0x94, 0x52, 0xFF);
    // the measured BF3 loading blue
    static readonly Color LoadBlue = new Color32(0x95, 0xC4, 0xED, 0xFF);
    static readonly Color BarGrey = new Color32(34, 34, 34, 255);
    const float TopBarH = 96f;      // the approved menu bar's own height, so the two screens match
    const float CubeW = 24f, CubeH = 28f;
    // the indicator sits 125 from the right edge, which is the measured 7.8% of a 1600 wide screen
    const float IndRight = PlaneW - 125f;

    Canvas canvas;
    RectTransform safe, plane;
    Text tipText, modeWordText, modeNameText, rightText;
    RectTransform cubeFill;
    float progress, shownAt;
    Vector2Int lastSize;
    Rect lastSafe;
    // a capture renders at its own size, which is not the window's
    int forcedW, forcedH;

    // modeWord is the small word over the name ("CAMPAIGN", "DISTRICT"), modeName the map, right the
    // build stamp on the bar's right. art may be null: the processed rooftop still is the fallback
    // until the graphics agent's own backgrounds arrive.
    public static LoadingScreen Show(string modeWord, string modeName, string right, string tip, Texture2D art)
    {
        var go = new GameObject("LoadingScreen", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        var ls = go.AddComponent<LoadingScreen>();
        ls.Build(modeWord, modeName, right, tip, art);
        return ls;
    }

    static Font UiFont()
    {
        var f = Resources.Load<Font>("Fonts/NotoNaskhArabic");
        if (f == null) f = Resources.Load<Font>("Fonts/Tajawal-Regular");
        return f;
    }

    void Build(string modeWord, string modeName, string right, string tip, Texture2D art)
    {
        canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;
        safe = (RectTransform)transform;

        // the picture is full bleed and crops from the centre: on a 20:9 phone a 16:9 still has to
        // lose its sides rather than be letterboxed into a band
        var bg = Node(safe, "Key art", Vector2.zero, Vector2.zero).gameObject.AddComponent<RawImage>();
        bg.texture = art != null ? art : Resources.Load<Texture2D>("Blackout/TitleStudy/menu_backdrop");
        bg.color = bg.texture == null ? new Color32(10, 16, 22, 255) : Color.white;
        bg.raycastTarget = false;
        Stretch((RectTransform)bg.transform);
        var fit = bg.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectRatio = 16f / 9f;
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;

        plane = Node(safe, "Safe design plane", new Vector2(PlaneW, PlaneH), Vector2.zero);

        // ---- top bar: the mode and the map on the left, the build stamp on the right, at the menu
        // bar's own height
        Img(plane, "Top bar", 0, 0, PlaneW, TopBarH, BarGrey);
        Img(plane, "Bar line", 0, TopBarH, PlaneW, 1, new Color(1f, 1f, 1f, 0.16f));
        modeWordText = Txt(plane, modeWord, 26, 64, 14, 700, new Color(1f, 1f, 1f, 0.92f));
        modeNameText = Txt(plane, modeName, 32, 64, 46, 900, Color.white);
        var stampBox = TopLeft(plane, "Build stamp", PlaneW - 664, 30, 600, 40);
        rightText = stampBox.gameObject.AddComponent<Text>();
        Style(rightText, right, 26, FontStyle.Normal, TextAnchor.UpperRight, Amber);

        // ---- the tip, bottom left, above the loading line rather than on the same row: on a phone at
        // the same height the two collide
        var tipBox = TopLeft(plane, "Tip", 64, PlaneH - 184, 900, 32);
        tipText = tipBox.gameObject.AddComponent<Text>();
        Style(tipText, tip, 22, FontStyle.Normal, TextAnchor.UpperLeft, new Color(1f, 1f, 1f, 0.86f));

        // ---- the indicator, bottom right: the word, and the cube that fills beside it
        var wordBox = TopLeft(plane, "LOADING", IndRight - 240, PlaneH - 96, 240, 34);
        var word = wordBox.gameObject.AddComponent<Text>();
        Style(word, "LOADING", 28, FontStyle.Bold, TextAnchor.UpperRight, LoadBlue);
        var glow = word.gameObject.AddComponent<Shadow>();
        glow.effectColor = new Color(LoadBlue.r, LoadBlue.g, LoadBlue.b, 0.55f);
        glow.effectDistance = new Vector2(1.2f, -1.2f);

        var box = Img(plane, "Cube", IndRight - 240 - CubeW - 12, PlaneH - 92, CubeW, CubeH, new Color(1f, 1f, 1f, 0.30f));
        var inner = Img(box.rectTransform, "Cube fill", 2, 2, CubeW - 4, CubeH - 4, LoadBlue);
        cubeFill = inner.rectTransform;
        cubeFill.anchorMin = new Vector2(0f, 0f);
        cubeFill.anchorMax = new Vector2(1f, 0f);
        cubeFill.pivot = new Vector2(0.5f, 0f);
        cubeFill.offsetMin = new Vector2(2f, 2f);
        cubeFill.offsetMax = new Vector2(-2f, 2f);
        cubeFill.sizeDelta = new Vector2(cubeFill.sizeDelta.x, 0f);

        shownAt = Time.unscaledTime;
        Fit();
    }

    // 0..1 when the caller has a real figure. It fills the cube and is never printed, so a wrong
    // figure would show as a cube filling at the wrong speed, not as a number that lies.
    public void SetProgress(float p) { progress = Mathf.Clamp01(p); }

    public void SetTip(string s) { if (tipText != null) tipText.text = s; }

    // The words can change after the screen is up: the boot builds it before the settings are read, and
    // the language is only known after that.
    public void SetWords(string modeWord, string modeName, string right, string tip)
    {
        if (modeWordText != null) modeWordText.text = modeWord;
        if (modeNameText != null) modeNameText.text = modeName;
        if (rightText != null) rightText.text = right;
        if (tipText != null) tipText.text = tip;
    }

    // A camera render does not see a screen-space overlay canvas, so a frame taken by the capture pass
    // has to have the screen on the camera that renders it.
    public void SetCamera(Camera cam)
    {
        if (canvas == null) return;
        if (cam == null) { canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.worldCamera = null; return; }
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 1f;
    }

    // the capture renders at its own size, not the window's, and has no safe area to respect
    public void FitForCapture(int w, int h) { forcedW = w; forcedH = h; Fit(); }

    public void Hide()
    {
        if (this == null) return;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    void Update()
    {
        if (forcedW <= 0)
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            var safeArea = Screen.safeArea;
            if (size != lastSize || safeArea != lastSafe) Fit();
        }
        if (cubeFill == null) return;
        float p = progress;
        if (p <= 0.001f)
        {
            // no figure from the caller: the cube fills and resets on its own clock
            float cycle = Mathf.Repeat(Time.unscaledTime - shownAt, 1.6f) / 1.6f;
            p = Mathf.Clamp01(cycle * 1.25f);
        }
        cubeFill.sizeDelta = new Vector2(cubeFill.sizeDelta.x, (CubeH - 4f) * p);
    }

    void Fit()
    {
        float sw = forcedW > 0 ? forcedW : Screen.width;
        float sh = forcedH > 0 ? forcedH : Screen.height;
        if (sw <= 0f || sh <= 0f) return;
        Rect sa;
        if (forcedW > 0) sa = new Rect(0f, 0f, sw, sh);
        else
        {
            var a = Screen.safeArea;
            sa = a.width > 0f && a.height > 0f ? a : new Rect(0f, 0f, sw, sh);
        }
        lastSize = new Vector2Int((int)sw, (int)sh);
        lastSafe = sa;
        safe.anchorMin = new Vector2(sa.xMin / sw, sa.yMin / sh);
        safe.anchorMax = new Vector2(sa.xMax / sw, sa.yMax / sh);
        safe.offsetMin = safe.offsetMax = Vector2.zero;
        float zoom = Mathf.Min(sa.width / PlaneW, sa.height / PlaneH);
        if (zoom <= 0f) zoom = 1f;
        plane.localScale = Vector3.one * zoom;
        plane.anchoredPosition = Vector2.zero;
    }

    // ------------------------------------------------------------------ small builders
    static void Style(Text t, string s, int size, FontStyle style, TextAnchor align, Color color)
    {
        t.font = UiFont();
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = align;
        t.color = color;
        t.supportRichText = false;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.text = s;
    }

    static RectTransform Node(RectTransform parent, string name, Vector2 size, Vector2 pos)
    {
        var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = size;
        r.anchoredPosition = pos;
        return r;
    }

    static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    static RectTransform TopLeft(RectTransform parent, string name, float x, float y, float w, float h)
    {
        var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(w, h);
        return r;
    }

    static Image Img(RectTransform parent, string name, float x, float y, float w, float h, Color color)
    {
        var r = TopLeft(parent, name, x, y, w, h);
        var i = r.gameObject.AddComponent<Image>();
        i.color = color;
        i.raycastTarget = false;
        return i;
    }

    static Text Txt(RectTransform parent, string s, int size, float x, float y, int weight, Color color)
    {
        var r = TopLeft(parent, s, x, y, 700, 40);
        var t = r.gameObject.AddComponent<Text>();
        Style(t, s, size, weight >= 700 ? FontStyle.Bold : FontStyle.Normal, TextAnchor.UpperLeft, color);
        return t;
    }
}
