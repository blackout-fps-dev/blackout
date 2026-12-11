# Approved BLACKOUT start screen

The Windows/Android scene list starts with `BlackoutTitle.unity` and then `Fps.unity`. Unity's existing editor scene generator creates the two scene bindings, with the title saved additively so the active game scene is not replaced in the editor. A tap anywhere (or Enter/Space) opens `Fps.unity` asynchronously. This one-time entrance skips the duplicate launch clip/title and reaches the existing menu when the game scene finishes booting. The rest of the frontend is unchanged. Editor capture can still open `Fps.unity` directly.

Art: `rooftop.jpg` is a grade and new rain overlay on BLACKOUT's tracked `Assets/Resources/Blackout/loading_art.png`. `wordmark.png` is authored with Noto Sans Display Light, plus an original line and amber diamond. `prompt.png` uses Noto Kufi Arabic Bold. Both fonts are SIL OFL 1.1; notice bundled. No Battlefield asset is shipped.

Before merge, reconcile the two scene-list changes with the current editor generator and use its current FPS scene path. Test a clean editor import, Android cold launch, single tap and rapid repeated taps, safe area on device, no duplicate title/launch clip after tap, and active-scene reload. The local branch base was `ad1e034`; source syntax and patch checks only, not a Unity compile or device run.
