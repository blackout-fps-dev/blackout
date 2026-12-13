#!/usr/bin/env python3
"""Assemble Assets/Resources/Story/stages.json from text that already exists and is already approved.

Two sources only:
  Assets/Scripts/Campaign.cs                     the chapter titles and the three sub-stage objectives
  Assets/Resources/Cinematics/chapter_0N.json    the in-play moment line each sub-stage opens with

No text is written here. A stage whose chapter names no moment gets an empty beat list, which the
director handles (a stage with no beats still runs its objective and its clock).

stageId is chapter * 100 + sub-stage, because م١ exists in all six chapters and the director keys
stages by a single int.
"""
import json, os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
CAMP = os.path.join(ROOT, "Assets/Scripts/Campaign.cs")
CINE = os.path.join(ROOT, "Assets/Resources/Cinematics")
OUT = os.path.join(ROOT, "Assets/Resources/Story/stages.json")

# the director ends a stage when its clock passes durationSeconds; the mission closes it sooner when
# the objective is met. These are timing defaults, not story text: one edit each if he wants them tight.
SEC_EXTRACT, SEC_ASSAULT, SEC_DEFEND, SEC_HOLD_PAD = 300.0, 300.0, 300.0, 90.0


def chapters():
    src = open(CAMP, encoding="utf-8").read()
    # map is an int, or NoMap while a chapter's map is still being built, so it is read as text and
    # only kept for reference: the stage data does not depend on it.
    ch_re = re.compile(
        r'new Chapter \{ id = "(chapter_\d+)", title = "([^"]+)", map = (\w+),\s*stages = new\[\] \{(.*?)\n        \}\},',
        re.S)
    st_re = re.compile(r'S\("([^"]+)", "([^"]+)", Scenario\.(\w+), (\d+)([^)]*)\)')
    out = []
    for m in ch_re.finditer(src):
        stages = []
        for s in st_re.finditer(m.group(4)):
            tail = s.group(5)
            moment = ""
            mm = re.search(r'moment:\s*"([^"]+)"', tail)
            if mm:
                moment = mm.group(1)
            hold = 0.0
            hm = re.search(r'holdSeconds:\s*([0-9.]+)f', tail)
            if hm:
                hold = float(hm.group(1))
            stages.append({"id": s.group(1), "objective": s.group(2), "kind": s.group(3),
                           "weapon": int(s.group(4)), "moment": moment, "hold": hold})
        out.append({"id": m.group(1), "title": m.group(2), "map": m.group(3), "stages": stages})
    return out


def moments():
    """id -> the single in-play moment the chapter file carries (line, speaker, voKey)."""
    found = {}
    for name in sorted(os.listdir(CINE)):
        if not re.match(r"chapter_0\d\.json$", name):
            continue
        data = json.load(open(os.path.join(CINE, name), encoding="utf-8"))
        for mo in (data.get("moments") or []):
            found[mo.get("id")] = {"line": mo.get("line") or "", "lineEn": mo.get("lineEn") or "",
                                   "speaker": mo.get("speaker") or "", "vo": mo.get("voKey") or "",
                                   "duration": float(mo.get("duration") or 0)}
    return found


def duration(kind, hold):
    if kind == "Hold":
        return hold + SEC_HOLD_PAD
    if kind == "Assault":
        return SEC_ASSAULT
    if kind == "Defend":
        return SEC_DEFEND
    return SEC_EXTRACT


def main():
    mos = moments()
    stages, empty, used = [], [], []
    for ci, ch in enumerate(chapters(), start=1):
        for si, st in enumerate(ch["stages"], start=1):
            # No beats. The only approved in-play line each chapter has is its moment, and the
            # moment cutscene already shows that line as a subtitle; putting it in the stage as well
            # made the same line appear twice, a second apart, which reads as a bug.
            beats = []
            if st["moment"]:
                used.append((ch["id"], st["id"], st["moment"]))
            else:
                empty.append((ch["id"], st["id"], ""))
            stages.append({
                "stageId": ci * 100 + si,
                "titleAr": ch["title"], "titleEn": "",
                "objectiveAr": st["objective"], "objectiveEn": "",
                "durationSeconds": duration(st["kind"], st["hold"]),
                "beats": beats,
            })
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "w", encoding="utf-8") as f:
        json.dump({"stages": stages}, f, ensure_ascii=False, indent=2)
        f.write("\n")
    print("wrote %s: %d stages" % (os.path.relpath(OUT, ROOT), len(stages)))
    print("beats from an approved moment: %d" % len(used))
    for u in used:
        print("   %s %s %s" % u)
    print("stages with no approved beat text: %d" % len(empty))
    for e in empty:
        print("   %s %s%s" % (e[0], e[1], " (moment %s)" % e[2] if e[2] else ""))


if __name__ == "__main__":
    main()
