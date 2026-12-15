#!/usr/bin/env python3
"""Writes VOICE_SHEET.md and the per-chapter CSV sheets from the story data.

The voice is recorded from the English line, so that is the column a reader records from; the
Arabic column is the caption that sits under it in the game. Voice keys are the file name under
Assets/Resources/Story/Voice, without the extension.

    python3 tools/voice_sheet.py [outdir]

outdir defaults to the repository root for VOICE_SHEET.md and to /downloads for the CSVs.
"""
import csv
import json
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
STAGES = os.path.join(ROOT, "Assets/Resources/Story/stages.json")
EPILOGUE = os.path.join(ROOT, "Assets/Resources/Cinematics/epilogue.json")

DIRECTION = {
    "RAMI": "flat, tired, low. Short answers. He does not raise his voice and he does not explain himself.",
    "MUZN": "clipped, quick, alert. She is scared and hiding it behind speed. She asks the questions.",
    "ANCHOR": "radio voice: close mic, level, professional, a little warmth. No room, no distance, no shouting.",
    "SARRAF": "older man, dry and exhausted. He speaks in facts, not sentences, and he has stopped being polite.",
    "GARRISON": "older sergeant on a radio: slow, stubborn, tired. He is not impressed by anybody.",
    "MAN": "civilian, thin, frightened, fast. He talks over people and then stops.",
}

# the three endings are their own scenes, keyed A, B and C; the stage number is theirs for the
# voice key so a line records the same way as every mission line
ENDING_STAGE = {"A": 121, "B": 122, "C": 123}
ENDING_ORDER = ["A", "B", "C"]


def rows():
    d = json.load(open(STAGES))
    out = []
    for s in d["stages"]:
        for b in s["beats"]:
            en = (b.get("lineEn") or "").strip()
            if not en:
                continue
            out.append({
                "voiceKey": b["voiceKey"],
                "stage": s["stageId"],
                "beat": b["beatNumber"],
                "speaker": b["speakerId"],
                "text": en,
                "arabic": b.get("lineAr") or "",
                "direction": DIRECTION.get(b["speakerId"], ""),
                "file": "Assets/Resources/Story/Voice/%s.wav" % b["voiceKey"],
            })
    e = json.load(open(EPILOGUE))
    for end in e.get("endings") or []:
        key = end.get("key")
        for i, shot in enumerate(end.get("shots") or []):
            en = (shot.get("lineEn") or "").strip()
            if not en:
                continue
            out.append({
                "voiceKey": shot.get("voKey") or "",
                "stage": ENDING_STAGE.get(key, 0),
                "beat": i + 1,
                "speaker": shot.get("speaker") or "",
                "text": en,
                "arabic": shot.get("line") or "",
                "direction": DIRECTION.get(shot.get("speaker") or "", ""),
                "file": "Assets/Resources/Story/Voice/%s.wav" % (shot.get("voKey") or ""),
            })
    return out


def main():
    outdir = sys.argv[1] if len(sys.argv) > 1 else "/downloads"
    r = rows()
    fields = ["voiceKey", "stage", "beat", "speaker", "text", "arabic", "direction", "file"]
    os.makedirs(outdir, exist_ok=True)
    with open(os.path.join(outdir, "voice_lines.csv"), "w", newline="") as f:
        w = csv.DictWriter(f, fieldnames=fields)
        w.writeheader()
        for row in r:
            w.writerow(row)
    for tag, stages in (("ch1", (11, 12, 13)), ("ch2", (21, 22, 23)), ("ch3", (31, 32, 33)),
                        ("endings", (121, 122, 123))):
        with open(os.path.join(outdir, "voice_lines_%s.csv" % tag), "w", newline="") as f:
            w = csv.DictWriter(f, fieldnames=fields)
            w.writeheader()
            for row in r:
                if row["stage"] in stages:
                    w.writerow(row)

    d = json.load(open(STAGES))
    titles = {s["stageId"]: (s.get("titleEn") or "") for s in d["stages"]}
    by = {}
    for row in r:
        by.setdefault(row["stage"], []).append(row)
    md = ["# Voice sheet", "",
          "Every spoken line in the campaign. The game is spoken in English and captioned in",
          "Egyptian Arabic under it, so the `line` column is what a voice records and the `arabic`",
          "column is the caption the player reads under it.", "",
          "`voiceKey` is the file name under `Assets/Resources/Story/Voice/`, without the extension:",
          "the story director and the cutscene player both load it from there.", "",
          "Six speakers, one voice each. ANCHOR and GARRISON are always on a radio and never in the",
          "room. There are no crowd lines and no lines for anybody outside the six.", "",
          "Stages 121, 122 and 123 are the three endings, keyed A, B and C in `epilogue.json`. The",
          "player hears exactly one of them, at the end, and which one is their own answer at the",
          "gangway.", ""]
    for st in sorted(by):
        label = titles.get(st, "")
        if st in ENDING_STAGE.values():
            k = [x for x, v in ENDING_STAGE.items() if v == st][0]
            label = "ending %s" % k
        md += ["## Stage %d: %s" % (st, label), "",
               "| key | speaker | line | caption (Arabic) | direction |",
               "|---|---|---|---|---|"]
        for row in by[st]:
            md.append("| `%s` | %s | %s | %s | %s |" % (
                row["voiceKey"], row["speaker"], row["text"].replace("|", "/"),
                row["arabic"].replace("|", "/"), row["direction"].split(".")[0]))
        md.append("")
    with open(os.path.join(ROOT, "VOICE_SHEET.md"), "w") as f:
        f.write("\n".join(md) + "\n")
    print("lines: %d, stages: %d" % (len(r), len(by)))


if __name__ == "__main__":
    main()
