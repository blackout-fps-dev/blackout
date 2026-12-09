#!/usr/bin/env python3
"""Two shapes that have already cost a build each, checked before a push.

CS0102  a method whose name is also a nested type in the same class (build 58:
        a method Pose next to struct Pose in HandsRig).
CS1023  a declaration used as the brace-less single statement of an if (build 56).
CS0117  Class.Member where Member is not declared in that class and the class has no base
        class to inherit it from (build 61: Models.AimGun, which had landed inside Human).
CS0103  a public static member of a helper class used bare inside FpsGame (build 60:
        WeaponAnimIdeal, which lives on FpsSettings). Textual, so it is conservative:
        a name that is declared anywhere in FpsGame is left alone.

Usage: python3 ci/tools/cs_guard.py [files...]   (default: Assets/Scripts/**/*.cs)
Exit 1 when anything is found, so it can gate a push.
"""
import glob
import os
import re
import sys


def strip(src):
    s = re.sub(r'//[^\n]*', '', src)
    s = re.sub(r'/\*.*?\*/', '', s, flags=re.S)
    s = re.sub(r'"(?:[^"\\]|\\.)*"', '""', s)
    return s


def _declared(src):
    """Every name FpsGame declares itself: fields, properties, methods, locals and parameters."""
    out = set()
    for m in re.finditer(r'(?:^|\n)[ \t]*(?:\[[^\]]*\][ \t]*)*(?:public|private|protected|internal|static|readonly|const|partial|override|virtual|new|async|sealed)[\w\s<>\[\],\.\?]*?\s(\w+)\s*(?:[=;{(])', src):
        out.add(m.group(1))
    out.update(re.findall(r'\bvar\s+(\w+)', src))
    for m in re.finditer(r'\benum\s+\w+\s*(?::\s*\w+\s*)?\{([^}]*)\}', src):
        out.update(re.findall(r'\w+', m.group(1)))
    out.update(re.findall(r'\b(?:class|struct|enum|interface)\s+(\w+)', src))
    out.update(re.findall(r'\bforeach\s*\(\s*[\w<>\[\],\.\?]+\s+(\w+)', src))
    for m in re.finditer(r'\(([^()]*)\)', src):
        for part in m.group(1).split(','):
            mm = re.match(r'\s*(?:out\s+|ref\s+|in\s+|params\s+)?[\w<>\[\],\.\?]+\s+(\w+)\s*$', part)
            if mm:
                out.add(mm.group(1))
    return out


def helper_members(files):
    """name -> class for public static / const members declared outside the FpsGame partials."""
    members = {}
    for f in files:
        if os.path.basename(f).startswith('FpsGame'):
            continue
        s = strip(open(f, encoding='utf-8', errors='replace').read())
        for cname, body in class_bodies(s):
            if cname == 'FpsGame':
                continue
            for m in re.finditer(r'^[ \t]*public[ \t]+(?:(?:static|readonly|const)[ \t]+)+[\w<>\[\],\.\?]+[ \t]+(\w+)[ \t]*(?:=[^;\n]*)?;', body, re.M):
                members.setdefault(m.group(1), cname)
            for m in re.finditer(r'^[ \t]*public[ \t]+static[ \t]+[\w<>\[\],\.\?]+[ \t]+(\w+)[ \t\r\n]*\{[ \t\r\n]*get', body, re.M):
                members.setdefault(m.group(1), cname)
    return members


def check_bare_members(path, members, cache):
    src = strip(open(path, encoding='utf-8', errors='replace').read())
    if re.search(r'\busing\s+static\b', src):
        return []
    if path not in cache:
        cache[path] = _declared(src)
    mine = cache[path]
    bad = []
    for name, cname in sorted(members.items()):
        if name in mine:
            continue
        for m in re.finditer(r'(?<![\w.])' + re.escape(name) + r'\b', src):
            line = src[:m.start()].count('\n') + 1
            bad.append('%s:%d: %s is a member of %s and is used here without %s. (CS0103)'
                       % (path, line, name, cname, cname + '.'))
    return bad


def class_bodies(s):
    for m in re.finditer(r'\bclass\s+(\w+)', s):
        i = s.find('{', m.end())
        if i < 0:
            continue
        d = 0
        for j in range(i, len(s)):
            if s[j] == '{':
                d += 1
            elif s[j] == '}':
                d -= 1
                if d == 0:
                    break
        yield m.group(1), s[i:j]



def class_members(files):
    """static class -> every identifier declared in it. Over-inclusive on purpose: a name this
    misses would be a false alarm, and a guard that cries wolf gets ignored."""
    members = {}
    for f in files:
        s = strip(open(f, encoding='utf-8', errors='replace').read())
        for m in re.finditer(r'\bstatic\s+class\s+(\w+)\s*\{', s):
            cname = m.group(1)
            i = m.end() - 1
            d = 0
            for j in range(i, len(s)):
                if s[j] == '{':
                    d += 1
                elif s[j] == '}':
                    d -= 1
                    if d == 0:
                        break
            body = s[i:j]
            # every identifier in the body counts as present. Crude, and on purpose: a name this
            # misses is a false alarm, and a guard that cries wolf gets ignored.
            members.setdefault(cname, set()).update(re.findall(r'\w+', body))
    return members


def check_qualified_members(path, members, cache):
    src = strip(open(path, encoding='utf-8', errors='replace').read())
    bad = []
    for m in re.finditer(r'(?<![\w.])(\w+)\.(\w+)', src):
        cls, mem = m.group(1), m.group(2)
        if cls not in members or mem in members[cls]:
            continue
        line = src[:m.start()].count('\n') + 1
        bad.append('%s:%d: %s has no member %s, and a static class has nothing to inherit it from. (CS0117)'
                   % (path, line, cls, mem))
    return bad


def check(path):
    src = open(path, encoding='utf-8', errors='replace').read()
    s = strip(src)
    bad = []
    for cname, body in class_bodies(s):
        types = set(re.findall(r'\b(?:struct|enum|class|interface)\s+(\w+)', body))
        methods = set(re.findall(r'(?:^|\n)[ \t]*(?:public|private|protected|internal)[\w\s<>\[\],\.]*?\s(\w+)\s*\(', body))
        for name in sorted(types & methods):
            bad.append('%s: class %s has a nested type and a method both named %s (CS0102)' % (path, cname, name))
    for m in re.finditer(r'\bif\s*\([^;{}]*\)\s*\n\s*((?:var|int|float|bool|string|double|Vector3|Quaternion)\s+\w+\s*=)', s):
        line = s[:m.start(1)].count('\n') + 1
        bad.append('%s:%d: declaration as the body of an if without braces (CS1023)' % (path, line))
    return bad


def main():
    allf = sorted(glob.glob('Assets/Scripts/**/*.cs', recursive=True))
    files = sys.argv[1:] or allf
    members = helper_members(allf)
    cmembers = class_members(allf)
    cache = {}
    found = []
    for f in files:
        found.extend(check(f))
        found.extend(check_qualified_members(f, cmembers, {}))
        if os.path.basename(f).startswith('FpsGame'):
            found.extend(check_bare_members(f, members, cache))
    for b in found:
        print(b)
    print('cs_guard: %d issue(s) in %d file(s)' % (len(found), len(files)))
    return 1 if found else 0


if __name__ == '__main__':
    sys.exit(main())
