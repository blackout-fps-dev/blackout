#!/usr/bin/env python3
"""Fails if a single-quoted docker script inside a workflow contains a single quote.

WHY THIS EXISTS. A workflow step like

    docker run ... "$IMAGE" bash -lc '
      ... the whole script ...
    '

wraps the script in single quotes. One apostrophe inside it - an English possessive in a comment, a
quoted grep pattern - closes the string early: the docker command ends there, the rest of the script
runs on the runner instead of inside the container, and the job dies with exit 127 or "unexpected EOF
while looking for matching quote". It has cost two runs. Run this before every push that touches a
workflow.

  python3 tools/check_workflow_quotes.py .github/workflows
"""
import pathlib
import sys


def blocks(text):
    """Yields (first_line_no, body) for every single-quoted bash -lc script in the file."""
    lines = text.split("\n")
    i = 0
    while i < len(lines):
        if "bash -lc '" in lines[i]:
            start = i
            rest = lines[i].split("bash -lc '", 1)[1]
            if "'" in rest:                      # a one-line script: the quote closes on the same line
                yield start + 1, rest.split("'", 1)[0]
                i += 1
                continue
            body = [rest]
            i += 1
            while i < len(lines) and lines[i].strip() != "'":
                body.append(lines[i])
                i += 1
            yield start + 1, "\n".join(body)
        i += 1


def main(argv):
    root = pathlib.Path(argv[1] if len(argv) > 1 else ".github/workflows")
    bad = 0
    for path in sorted(root.glob("*.yml")):
        for line_no, body in blocks(path.read_text()):
            count = body.count("'")
            if count:
                bad += 1
                print(f"{path}:{line_no}: {count} single quote(s) inside the docker script")
                for offset, line in enumerate(body.split("\n")):
                    if "'" in line:
                        print(f"  line {line_no + offset}: {line.strip()[:120]}")
    if bad:
        print(f"FAIL: {bad} workflow script(s) would break at run time")
        return 1
    print("ok: no single quotes inside any docker script")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
