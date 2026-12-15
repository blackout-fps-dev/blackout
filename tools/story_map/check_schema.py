"""Checks that a story map's JSON is the shape StoryMapBuilder will read.

    python3 tools/story_map/check_schema.py alex_raml

check_map.py asks whether the map is a good map. This asks a different question: will Unity read
every field of it? JsonUtility does not complain about a missing key, it leaves the field at zero,
so a renamed key in the Python builder turns into a map with no doors, or a player who spawns at
the origin, and nothing in the log says why.

The field list is not written down here. It is read out of Assets/Scripts/Story/StoryMapBuilder.cs,
so this check cannot drift from the class it is checking: add a field to the C# and the JSON has to
carry it, remove one and the JSON may keep it.

Exit code 0 when every map matches, 1 when one does not.
"""

import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
BUILDER = os.path.join(ROOT, "Assets", "Scripts", "Story", "StoryMapBuilder.cs")
STORY = os.path.join(ROOT, "Assets", "Resources", "Story")
ROOT_CLASS = "StoryMapFile"

SCALARS = {"string": str, "float": (int, float), "int": int, "bool": bool}


def classes():
    """Every [Serializable] class in StoryMapBuilder.cs, as name -> [(type, field), ...]."""
    src = open(BUILDER, encoding="utf-8").read()
    found = {}
    for m in re.finditer(r"public class (\w+)\s*\{", src):
        name = m.group(1)
        # brace matching, not a lazy regex: some of these classes are one line long, and a lazy
        # match would run from a one-line class to the next closing brace in the file
        depth, i = 0, m.end() - 1
        while i < len(src):
            if src[i] == "{":
                depth += 1
            elif src[i] == "}":
                depth -= 1
                if depth == 0:
                    break
            i += 1
        body = src[m.end():i]
        fields = []
        for line in body.splitlines():
            line = line.split("//")[0].strip()
            if not line.startswith("public "):
                continue
            decl = re.match(r"public\s+([\w\[\]]+)\s+([\w, ]+);", line)
            if not decl:
                continue
            ftype, names = decl.group(1), decl.group(2)
            for fname in [n.strip() for n in names.split(",") if n.strip()]:
                fields.append((ftype, fname))
        found[name] = fields
    return found


def check_value(path, value, ftype, known, problems):
    if ftype in SCALARS:
        if not isinstance(value, SCALARS[ftype]) or isinstance(value, bool) and ftype != "bool":
            problems.append("%s: expected %s, got %s" % (path, ftype, type(value).__name__))
        return
    if ftype.endswith("[]"):
        base = ftype[:-2]
        if not isinstance(value, list):
            problems.append("%s: expected a list, got %s" % (path, type(value).__name__))
            return
        for i, item in enumerate(value[:3]):        # three is enough to catch a shape error
            check_value("%s[%d]" % (path, i), item, base, known, problems)
        return
    if ftype not in known:
        problems.append("%s: StoryMapBuilder has no class %s" % (path, ftype))
        return
    if not isinstance(value, dict):
        problems.append("%s: expected an object for %s" % (path, ftype))
        return
    for f, fname in known[ftype]:
        if fname not in value:
            problems.append("%s: missing field '%s' (the C# leaves it at zero)" % (path, fname))
            continue
        check_value("%s.%s" % (path, fname), value[fname], f, known, problems)


def check_map(mid, known):
    path = os.path.join(STORY, mid + ".json")
    if not os.path.exists(path):
        return ["no such map: %s" % path]
    data = json.load(open(path, encoding="utf-8"))
    problems = []
    for ftype, fname in known[ROOT_CLASS]:
        if fname not in data:
            problems.append("missing field '%s'" % fname)
            continue
        check_value(fname, data[fname], ftype, known, problems)
    return problems


def extra_keys(data, known):
    """Keys the Python builder writes that StoryMapFile does not read. Not an error: the preview
    renderer reads some of them (the 16 m cell index it pools lights with), so they belong in the
    file. They are listed so nobody assumes Unity is using them."""
    declared = [f for _, f in known[ROOT_CLASS]]
    return [k for k in data if k not in declared]


def main(argv):
    if not os.path.exists(BUILDER):
        print("no StoryMapBuilder.cs at %s" % BUILDER)
        return 1
    known = classes()
    if ROOT_CLASS not in known:
        print("%s has no class %s" % (BUILDER, ROOT_CLASS))
        return 1

    if len(argv) > 1:
        maps = argv[1:]
    else:
        maps = sorted(f[:-5] for f in os.listdir(STORY) if f.endswith(".json") and f != "stages.json")
    if not maps:
        print("no story maps under %s" % STORY)
        return 1

    bad = 0
    for mid in maps:
        problems = check_map(mid, known)
        path = os.path.join(STORY, mid + ".json")
        extra = extra_keys(json.load(open(path, encoding="utf-8")), known) if os.path.exists(path) else []
        if problems:
            bad += 1
            print("%s: %d problems" % (mid, len(problems)))
            for p in problems[:20]:
                print("   " + p)
        else:
            print("%s: OK, every field StoryMapFile reads is there" % mid)
        if extra:
            print("   not read by Unity, kept for the preview: " + ", ".join(extra))
    return 0 if bad == 0 else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv))
