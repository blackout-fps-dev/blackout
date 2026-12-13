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

## Walk sequences: Battlefield style, no camera at all

`WalkDirector` plays a sequence where the camera never leaves the player's eyes. No third person, no
orbit, no shot that turns into a film: the player keeps the look stick, the game walks him along the
path it already has, and the sequence is only a clock for the radio.

`walk_ch1_entry.json` is chapter one's opening on those terms: seven beats of MUZN and RAMI on the
radio over 32 seconds of walking, bound to stage 11 by name, `walkMode: true`, `walkSpeed: 1.6`, and a
two second control ramp at the end so the handover is not a cut. It carries no camera data at all.

What the game reads while a walk sequence runs:

```csharp
if (WalkDirector.Active) { /* keep ticking; let him look */ }
speed    = WalkDirector.SpeedTarget;      // 0 = his own walk
movement = WalkDirector.ControlReturn;    // 0..1, multiplies his input at the end
WalkDirector.LineChanged += (ar, en) => ...;   // the same subtitle bar
WalkDirector.CueFired    += cue => ...;        // the same cue table
WalkDirector.NotifyLineFinished();             // when the voice over the last beat ends
```

Nothing in `WalkDirector` touches a Camera, so it cannot fight the viewmodel work or the player's own
look. The tension has to come from what is in front of him: a door closing, water rising, a man being
dragged out. That is a map and mission job, not a camera job.

## The ending: three beats, one decision

`epilogue.json` holds three closing beats, A, B and C. Each is three shots in his own eyes, no camera
move, the last one held until the voice ends. The words are not in the file: each shot is bound to a
stage and a beat in the campaign script, and they are 0 until the campaign names the ending stages.

`EpilogueChoice` is how one of the three gets played:

```csharp
EpilogueChoice.EnableChooser(true);   // off by default, and it stays off until he decides
EpilogueChoice.Choose(2);             // the player's one answer: 1 = A, 2 = B, 3 = C
EpilogueChoice.PlayChosen();          // plays the beat that belongs to it
```

Three rules in it: the chooser cannot ask anything until it is switched on, the first answer stands so
the ending cannot be re-rolled at the last second, and a build with no answer simply plays nothing.

**The proposal, for him to accept or change:** the decision is made once, in play, on the deck at the
end of the last chapter, as one clear choice the player is asked to make — not a flag assembled out of
things he did hours earlier. The three outcomes are written as closing beats, and nothing about how the
choice is presented ships until he has said how he wants it made.

## Rebuilding the chapters

`Tools/story_cutscenes/build_chapters.py` writes a chapter's cutscene file from the campaign script:
chapter c owns stages c*10+1..3, so the opening is a walk sequence over the first stage's beats, the
in-play moment is the middle stage's first beat, and the ending block is the last stage's beats in his
own eyes with the final line held. It never copies a line — every beat carries its stage and beat
number and the line is read at load. Run it once the campaign's chapter and stage ids are settled:

```
python3 Tools/story_cutscenes/build_chapters.py --out Assets/Resources/Cinematics [--path-b]
```

## Capture

Every shot in the frame is a fixed camera inside the cab (`handheld` 0.006, the engine idling), timing
runs off unscaled time, and nothing depends on physics, input or frame rate: a capture pass that steps
at a fixed dt gets the same frames every run.

## The cold open

Recommendation on record: chapter one does not get a cutscene. The direction is that he is already
running, with nothing explained; a cutscene would either explain something or delay the run. The match
starts in the run, and the first thing that plays is ANCHOR on the radio inside play.
