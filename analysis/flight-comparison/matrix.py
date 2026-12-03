#!/usr/bin/env python3
"""The throw matrix for the game-physics vs TechDisc-simulation comparison.

One baseline throw, and one number changed per condition - speed, launch angle, hyzer angle,
spin - three throws of each. This file is the plan the runs follow: it writes the two row files
the in-game measurement harness reads (one per throw, in order), and a matrix.json that names
each row's condition so the analysis can group the 27 rows of each session back into nine
conditions without guessing from the numbers.

The row file is the harness's input, and the harness is in the plugin: Debug.ThrowScriptFile
names it, one throw per row, in order, and a `sim` row asks POST /v2/flights for its path and
flies that path on the disc instead of the game's own physics. Both sessions throw the same
rows in the same order - the same dataset, two physics engines - and `rows-game.csv` and
`rows-sim.csv` differ only in that mode column, which is why both are generated from one table.

Sign conventions, the ones the `launch:` line prints (as written in ThrowScript.cs):
  speedMph   release speed, mph
  spinRpm    spin magnitude; positive is the RHBH spin the game and the simulator both fade left with
  hyzerDeg   disc tilt, degrees; positive is hyzer (falls to the thrower's left), negative anhyzer
  noseDeg    nose angle in the game's sign; positive is nose DOWN (the API's noseAngle is negated
             into it, which is the mapping the shipping path applies)
  launchDeg  the release direction's elevation above level, degrees, up positive
  aimOffsetDeg  turn the release direction this many degrees to the thrower's right, elevation kept
  flightNumbers  the disc the simulator flies, as speed/glide/turn/weight(grams)

Usage: python matrix.py [--numbers 10/5/-1/175] [--out DIR] [--repeats 3]
"""

import argparse
import json
import os

# The baseline. Not chosen to be a good throw: chosen to be the throw the game makes from this
# tee with nothing written onto it, so the baseline row and the game's own swing differ by the
# smallest amount, and every other row differs from the baseline by exactly one number.
# The game's swing at Canon Park 1 measured mph 53.1, rpm 1079.3 (= 20.32 rpm per mph, the game
# welds spin to speed), hyzer 0, nose 0, elevation 4.8 off an aim of -0.2.
BASE = {
    "speedMph": 55.0,
    "spinRpm": 1118.0,      # 55 mph x the game's 20.32 rpm per mph
    "hyzerDeg": 0.0,
    "noseDeg": 0.0,
    "launchDeg": 8.0,
}

# One variable per condition. Steps wide enough to read a difference and narrow enough to stay
# on the fairway: hyzer +/-12 drifts tens of feet (measured: hyzer 10 at 58.3 mph drifted
# 40.2 ft left), launch 3 and 14 bracket the baseline's 8, speed 40 and 70 bracket 55, spin 560
# and 1650 bracket 1118 - half and one-and-a-half.
#
# A speed row keeps the baseline's spin rather than the welded one: speed and spin are two
# numbers the Tech Disc reports separately, and "change one variable" means the spin the
# baseline threw with stays on the disc while its speed moves. The welded spin is what a human
# swing gives, and it is the baseline's own.
CONDITIONS = [
    ("B",   "baseline",                {},                                                            "the throw every other row is compared to"),
    ("S40", "speed",                   {"speedMph": 40.0},                                            "one-third slower than the baseline, same spin"),
    ("S70", "speed",                   {"speedMph": 70.0},                                            "about a third faster, same spin"),
    ("L3",  "launch angle",            {"launchDeg": 3.0},                                            "a low, flat release"),
    ("L14", "launch angle",            {"launchDeg": 14.0},                                           "a high release"),
    ("H-12", "hyzer angle",            {"hyzerDeg": -12.0},                                           "anhyzer: tilted away from the fade side"),
    ("H+12", "hyzer angle",            {"hyzerDeg": 12.0},                                            "hyzer: tilted into the fade side"),
    ("P560", "spin",                   {"spinRpm": 560.0},                                            "half the baseline's spin"),
    ("P1650", "spin",                  {"spinRpm": 1650.0},                                           "one and a half times the baseline's spin"),
]


def rows(numbers, repeats, aim):
    """The rows, in the order the runs throw them: each condition three times, back to back, so
    a condition's three throws are the same hole state and a drift between them is the physics
    and not the course."""
    out = []
    seq = 0
    for cid, var, override, note in CONDITIONS:
        p = dict(BASE)
        p.update(override)
        for repeat in range(1, repeats + 1):
            seq += 1
            out.append({
                "seq": seq,
                "id": f"{cid}-r{repeat}",
                "condition": cid,
                "variable": var,
                "note": note,
                "aimOffsetDeg": aim,
                "flightNumbers": numbers,
                **p,
            })
    return out


def write_rows(path, rs, mode):
    lines = [
        "# Measurement rows, generated by matrix.py - do not hand-edit the numbers.",
        "# mode is `game` (the game's own physics flies the disc) or `sim` (the disc flies the",
        "# path POST /v2/flights returned for the row). noseDeg is the game's sign, positive nose",
        "# down; aimOffsetDeg turns the release right of the aim line, elevation kept.",
        "# A row the run appends after a throw hit something is the same throw with the aim moved",
        "# a few degrees, and its aimOffsetDeg says by how much. Every row starts from --aim.",
        "seq,id,mode,speedMph,spinRpm,hyzerDeg,noseDeg,launchDeg,aimOffsetDeg,flightNumbers",
    ]
    for r in rs:
        lines.append(
            f"{r['seq']},{r['id']},{mode},{r['speedMph']:.3f},{r['spinRpm']:.1f},"
            f"{r['hyzerDeg']:.3f},{r['noseDeg']:.3f},{r['launchDeg']:.3f},"
            f"{r['aimOffsetDeg']:.3f},{r['flightNumbers']}"
        )
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    return len(rs)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--numbers", default="10/5/-1/175",
                    help="the disc the simulator flies, speed/glide/turn/weight(g); set this to the "
                         "hole's own mold numbers once a run has read them from the telemetry")
    ap.add_argument("--out", default=os.path.join(os.path.dirname(os.path.abspath(__file__))),
                    help="where rows-game.csv, rows-sim.csv and matrix.json go")
    ap.add_argument("--repeats", type=int, default=3)
    ap.add_argument("--aim", type=float, default=0.0,
                    help="degrees to turn every row's release to the thrower's right, so a whole "
                         "matrix can be thrown down a line that is clear of the trees at the hole")
    a = ap.parse_args()

    rs = rows(a.numbers, a.repeats, a.aim)
    n1 = write_rows(os.path.join(a.out, "rows-game.csv"), rs, "game")
    n2 = write_rows(os.path.join(a.out, "rows-sim.csv"), rs, "sim")
    with open(os.path.join(a.out, "matrix.json"), "w", encoding="utf-8") as f:
        json.dump({"baseline": BASE, "numbers": a.numbers, "repeats": a.repeats,
                   "conditions": [{"id": c, "variable": v, "delta": o, "note": t}
                                  for c, v, o, t in CONDITIONS],
                   "rows": rs}, f, indent=2)
    print(f"{n1} game rows and {n2} sim rows, {len(CONDITIONS)} conditions x {a.repeats} throws, "
          f"disc {a.numbers}, written to {a.out}")


if __name__ == "__main__":
    main()
