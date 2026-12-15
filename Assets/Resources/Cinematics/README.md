# Cutscenes

Every file here is data. `CutscenePlayer` moves the game camera along a shot list, or `WalkDirector`
plays a sequence with no camera at all; nothing here is a video and nothing is loaded from outside the
build.

## The rule that matters

**No line is written in these files.** A speaking shot names a stage and a beat in
`Assets/Resources/Story/stages.json`, and `CinemaScript` reads two things from that beat:

- `lineEn` — what is recorded and spoken (English),
- `lineAr` — the caption under it (Egyptian Arabic).

So a shot cannot be Arabic-only, cannot be English-only, and cannot drift from the campaign: the story
data is the single copy of every word. The old files that carried their own Arabic text and a cast from
a different story are gone.

## What is here

| File | What it is |
|---|---|
| `chapter_01` … `chapter_06` | the six chapters: an opening walk sequence, one in-play moment, and the chapter's own ending |
| `frame_anchor.json` | the frame: a truck cab stopped at night, one radio, ANCHOR on it |
| `walk_ch1_entry.json` | chapter one's cold open as a walk sequence: radio over the run, no camera |
| `epilogue.json` | the three endings, A, B and C, chosen by the player in the last scene |
| `vo_manifest.json` | every line with both languages and its voice key. The game does not read it; it is the recording manifest |

Chapters are generated from the story data, never hand-edited:

```
python3 Tools/story_cutscenes/build_chapters.py --out Assets/Resources/Cinematics
```

A beat with no text in either language is a pause, and the builder skips it: a shot with an empty
English field is the one thing this folder must never contain.
