#!/usr/bin/env python3
"""Write rows for the conditions a measurement session left short.

    python fill-rows.py [--tele data/game-physics-windoff.csv] [--matrix matrix.json]
                        [--out rows-fill.csv] [--min-per-condition 2] [--step 6] [--tries 3]

A condition whose throws all met a tree on the chosen line is not answered by throwing the same
line again, so this reads what each discarded throw drifted to and writes the same release from
a release line turned away from that side. The rows are written in the harness's own format -
the same one matrix.py writes - so a fill session is thrown by the same plugin and recorded to
the same telemetry file, and a kept fill row joins its condition in compare.py.
"""
import argparse
import csv
import re
import json
import os
import sys

COLS = ["seq", "id", "mode", "speedMph", "spinRpm", "hyzerDeg", "noseDeg", "launchDeg",
        "aimOffsetDeg", "flightNumbers"]


def condition_of(row_id):
    """The condition a row belongs to. A row the run appended after a throw met something is
    named `<condition>-retry<n>`, and one fill-rows.py wrote is `<condition>-fill<n>`; both
    belong to the condition they were thrown for, so the suffixes come off."""
    base = re.sub(r"-(retry|fill)[0-9]*$", "", row_id)
    return base.split("-r")[0] if "-r" in base else base


def num(v, d=0.0):
    try:
        return float(v)
    except (TypeError, ValueError):
        return d


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--tele", default=os.path.join(here, "data", "game-physics-windoff.csv"))
    ap.add_argument("--matrix", default=os.path.join(here, "matrix.json"))
    ap.add_argument("--out", default=os.path.join(here, "rows-fill.csv"))
    ap.add_argument("--min-per-condition", type=int, default=2)
    ap.add_argument("--step", type=float, default=6.0,
                    help="degrees to turn the release line per attempt, away from the side the "
                         "condition's throws drifted to")
    ap.add_argument("--tries", type=int, default=3)
    ap.add_argument("--numbers", default=None,
                    help="flight numbers to write; default is the mold the telemetry read")
    a = ap.parse_args()

    if not os.path.exists(a.tele):
        print(f"no telemetry file {a.tele}")
        return 1

    matrix = json.load(open(a.matrix, encoding="utf-8"))
    cond = {c["id"]: c for c in matrix["conditions"]}
    numbers = a.numbers or matrix.get("numbers", "10/5/-1/175")

    kept, all_rows = {}, {}
    with open(a.tele, encoding="utf-8") as fh:
        for r in csv.DictReader(fh):
            rid = r.get("row_id")
            if not rid or r.get("mode") != "game":
                continue
            c = condition_of(rid)
            all_rows.setdefault(c, []).append(r)
            if r.get("clean") == "1":
                kept.setdefault(c, []).append(r)

    lines = [
        "# Fill rows for the conditions the matrix session left short, written by fill-rows.py.",
        "# Same release numbers as the condition's own rows, from a release line turned away from",
        "# the side those throws drifted to - a line that meets a tree is not answered by",
        "# throwing it again.",
        "seq,id,mode,speedMph,spinRpm,hyzerDeg,noseDeg,launchDeg,aimOffsetDeg,flightNumbers",
    ]
    seq = 0
    plan = []
    for cid in cond:
        got = len(kept.get(cid, []))
        need = max(0, a.min_per_condition - got)
        if need == 0:
            continue
        rows = all_rows.get(cid, [])
        if not rows:
            continue
        # The side the condition's throws went to: the mean across-aim distance of its throws.
        right = sum(num(r.get("final_right", r.get("touch_right"))) for r in rows) / len(rows)
        base_aim = num(rows[-1].get("aim_offset_deg"))
        src = rows[-1]
        for t in range(1, min(need, a.tries) + 1):
            # Turn away from the side the drift reached: a throw that ended left of its aim is
            # thrown further right, and the other way round.
            turn = a.step * t * (1.0 if right <= 0 else -1.0)
            seq += 1
            aim = base_aim + turn
            row = {
                "seq": seq,
                "id": f"{cid}-fill{t}",
                "mode": "game",
                "speedMph": num(src.get("mph")),
                "spinRpm": num(src.get("rpm")),
                "hyzerDeg": num(src.get("hyzer_deg")),
                "noseDeg": num(src.get("nose_deg")),
                "launchDeg": num(src.get("elev_deg")),
                "aimOffsetDeg": aim,
                "flightNumbers": numbers,
            }
            plan.append((cid, got, row))
            lines.append(",".join([str(row[c]) for c in COLS[:3]] +
                                   [f"{row[c]:.3f}" for c in COLS[3:8]] +
                                   [f"{aim:.3f}", row["flightNumbers"]]))
    open(a.out, "w", encoding="utf-8", newline="\n").write("\n".join(lines) + "\n")
    for cid, got, row in plan:
        print(f"{cid}: {got} clean, fill row {row['id']} at aim {row['aimOffsetDeg']:+.1f}")
    print(f"{len(plan)} fill row(s) written to {a.out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
