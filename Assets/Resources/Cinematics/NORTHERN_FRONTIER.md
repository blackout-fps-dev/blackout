# THE NORTHERN FRONTIER — cutscenes

Two cutscenes live on this branch, both plain JSON in this folder, both played by
`CutscenePlayer` on the map that is already loaded. No video files, no extra camera.

| File | What it is | Length |
|---|---|---|
| `nf_frame_tape_01.json` | the briefing tape that opens chapter one: the machine, the room, the radio traffic of that night | 25 s |
| `nf_m1_open.json` | the chapter opening: Ostervik, the elevated line, the jump onto the last car | 30 s |

Both are English with Arabic subtitles. The words are **not** in these files: each speaking
shot names a `stage` and a `beat` in `Resources/Story/stages.json`, and `CinemaScript` reads the
line, the speaker and the voice key from there. The campaign script stays the only copy.

```json
"stage": 11, "beat": 3
```

Change the id in one place and the cutscene follows the script. If that beat is missing, the shot
plays silent and one warning is logged; nothing breaks.

## What was added to the package

- **Anchor-free framing.** A shot can carry `posFrom`, `posTo` and `lookAt`, in metres, in the
  cutscene's own frame: the position of a `~CinemaOrigin` empty in the map, or the world origin when
  the map has none. Anchors still win when they exist, so the old chapters are untouched. This is
  what lets a cutscene be blocked out before its map is built, and it is why these two play today.
- **Title card.** `card` on a shot holds one centred line over it (the mission card).
- **Restart.** `CutscenePlayer.Restart()` replays the cutscene that is playing from its first shot.
- **Skip obeys the data.** `skippable` and `skipDelay` are now enforced, not just used for the hint:
  a tap before the delay does nothing, and an unskippable cutscene cannot be skipped.
- **The script binding.** `CinemaScript.cs` reads `Resources/Story/stages.json` with its own small
  mirror of the shape, so this branch compiles and plays without the story director, and keeps
  working next to it after the merge.
- **Cues** for the new material in `CinemaHooks`: `AMB_SEA`, `AMB_ROOM_TONE`, `SFX_TAPE_CLICK`,
  `SFX_TAPE_HISS`, `SFX_BOLT_PULL`, `SFX_BOAT_ENGINE`, `SFX_GUNSHOT_CRACK`, `MUS_NF_OPEN`,
  `MUS_NF_TENSE`. Two of them stand in for recordings the project does not have yet (a diesel
  engine, a tape hiss); they are marked in the file and log as standing in.

## The set each cutscene expects

A map that wants these plays needs two things, both cheap:

1. a `~CinemaOrigin` empty where the cutscene's local zero is, and
2. the moving parts it names, in the same local frame: the train on the elevated line, the tape
   machine on the table. The shots are timed to the train running north at 12 m/s with its front at
   z = +200 m at cutscene time zero, and to a tunnel mouth at z = -250 m. Those numbers are in
   `nf_m1_open.json` as the camera path; the map has to match them, not the other way round.

`nf_frame_tape_01.json` needs no motion at all: every shot is a fixed camera on a room.

## Capture

Every shot is a fixed camera with deterministic timing (`posFrom == posTo`, `handheld` at 0.002-0.004,
no shake), and the whole thing runs off `Time.unscaledDeltaTime`, so a capture pass can step it at a
fixed dt and get the same frames every run. Nothing in it depends on physics, input or frame rate.

## Open

- **Arabic subtitles**: `lineAr` is empty for every beat in `stages.json` today, so the band falls
  back to English (the game already does this). Fill `lineAr` and the Arabic appears with no code change.
- **The tape's own words**: the frame's dialogue is being written on `story/main`. The tape currently
  reads stage 11 (the radio traffic of that night, which is what the frame asks about). When the
  frame stage lands, change `stageId` and the five `stage`/`beat` pairs in the tape JSON.
- **Voice**: every speaking shot carries a `voKey`; no recording exists yet.
