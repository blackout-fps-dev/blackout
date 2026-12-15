#!/usr/bin/env python3
"""Builds the campaign's cutscene files from the campaign script.

The words live in Assets/Resources/Story/stages.json and are owned by the story structure. This
script never copies a line into a cutscene: every speaking beat it writes carries the stage id and
the beat number, and CinemaScript reads the line at load. What this script decides is only the
shape: which stage opens a chapter, which stage closes it, how long each beat sits, and that no
camera ever leaves the player's eyes.

  python3 Tools/story_cutscenes/build_chapters.py --out Assets/Resources/Cinematics
  python3 Tools/story_cutscenes/build_chapters.py --out /tmp/draft --path-b

Chapter c (1-based) owns stages c*10 + 1..3:
  stage ..1  the chapter opens on its first beats        -> walk sequence, no camera
  stage ..2  the middle sub-stage's first beat           -> one in-play moment
  stage ..3  the chapter closes on its last beats        -> ending block, his eyes, held last line
"""

import argparse
import json
import os

def key_fields(stage):
    """a stage is keyed by a number (11) or by a name ("م١"); the cutscene carries whichever it is."""
    sid = stage.get("stageId", stage.get("stageKey"))
    if isinstance(sid, int):
        return sid, None
    if isinstance(sid, str) and sid.isdigit():
        return int(sid), None
    return 0, (str(sid) if sid else "")

def beat_shot(bid, name, seconds, stage, beat, note, hold=False):
    return {
        "id": bid, "name": name, "move": "hand", "duration": round(max(0.5, seconds), 2),
        "anchor": None, "anchorTo": None,
        "fovFrom": 0.0, "fovTo": 0.0, "height": 0.0,
        "firstPerson": True, "handheld": 0.008, "shake": [],
        "light": "", "line": "", "lineEn": "", "speaker": "",
        "audioCue": "", "audioDesc": "", "voKey": "", "note": note,
        "slowMoScale": 0.0, "slowMoSeconds": 0.0, "offset": None,
        "posFrom": None, "posTo": None, "lookAt": None, "card": "",
        "stage": stage[0], "stageKey": stage[1], "beat": beat, "holdTail": hold,
    }

def timeline(stage):
    """one shot per beat: the shot lasts until the next beat, the last one until the stage ends."""
    beats = stage.get("beats") or []
    total = float(stage.get("durationSeconds") or 0)
    out = []
    for i, b in enumerate(beats):
        # a beat with no line in either language is a pause, not a line: a cutscene shot with an
        # empty English field is exactly what this must never ship
        if not (b.get("lineEn") or "").strip() and not (b.get("lineAr") or "").strip():
            continue
        at = float(b.get("atSeconds") or 0)
        end = float(beats[i + 1].get("atSeconds")) if i + 1 < len(beats) else max(total, at + 2.5)
        out.append((b, max(0.5, end - at)))
    return out

def chapter_file(chapter, stage_open, stage_mid, stage_close):
    shots = []
    for b, dur in timeline(stage_open):
        shots.append(beat_shot("C%d_W%02d" % (chapter, b["beatNumber"]), "RADIO %d" % b["beatNumber"],
                               dur, key_fields(stage_open), b["beatNumber"],
                               "No camera: the player walks and looks, this only times the radio.",
                               hold=(b is (stage_open.get("beats") or [])[-1])))
    moments = []
    mid_beats = stage_mid.get("beats") or []
    if mid_beats:
        b = mid_beats[0]
        moments.append(beat_shot("CS%d_M1" % chapter, "MOMENT", 3.0, key_fields(stage_mid), b["beatNumber"],
                                 "One beat in play, his own eyes, no camera move.", hold=True))
    ending_shots = []
    close_beats = stage_close.get("beats") or []
    for i, (b, dur) in enumerate(timeline(stage_close)):
        ending_shots.append(beat_shot("C%d_E%02d" % (chapter, b["beatNumber"]), "ENDING %d" % b["beatNumber"],
                                      dur, key_fields(stage_close), b["beatNumber"],
                                      "His eyes where he is standing. The last line is held until the voice ends.",
                                      hold=(i == len(close_beats) - 1)))

    return {
        "id": "chapter_%02d" % chapter,
        "title": stage_open.get("titleEn") or "",
        "scene": "",
        "seenKey": "cs_seen_ch%d" % chapter,
        "skippable": True,
        "skipDelay": 2.0,
        "letterbox": False,
        "music": "",
        "stageId": key_fields(stage_open)[0],
        "stageKey": key_fields(stage_open)[1] or "",
        "beatsThrough": max([b["beatNumber"] for b, _ in timeline(stage_open)] or [0]),
        "tailMaxSeconds": 8.0,
        "walkMode": True,
        "walkSpeed": 1.5,
        "controlReturnSeconds": 2.0,
        "anchors": [],
        "shots": shots,
        "moments": moments,
        "ending": {"title": stage_close.get("titleEn") or "", "question": "",
                   "shots": ending_shots},
        "endings": None,
    }

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--story", default="Assets/Resources/Story/stages.json")
    ap.add_argument("--out", default="Assets/Resources/Cinematics")
    ap.add_argument("--path-b", action="store_true", help="also build chapters 07 and 08")
    args = ap.parse_args()

    with open(args.story, encoding="utf-8") as f:
        data = json.load(f)
    by_id = {s["stageId"]: s for s in data.get("stages", [])}

    chapters = [1, 2, 3, 4, 5, 6] + ([7, 8] if args.path_b else [])
    written = []
    for c in chapters:
        base = c * 10          # chapter one owns 11/12/13, chapter six owns 61/62/63
        need = [base + 1, base + 2, base + 3]
        missing = [s for s in need if s not in by_id]
        if missing:
            print("chapter %d: missing stages %s, skipped" % (c, missing))
            continue
        doc = chapter_file(c, by_id[base + 1], by_id[base + 2], by_id[base + 3])
        path = os.path.join(args.out, "chapter_%02d.json" % c)
        with open(path, "w", encoding="utf-8") as f:
            json.dump(doc, f, ensure_ascii=False, indent=1)
            f.write("\n")
        written.append((path, len(doc["shots"]), len(doc["moments"]), len(doc["ending"]["shots"])))

    for p, s, m, e in written:
        print("%-52s opening %2d  moments %d  ending %2d" % (p, s, m, e))
    print("chapters written: %d" % len(written))

if __name__ == "__main__":
    main()
