# Cutscenes — the package, and what is on this branch

`CutscenePlayer` moves the game camera along a list of shots in a JSON file in this folder. No video
files, no second camera, no scene edits: the map that is already loaded is the set.

## On this branch

| File | What it is |
|---|---|
| `frame_anchor.json` | **the frame scene**: a truck cab stopped at night, a ceiling lamp, one radio, ANCHOR on it. The camera never leaves the cab. 24 s, five fixed cameras. |

The two cutscenes for the previous premise (the briefing tape and the Ostrovik train) were deleted
with it. The code they exercised is untouched and is what the frame is built on.

## Words are not in the cutscene file

A speaking shot names a `stage` and a `beat` in `Resources/Story/stages.json`, and `CinemaScript`
reads the line, the speaker and the voice key from there:

```json
"stage": 11, "beat": 3
```

The campaign script stays the only copy. If the beat is missing the shot plays silent and logs one
warning; nothing breaks. In `frame_anchor.json` every speaking shot carries `speaker: "ANCHOR"` and
its `stage`/`beat` are still 0: fill them when the frame's dialogue lands, and nothing else changes.

## What the package gained for this work

- **Anchor-free framing.** `posFrom`, `posTo`, `lookAt` — metres, in the cutscene's own local frame
  (a `~CinemaOrigin` empty in the map, or the world origin when there is none). Anchors still win
  when they exist, so nothing older changed. This is what lets a cutscene play before its map is
  built, and it is how the cab can sit on any map that can park a truck.
- **Title card.** `card` on a shot holds one centred line over it.
- **Restart.** `CutscenePlayer.Restart()` replays the current cutscene from its first shot.
- **Skip obeys the data.** `skippable` and `skipDelay` are enforced, not just used for the hint.
- **Cues** for the frame in `CinemaHooks`: `AMB_ROOM_TONE`, `SFX_RADIO_STATIC` (already there) and
  the ANCHOR voice key that the beat carries.

## The tail: the scene ends on the audio

A shot can carry `holdTail: true`, and the cutscene a `tailMaxSeconds`. When the last shot's own time
runs out the camera holds that frame and the cutscene waits: the game calls
`CutscenePlayer.NotifyLineFinished()` when the line playing over it ends, and only then does the
cutscene close. The cap is a safety net for a voice that never reports back, not the length of the
scene. That is how a 30 s camera plan sits under a 40 s stage without cutting a line:
`frame_anchor.json` is 30 s of camera and up to 10 s of held frame, bound to stage 101.

## Capture

Every shot in the frame is a fixed camera inside the cab (`handheld` 0.006, the engine idling), timing
runs off unscaled time, and nothing depends on physics, input or frame rate: a capture pass that steps
at a fixed dt gets the same frames every run.

## The cold open

Recommendation on record: chapter one does not get a cutscene. The direction is that he is already
running, with nothing explained; a cutscene would either explain something or delay the run. The match
starts in the run, and the first thing that plays is ANCHOR on the radio inside play.
