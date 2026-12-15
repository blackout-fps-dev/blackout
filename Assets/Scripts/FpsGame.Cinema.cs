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

        // The campaign is spoken in English and captioned in Egyptian Arabic underneath it: the voice
        // is the English line, so English leads and the Arabic sits under it on the same bar. The
        // setting still overrides both ways: 1 = English only, 2 = Arabic only.
        bool arOnly = FpsSettings.subtitleLang == 2;
        bool enOnly = FpsSettings.subtitleLang == 1;
        if (string.IsNullOrEmpty(en) && !arOnly) { en = ar; ar = ""; }
        if (enOnly) ar = "";
        if (string.IsNullOrEmpty(en) && string.IsNullOrEmpty(ar)) return;

        var band = new Rect(W * 0.06f, H * 0.74f, W * 0.88f, H * 0.18f);
        Fill(band, new Color(0f, 0f, 0f, 0.42f));
        var inner = new Rect(band.x + W * 0.02f, band.y + H * 0.012f, band.width - W * 0.04f, band.height - H * 0.024f);
        float y = inner.y;
        if (!string.IsNullOrEmpty(en))
        {
            Txt(new Rect(inner.x, y, inner.width, H * 0.05f), en, sSmall, FS(0.030f),
                new Color(1f, 1f, 1f, 0.95f), TextAnchor.UpperLeft);
            y += H * 0.048f;
        }
        // the JSON carries plain Arabic letters: without the game's own shaper they come out
        // disconnected and in the wrong order, which is how Arabic subtitles usually break
        if (!string.IsNullOrEmpty(ar))
            Txt(new Rect(inner.x, y, inner.width, H * 0.05f), Loc.ShapeCached(ar), sSmall, FS(0.027f),
                new Color(1f, 1f, 1f, 0.78f), TextAnchor.UpperRight);
    }
}
