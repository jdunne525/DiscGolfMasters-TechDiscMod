#!/usr/bin/env python3
"""Assemble the roster's committed flight data from the rounds that threw it.

`plans/tuned-flight-every-disc.md` asks for the roster's targets and touch heights
committed, and the roster is thrown in more than one round: three throws of each disc the
bag holds, plus the extra rows a disc needs to reach the six its own section is fitted on.
The TechDisc answers are fetched per release into one folder per batch, and each game throw
writes its own first touch into a telemetry file. This puts those back together:

  roster-flights/     every saved path with one index.csv, so `--targets` and `--flights`
                      read the roster as one set
  roster-targets.csv  each saved path read at the height the game's own throw of that row
                      touched the ground, the way `analysis/flight-comparison` records it

A row whose game throw never landed is left out of the depths and read at the fixed drop
instead, and the header says so rather than pretending the row was measured.

    python tools/acceptance/roster-data.py \
        --flights analysis/tuned-physics/data/roster-flights-batch1 \
        --flights analysis/tuned-physics/data/roster-flights-batch2 \
        --depths analysis/flight-comparison/data/acc-roster-acc3.csv \
        --depths analysis/flight-comparison/data/acc-maverick-extra.csv \
        --out-flights analysis/tuned-physics/data/roster-flights \
        --out-targets analysis/tuned-physics/data/roster-targets.csv

The batch folders are what `tools/techdisc-flights.py --releases` writes for each batch of
release requests; the committed `data/roster-flights/` is their merge, so a reader who wants it
again asks the API for the rows in `tools/acceptance/roster/releases*.csv` and runs this.

The target rows themselves are written by `tools/techdisc-flights.py --targets`, which is
where the reading at a height is done; this only decides which rows go in and at which
height, then concatenates what that command wrote.
"""

import argparse
import csv
import os
import shutil
import subprocess
import sys

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))


def read_csv(path):
    with open(path, encoding="utf-8", newline="") as f:
        rows = [r for r in csv.reader(f) if r and not r[0].startswith("#")]
    if not rows:
        return None, []
    return rows[0], rows[1:]


def merge_index(flight_dirs, out_dir):
    """Copy every saved path into one folder with one index.csv."""
    os.makedirs(out_dir, exist_ok=True)
    rows, header = [], None
    for d in flight_dirs:
        idx = os.path.join(d, "index.csv")
        if not os.path.exists(idx):
            sys.exit("no index.csv in " + d + " - run tools/techdisc-flights.py --releases for it")
        h, r = read_csv(idx)
        if header is None:
            header = h
        elif h != header:
            sys.exit("index headers differ between " + d + " and the folders already merged")
        for row in r:
            rec = dict(zip(h, row))
            src = os.path.join(d, rec["file"])
            if not os.path.exists(src):
                sys.exit("no saved path " + src)
            shutil.copy(src, os.path.join(out_dir, rec["file"]))
            rows.append(row)
    with open(os.path.join(out_dir, "index.csv"), "w", encoding="utf-8", newline="") as f:
        w = csv.writer(f)
        w.writerow(header)
        for row in rows:
            w.writerow(row)
    print("merged " + str(len(rows)) + " saved flights into " + out_dir)
    return len(rows)


def depths_from(telemetry_files):
    """row_id -> metres below the release its disc first touched, from the game's rows."""
    d = {}
    for p in telemetry_files:
        if not os.path.exists(p):
            print("no telemetry at " + p + " - its rows will be read at the fixed drop")
            continue
        h, rows = read_csv(p)
        if h is None:
            continue
        col = {n: i for i, n in enumerate(h)}
        if "row_id" not in col or "touch_above_release" not in col:
            print(p + " states no touch height, so its rows are read at the fixed drop")
            continue
        for row in rows:
            rid = row[col["row_id"]]
            raw = row[col["touch_above_release"]]
            if not rid or not raw:
                continue
            try:
                v = float(raw)
            except ValueError:
                continue
            # Kept as the telemetry writes it - the touch's height relative to the release,
            # so below the release is negative - because `tools/techdisc-flights.py --depths`
            # reads that column under that name and negates it into a distance below.
            d[rid] = v
    print(str(len(d)) + " rows carry a touch height of their own")
    return d


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--flights", action="append", default=[],
                    help="a folder of saved TechDisc paths (repeat for each batch)")
    ap.add_argument("--depths", action="append", default=[],
                    help="a telemetry file whose rows state their own touch height (repeat)")
    ap.add_argument("--out-flights", default=os.path.join("analysis", "tuned-physics", "data",
                                                          "roster-flights"))
    ap.add_argument("--out-targets", default=os.path.join("analysis", "tuned-physics", "data",
                                                          "roster-targets.csv"))
    ap.add_argument("--drop", default="6", help="how far below the release a path that was never "
                                               "thrown is read")
    ap.add_argument("--target-drop", default="1.2", help="the reading for a row whose game throw "
                                                        "never landed")
    a = ap.parse_args()

    out_flights = os.path.join(REPO, a.out_flights) if not os.path.isabs(a.out_flights) else a.out_flights
    out_targets = os.path.join(REPO, a.out_targets) if not os.path.isabs(a.out_targets) else a.out_targets

    n = merge_index([os.path.join(REPO, f) if not os.path.isabs(f) else f for f in a.flights],
                    out_flights)
    depths = depths_from([os.path.join(REPO, d) if not os.path.isabs(d) else d for d in a.depths])

    # One --targets run per batch would write one file each and leave the joining to a
    # hand; this writes a depths file the script reads, then reads the merged folder once.
    depth_csv = os.path.join(os.path.dirname(out_targets), "roster-depths.csv")
    with open(depth_csv, "w", encoding="utf-8", newline="") as f:
        w = csv.writer(f)
        w.writerow(["row_id", "touch_above_release"])
        for k, v in sorted(depths.items()):
            w.writerow([k, "%.3f" % v])

    cmd = [sys.executable, os.path.join(REPO, "tools", "techdisc-flights.py"),
           "--targets", out_flights, "--csv", out_targets,
           "--drop", str(a.drop), "--target-drop", str(a.target_drop), "--depths", depth_csv]
    p = subprocess.run(cmd, cwd=REPO)
    if p.returncode:
        sys.exit(p.returncode)

    h, rows = read_csv(out_targets)
    print("roster targets: " + str(len(rows)) + " of " + str(n) + " flights read, at "
          + str(len(depths)) + " measured heights")


if __name__ == "__main__":
    main()
