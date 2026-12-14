using UnityEngine;
using Blackout.Cinematics;

// ============================================================ CINEMATICS
// The cutscene package plays by moving the game camera along the shots in its JSON. This file
// draws what the cutscene needs on screen: the letterbox bars, the skip hint, and the line it is
// saying in the game's own subtitle bar, in the language the player picked.
// Nothing here runs unless a cutscene is playing.
public partial class FpsGame
{
    void DrawCineSub()
    {
        float W = Screen.width, H = Screen.height;

        // the bars are drawn with the game's own UI: the package must not pull a canvas in
        if (CutscenePlayer.Letterbox)
        {
            float bar = H * 0.11f;
            // to the edge of the screen: a bar that stops at the safe area leaves a lit strip of the
            // shot above and below it on a phone with a notch
            var full = ScreenRect();
            Fill(new Rect(full.x, full.y, full.width, bar), Color.black);
            Fill(new Rect(full.x, full.yMax - bar, full.width, bar), Color.black);
        }

        if (CutscenePlayer.CanSkip)
        {
            var btn = new Rect(W - W * 0.24f, H * 0.90f, W * 0.20f, H * 0.06f);
            if (ParaBtn(btn, Loc.T("intro.skip"), false, false)) CutscenePlayer.Skip();
        }
        else if (WalkDirector.CanSkip)
        {
            // a walk sequence has no letterbox and no camera, but it can still be skipped
            var btn = new Rect(W - W * 0.24f, H * 0.90f, W * 0.20f, H * 0.06f);
            if (ParaBtn(btn, Loc.T("intro.skip"), false, false)) WalkDirector.Skip();
        }

        // the mission card a shot holds: one line, centred, no band behind it
        string card = CutscenePlayer.Card;
        if (!string.IsNullOrEmpty(card))
        {
            Txt(new Rect(0f, H * 0.44f, W, H * 0.12f), card, sSmall, FS(0.028f),
                new Color(1f, 1f, 1f, 0.96f), TextAnchor.MiddleCenter);
        }

        if (FpsSettings.subtitles == 0) return;
        string ar = CinemaHooks.Ar, en = CinemaHooks.En;
        if (string.IsNullOrEmpty(ar) && string.IsNullOrEmpty(en)) return;

        // 0 = same as the game, 1 = English, 2 = Arabic
        bool wantArabic = FpsSettings.subtitleLang == 2 || (FpsSettings.subtitleLang == 0 && Loc.Arabic);
        string s = wantArabic ? ar : en;
        if (string.IsNullOrEmpty(s)) { s = wantArabic ? en : ar; wantArabic = false; }
        if (string.IsNullOrEmpty(s)) return;
        // the JSON carries plain Arabic letters: without the game's own shaper they come out
        // disconnected and in the wrong order, which is how Arabic subtitles usually break
        if (wantArabic) s = Loc.ShapeCached(s);

        var band = new Rect(W * 0.06f, H * 0.78f, W * 0.88f, H * 0.14f);
        Fill(band, new Color(0f, 0f, 0f, 0.42f));
        var inner = new Rect(band.x + W * 0.02f, band.y + H * 0.015f, band.width - W * 0.04f, band.height - H * 0.03f);
        Txt(inner, s, sSmall, FS(0.030f), new Color(1f, 1f, 1f, 0.95f), wantArabic ? TextAnchor.UpperRight : TextAnchor.UpperLeft);
    }
}
