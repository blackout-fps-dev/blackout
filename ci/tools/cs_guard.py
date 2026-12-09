#!/usr/bin/env python3
"""Two shapes that have already cost a build each, checked before a push.

CS0102  a method whose name is also a nested type in the same class (build 58:
        a method Pose next to struct Pose in HandsRig).
CS1023  a declaration used as the brace-less single statement of an if (build 56).

Usage: python3 ci/tools/cs_guard.py [files...]   (default: Assets/Scripts/**/*.cs)
Exit 1 when anything is found, so it can gate a push.
"""
import glob
import re
import sys


def strip(src):
    s = re.sub(r'//[^\n]*', '', src)
    s = re.sub(r'/\*.*?\*/', '', s, flags=re.S)
    s = re.sub(r'"(?:[^"\\]|\\.)*"', '""', s)
    return s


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
    files = sys.argv[1:] or sorted(glob.glob('Assets/Scripts/**/*.cs', recursive=True))
    found = []
    for f in files:
        found.extend(check(f))
    for b in found:
        print(b)
    print('cs_guard: %d issue(s) in %d file(s)' % (len(found), len(files)))
    return 1 if found else 0


if __name__ == '__main__':
    sys.exit(main())
