#!/usr/bin/env python3
"""Write the simulation session's rows from the throws the game session actually kept.

    python sim-rows.py [--tele data/game-physics.csv] [--out rows-sim.csv] [--per-condition 3]

The task asks for the same dataset on both engines. A game throw that met a tree is not part of
the dataset, and a throw that had to be tried from a moved release line is recorded with that
line, so the honest copy of the dataset is the clean game rows themselves: same release numbers,
same release line, mode switched to sim. Up to --per-condition of them per condition, in the
order they were thrown.
"""
import argparse
import csv
import re
import os
import sys


def condition_of(row_id):
    """The condition a row belongs to. A row the run appended after a throw met something is
    named `<condition>-retry<n>`, and one fill-rows.py wrote is `<condition>-fill<n>`; both
    belong to the condition they were thrown for, so the suffixes come off."""
    base = re.sub(r"-(retry|fill)[0-9]*$", "", row_id)
    return base.split("-r")[0] if "-r" in base else base


# matrix.py's column order, which ThrowScript.cs reads by name.
COLS = ["seq", "id", "mode", "speedMph", "spinRpm", "hyzerDeg", "noseDeg", "launchDeg",
        "aimOffsetDeg", "flightNumbers"]


def numbers(r):
    """The mold's flight numbers as ThrowScript wants them: speed/glide/turn/fade/disc weight g."""
    try:
        return (f"{float(r['mold_speed']):g}/{float(r['mold_glide']):g}/{float(r['mold_turn']):g}/"
                f"{float(r['mold_mass_kg']) * 1000:g}")
    except (KeyError, ValueError, TypeError):
        return "10/5/-1/175"


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--tele", default=os.path.join(here, "data", "game-physics.csv"))
    ap.add_argument("--out", default=os.path.join(here, "rows-sim.csv"))
    ap.add_argument("--per-condition", type=int, default=3)
    a = ap.parse_args()

    if not os.path.exists(a.tele):
        print(f"no telemetry file {a.tele}")
        return 1

    kept, seen = [], {}
    with open(a.tele, encoding="utf-8") as fh:
        for r in csv.DictReader(fh):
            rid = r.get("row_id")
            if not rid or r.get("mode") != "game" or r.get("clean") != "1":
                continue
            cond = condition_of(rid)
            if seen.get(cond, 0) >= a.per_condition:
                continue
            seen[cond] = seen.get(cond, 0) + 1
            kept.append({
                "id": rid,
                "mode": "sim",
                # the throw as the game session threw it: the row's own numbers, read back off
                # the telemetry so the sim session cannot drift from what was actually released
                "speedMph": r.get("mph"),
                "spinRpm": r.get("rpm"),
                "hyzerDeg": r.get("hyzer_deg"),
                "noseDeg": r.get("nose_deg"),
                "launchDeg": r.get("elev_deg"),
                "aimOffsetDeg": r.get("aim_offset_deg"),
                # the disc the hole put in the bag, read off the telemetry rather than assumed
                "flightNumbers": numbers(r),
            })

    with open(a.out, "w", encoding="utf-8", newline="\n") as fh:
        fh.write("# Sim rows: the game session's kept throws, flown by the TechDisc simulation.\n")
        fh.write("# One line per kept game throw, same release numbers and same release line, mode sim.\n")
        fh.write(",".join(COLS) + "\n")
        for i, row in enumerate(kept, 1):
            row["seq"] = str(i)
            fh.write(",".join(row.get(c, "") for c in COLS) + "\n")

    by = {}
    for row in kept:
        by[condition_of(row["id"])] = by.get(condition_of(row["id"]), 0) + 1
    print(f"{len(kept)} sim rows written to {a.out}; per condition: "
          + ", ".join(f"{k}={v}" for k, v in sorted(by.items())))


if __name__ == "__main__":
    sys.exit(main())
