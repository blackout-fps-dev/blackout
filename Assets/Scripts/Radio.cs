using UnityEngine;

// ============================================================ RADIO
// One line, on the screen, for a few seconds: what a squad voice just said. The companion calls
// CONTACT when he first sees a man and MOVE UP when the player has stood still too long, and the
// caption is the only thing that carries either of them when the squad voice is switched off.
//
// This is the same rule the story and cutscene subtitles follow: nothing at all when subtitles are
// off, and the subtitle language setting picks between the English line and the Arabic one, shaped
// with the game's own shaper because the source is plain Arabic letters.
public partial class FpsGame
{
    float radioT;
    string radioText = "";
    static readonly string[] radioEn = { "CONTACT", "COVER ME", "HE GOT AWAY, MOVING UP", "MOVE UP" };
    static readonly string[] radioAr = { "تماس", "غطني", "هرب، بتحرك", "اتحرك" };

    void RadioLine(int kind)
    {
        if (kind < 0 || kind >= radioEn.Length) return;
        if (FpsSettings.subtitles == 0) return;
        bool wantArabic = FpsSettings.subtitleLang == 2 || (FpsSettings.subtitleLang == 0 && Loc.Arabic);
        string s = wantArabic ? radioAr[kind] : radioEn[kind];
        if (string.IsNullOrEmpty(s)) { wantArabic = !wantArabic; s = wantArabic ? radioAr[kind] : radioEn[kind]; }
        if (string.IsNullOrEmpty(s)) return;
        if (wantArabic) s = Loc.ShapeCached(s);
        radioText = s;
        radioT = 3.2f;
        // one line per call, so the log says what the caption said without a screenshot
        Debug.Log("RADIO LINE " + radioEn[kind] + " / " + radioAr[kind] + " shown as " + (wantArabic ? "ar" : "en"));
    }

    void DrawRadio()
    {
        if (radioT <= 0f) return;
        float dt = Time.deltaTime;
        radioT -= dt;
        if (string.IsNullOrEmpty(radioText)) return;
        float W = Screen.width, H = Screen.height;
        // above the story band, so a companion line and a story line can be on the screen together
        var band = new Rect(W * 0.20f, H * 0.665f, W * 0.60f, H * 0.085f);
        Fill(band, new Color(0f, 0f, 0f, 0.38f));
        // the last half second fades, so a line that is about to go does not blink off mid-read
        float a = Mathf.Clamp01(radioT / 0.5f);
        var inner = new Rect(band.x + W * 0.02f, band.y + H * 0.012f, band.width - W * 0.04f, band.height - H * 0.024f);
        Txt(inner, radioText, sSmall, FS(0.026f), new Color(1f, 1f, 1f, 0.95f * a), TextAnchor.MiddleCenter);
    }
}
