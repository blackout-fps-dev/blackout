# BLACKOUT front end (uGUI)

The menu from the approved render, ported onto this tree. One canvas, sorting order 30, that exists
only while the game is in `St.Menu`; the drawn (IMGUI) menu is skipped while it is up, so the two can
never draw over each other.

- Tab strip on top: العب، اختيار الخريطة، الأسلحة، الإعدادات، عن اللعبة. The live tab is white with a
  rule under it; the rest are grey. Tabs switch the cards under them.
- Card strip under it: square cards, the first one white with dark type, the rest dark glass. It
  scrolls horizontally and starts on the first card, at the reading edge.
- Cards open screens that already exist: العب resumes the campaign (`PlayCampaign`, the same call the
  drawn menu's PLAY row makes), الدفاع عن الحي sets `Mode.District` and starts the match, اختيار
  الخريطة opens the map picker, the map cards pick a map the same way the picker does, الأسلحة opens
  the loadout, تخصيص الجندي opens the soldier screen, الإعدادات opens the settings screen, عن اللعبة
  opens the credits.
- الإعدادات is one card on purpose: this tree's settings screen is one screen with no sections, so
  there is nothing to open a section of.
- The foot has خروج (the drawn menu's own two-tap on `exitAskAt`) and the build string. Four taps on
  the build string still turn the diagnostic overlay on and off, because the drawn menu that carried
  that gesture is skipped while this canvas is up.
- The backdrop is the intro clip the other menus already use (`MenuBackdrop`), stretched from its
  320x180 target, so it carries the same blur.

Type: the game's own `Fonts/NotoNaskhArabic`, because the shaped Arabic goes through `Loc.T`, which
emits the presentation forms. Noto Kufi Arabic (used for the design mock) is missing 144 of them and
would draw empty boxes.

Wordmark: `Blackout/Menu/wordmark.png`, the letters of the approved title wordmark (Noto Sans Display
Light, SIL OFL, notice in `Assets/BlackoutTitle/NOTO-OFL.txt`).

Icons and card art: the approved mock had a glyph per card. This tree has no icon set, so a card
without art carries the same diamond the title screen signs with, drawn in code. The two play cards
use the approved rooftop still (`Blackout/TitleStudy/rooftop`) instead, cropped two ways. Nothing here
loads a path that does not exist in the repo.

Files: `Assets/Scripts/FpsGame.Bf4Menu.cs` (new), `Assets/Scripts/FpsGame.cs` (the tick call and the
draw guard), `Assets/Scripts/MenuBackdrop.cs` (one property), `Assets/Resources/strings.txt` (eight
lines), `Assets/Resources/Blackout/Menu/wordmark.png`, `Packages/manifest.json` (com.unity.ugui,
already added by the title screen commit).

Not verified: no Unity import, no compile, no device run. Before it is trusted on a phone: the canvas
on import, the strip scrolling by touch, the safe area on a notched screen, and that leaving to a
match and coming back rebuilds the canvas cleanly.
