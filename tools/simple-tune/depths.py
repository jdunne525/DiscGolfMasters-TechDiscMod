#!/usr/bin/env python3
"""tools/simple-tune/depths.py - write the depths each saved flight is read at.

OBSOLETE with the engine it feeds: `tools/simple-tune/fit.py` fits the speed gain of
`SimpleTunedBaseGame`, which this build no longer has. It is kept because the rounds the report was
measured on are read through it.

The TechDisc paths are asked for one release and come back as a whole flight to a plane 6 m below
the release. The number that answers for a thrown disc is where that disc first met the ground, so
each flight is read at its own throw's touch depth (`plans\tuned-flight-within-5m.md`, cause 2: a
carry read at the plane the request asked for is not the same number as a disc that met the ground).

`tools\techdisc-flights.py --targets --depths <file>` reads a game telemetry file whose `row_id`
names the flight. Each row is scored against the flight asked with that mold's own numbers, so a
row's own id names its flight - `PUR-45` is read at the depth the Pure throw of 45 mph touched at -
and the file is written straight from the round's telemetry:

  python tools/simple-tune/depths.py --game analysis/flight-comparison/data/acc-pur-fit.csv,analysis/flight-comparison/data/acc-pur-ext.csv \
         --out _sandbox/depths-fit.csv

`--pairs` still maps a mold to another disc's flight ids, for reading a round that asked one
disc's flight for another mold's throw; the simple tune's own rounds need no mapping, and a fit
that needed one would be comparing two different discs. `--for` writes one mold's rows only, which
is how the check round is read on the disc the law was fitted on without reading the spot discs'
rows into the same file.
"""

import argparse
import os
import re
import sys

# Every mold's rows stand for the flight asked with that mold's own numbers.
DEFAULT_PAIRS = "PUR:PUR,JUD:JUD,CAP:CAP,EXP:EXP,FUS:FUS"


def split_line(line):
    cells, cur, quoted = [], "", False
    for c in line:
        if c == '"':
            quoted = not quoted
            continue
        if c == "," and not quoted:
            cells.append(cur)
            cur = ""
        else:
            cur += c
    cells.append(cur)
    return cells


def main():
    ap = argparse.ArgumentParser(description=__doc__,
                                 formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--game", required=True,
                    help="the round's telemetry rows; a comma list when the axis was thrown in more "
                         "than one round")
    ap.add_argument("--out", required=True)
    ap.add_argument("--for", dest="mold", default="",
                    help="write this mold's rows only (empty: every row in the file)")
    ap.add_argument("--pairs", default=DEFAULT_PAIRS)
    args = ap.parse_args()

    pairs = {}
    for part in args.pairs.split(","):
        if ":" in part:
            a, b = part.split(":", 1)
            pairs[a.strip()] = b.strip()

    first = args.game.split(",")[0].strip()
    lines = [l for l in open(first, encoding="utf-8", newline="") if l.strip()
             and not l.lstrip().startswith("#")]
    hdr = split_line(lines[0].strip())
    for path in args.game.split(",")[1:]:
        path = path.strip()
        other = [l for l in open(path, encoding="utf-8", newline="") if l.strip()
                 and not l.lstrip().startswith("#")]
        if split_line(other[0].strip()) != hdr:
            print("%s holds a different header than %s, and is not read" % (path, first))
            continue
        lines.extend(other[1:])
    i_id, i_clean, i_depth = hdr.index("row_id"), hdr.index("clean"), hdr.index("touch_above_release")

    out = ["# The depth each saved flight is read at, from the throw that stands for it.",
           "# Written by tools/simple-tune/depths.py from %s%s."
           % (", ".join(os.path.basename(p.strip()) for p in args.game.split(",")),
              (" for mold " + args.mold) if args.mold else ""),
           "# row_id is the flight's id; touch_above_release is how far below its release the disc",
           "# met the ground, which is the number tools/techdisc-flights.py negates into a depth.",
           "row_id,touch_above_release"]
    written, skipped, discarded, other = 0, 0, 0, 0
    for line in lines[1:]:
        cells = split_line(line.strip())
        rid = cells[i_id]
        if rid.startswith("script-"):
            rid = rid[len("script-"):]
        if "-retry" in rid:
            rid = rid.split("-retry")[0]
        if (cells[i_clean] or "1").strip() not in ("1", "true", "yes"):
            discarded += 1
            continue
        m = re.match(r"^([A-Z]+)-([0-9.]+)$", rid)
        if not m:
            skipped += 1
            continue
        code, speed = m.group(1), m.group(2)
        if args.mold and code != args.mold:
            other += 1
            continue
        flight = pairs.get(code, code)
        try:
            depth = float(cells[i_depth])
        except ValueError:
            skipped += 1
            continue
        if depth > 0:
            discarded += 1    # a touch above the release is not a depth
            continue
        out.append("%s-%s,%s" % (flight, speed, cells[i_depth]))
        written += 1

    with open(args.out, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(out) + "\n")
    print("wrote %s: %d depths, %d rows of another mold left out, %d rows the harness discarded, "
          "%d rows with no id of the form CODE-<mph>"
          % (args.out, written, other, discarded, skipped))
    return 0


if __name__ == "__main__":
    sys.exit(main())
