#!/usr/bin/env python3
"""Writes a copy of a Unity log with this container's secrets taken out.

WHY THIS EXISTS. When Gradle fails it prints the whole environment of the process it ran in, and Unity's
own log then contains UNITY_PASSWORD, the base64 release keystore and both keystore passwords in plain
text. Every CI job here stores that log as an artifact, on a public repository, so the log was a way for
the build's credentials to leave the container and stay readable for ninety days. No job stores the log
itself any more: it stores what this script writes.

  python3 ci/tools/redact_log.py Builds/unity.log Builds/unity.redacted.log
  tail -60 /tmp/u.log | python3 ci/tools/redact_log.py - -          # stdout, for a console tail

Two passes, because either alone can miss:
  1. the actual values, read from this process's own environment, replaced wherever they appear;
  2. a pattern pass for the shapes - a line naming one of the variables, any base64 run long enough to be
     a key or a certificate, and any email address.

It never fails a build: a missing input writes a note and exits 0.
"""
import os
import re
import sys

# the names a CI job puts in the container's environment. Both the GitHub and the CircleCI/GitLab jobs
# use the same five, plus the two the keystore check passes to keytool.
NAMES = (
    "UNITY_PASSWORD",
    "UNITY_EMAIL",
    "ANDROID_KEYSTORE_B64",
    "ANDROID_KEYSTORE_PASS",
    "ANDROID_KEY_ALIAS_PASS",
    "KEYSTORE_PASS",
    "KP",
)

NAME_LINE = re.compile(r"^\s*(?:" + "|".join(NAMES) + r")\s*=")
LONG_B64 = re.compile(r"[A-Za-z0-9+/]{120,}={0,2}")
EMAIL = re.compile(r"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}")


def secrets():
    out = []
    for name in NAMES:
        value = os.environ.get(name, "")
        if value and len(value) >= 4:
            out.append((name, value))
    # longest first, so a keystore blob is replaced before a shorter value that sits inside it
    out.sort(key=lambda pair: -len(pair[1]))
    return out


def redact(text):
    for name, value in secrets():
        text = text.replace(value, "[redacted:" + name + "]")
    kept = []
    for line in text.splitlines(True):
        if NAME_LINE.match(line):
            kept.append(line.split("=", 1)[0] + "= [redacted]\n")
            continue
        line = LONG_B64.sub("[redacted:blob]", line)
        line = EMAIL.sub("[redacted:email]", line)
        kept.append(line)
    return "".join(kept)


def main(argv):
    if len(argv) < 3:
        sys.stderr.write("usage: redact_log.py <in.log|-> <out.log|->\n")
        return 2
    src, dst = argv[1], argv[2]

    if src == "-":
        # LINE BY LINE, AND FLUSHED. Reading all of stdin first meant the console showed nothing until the
        # editor exited, so a capture that was working looked exactly like a capture that had hung - and the
        # run was judged on that silence. Each line is redacted and pushed out as it arrives instead.
        for line in sys.stdin:
            sys.stdout.write(redact(line))
            sys.stdout.flush()
        return 0
    elif os.path.exists(src):
        with open(src, "rb") as handle:
            raw = handle.read().decode("utf-8", "replace")
    else:
        raw = "no log at " + src + ": the build stopped before Unity wrote one\n"

    text = redact(raw)
    if dst == "-":
        sys.stdout.write(text)
    else:
        with open(dst, "w", encoding="utf-8") as handle:
            handle.write(text)
        sys.stderr.write("redacted " + src + " -> " + dst + " (" + str(len(text)) + " bytes)\n")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
