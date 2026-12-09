using UnityEngine;
using Blackout.Cinematics;

// ============================================================ CINEMATICS
// The cutscene package plays by moving the game camera along the shots in its JSON. This file
// draws the line it is saying in the game's own subtitle bar, in the language the player picked.
// The input lock and the hidden HUD are one check each in FpsGame.cs and FpsGame.Cinema is not
// in that path: nothing here runs unless a cutscene is playing.
public partial class FpsGame
{
    void DrawCineSub()
    {
        if (FpsSettings.subtitles == 0) return;
        string ar = CinemaHooks.Ar, en = CinemaHooks.En;
        if (string.IsNullOrEmpty(ar) && string.IsNullOrEmpty(en)) return;

        // 0 = same as the game, 1 = English, 2 = Arabic
        bool wantArabic = FpsSettings.subtitleLang == 2 || (FpsSettings.subtitleLang == 0 && Loc.Arabic);
        string s = wantArabic ? ar : en;
        if (string.IsNullOrEmpty(s)) s = wantArabic ? en : ar;
        if (string.IsNullOrEmpty(s)) return;

        float W = Screen.width, H = Screen.height;
        var band = new Rect(W * 0.06f, H * 0.78f, W * 0.88f, H * 0.14f);
        Fill(band, new Color(0f, 0f, 0f, 0.42f));
        var inner = new Rect(band.x + W * 0.02f, band.y + H * 0.015f, band.width - W * 0.04f, band.height - H * 0.03f);
        Txt(inner, s, sSmall, FS(0.030f), new Color(1f, 1f, 1f, 0.95f), wantArabic ? TextAnchor.UpperRight : TextAnchor.UpperLeft);
    }
}
