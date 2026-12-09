#!/usr/bin/env python3
"""tools/acceptance/make-rows.py - write the roster's release file and its row files.

  python tools/acceptance/make-rows.py            # writes roster/releases.csv and the three row files

Everything comes from `roster/discs.csv`, which is the game's own bag dump, so a disc's flight
numbers and the release it is thrown with are written from one table rather than copied between
files that can disagree.

The three throws of a disc are plans/tuned-flight-every-disc.md's, held identical for every disc:

| row | speed | spin | hyzer | what it is for |
|-----|-------|------|-------|----------------|
| R1  | 55 mph | 1118 rpm |  0 | the baseline |
| R2  | 40 mph |  812 rpm | +10 | the low-speed half of the speed axis, on a hyzer line |
| R3  | 55 mph | 1118 rpm | -10 | the baseline speed on an anhyzer line |

Launch 8 degrees and nose 0 for every row. `noseDeg` in the harness's row file is in the game's
sign (positive is nose down), so nose 0 is 0 either way; the release file's `noseAngle` is the
API's sign. Spin is the measured 20.32 rpm per mph the harness welds to a speed.

The row files are the same 27 throws read three ways, plus the wind round:

  rows-base.csv   engine `base`  - the game's aerodynamics as installed, which is where the
                  touch heights that the TechDisc paths are read at come from
  rows-acc.csv    engine `tuned` - the round that judges the gate
  rows-wind.csv   the same discs thrown in moving air, tuned against base, which is the wind
                  check the tuning cannot answer offline: the tuning scales the game's own
                  coefficients, so what a breeze does to a tuned disc is only known by throwing it
"""

import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROSTER = os.path.join(HERE, "roster")

# The throw every disc flies, from the plan. (suffix, mph, rpm, hyzer)
THROWS = [("R1", 55.0, 1117.6, 0.0), ("R2", 40.0, 812.8, 10.0), ("R3", 55.0, 1117.6, -10.0)]
LAUNCH_DEG = 8.0
NOSE_DEG = 0.0
AIM_DEG = 0.0          # the range's own tee-to-basket line: nothing stands in the way of it
CALM = "0/0/0"         # a named still air, not an empty column (that flies the hole's weather)

# The wind round: four discs across the classes, a headwind and a crosswind, each flown tuned and
# base. 8 m/s is the range's own Moderate Breeze layout, written per row so one session throws it.
WIND_DISCS = ["Captain", "Malm", "Fuse", "Judge"]
WINDS = [("HEAD", "-8.0/0/0"), ("CROSS", "0/8.0/0")]
WIND_ENGINES = [("T", "tuned"), ("B", "base")]


def discs():
    rows = []
    with open(os.path.join(ROSTER, "discs.csv"), encoding="utf-8", newline="") as f:
        lines = [l for l in f if l.strip() and not l.lstrip().startswith("#")]
        for r in csv_rows(lines):
            if (r.get("inRoster") or "").strip().lower() != "yes":
                continue
            rows.append(r)
    return rows


def csv_rows(lines):
    header = [c.strip() for c in lines[0].strip().split(",")]
    for line in lines[1:]:
        yield dict(zip(header, [c.strip() for c in line.strip().split(",")]))


def write(path, lines):
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    print("wrote %s (%d lines)" % (path, len(lines)))


def releases(rows):
    out = [
        "# The roster's flight requests: three throws of each disc the bag holds.",
        "# Written by tools/acceptance/make-rows.py from roster/discs.csv.",
        "#",
        "# The four flight numbers and the weight come from Dgm.DiscMold as the game's bag dump",
        "# wrote it, so a request asks for the disc this account owns rather than a wiki's version",
        "# of it. `fade` is carried because a request without it was modelled as fade 3, which is",
        "# what put a fade-0 disc 74 m over. Launch 8 degrees, nose 0, hyzer per row.",
        "id,disc,mold_type,speed,glide,turn,fade,weight_g,dia_m,mph,rpm,launchAngle,hyzerAngle,noseAngle,wobble,forehand,lefty",
    ]
    for d in rows:
        g = float(d["massKg"]) * 1000.0
        for suffix, mph, rpm, hyzer in THROWS:
            out.append(",".join([
                "%s-%s" % (d["code"], suffix), d["disc"], d["moldType"],
                fmt(d["speed"]), fmt(d["glide"]), fmt(d["turn"]), fmt(d["fade"]),
                "%g" % g, fmt(d["diameterM"]), "%g" % mph, "%g" % rpm,
                "%g" % LAUNCH_DEG, "%g" % hyzer, "%g" % NOSE_DEG, "0", "false", "false",
            ]))
    return out


def game_rows(rows, engine, wind, header):
    out = [header,
           "# seq,id,mode,speedMph,spinRpm,hyzerDeg,noseDeg,launchDeg,aimOffsetDeg,flightNumbers,wind,mold,engine",
           "# `noseDeg` is the game's sign (positive nose down); launch 8 with",
           "# Debug.LaunchAngleMode = Replace so the row's 8 degrees is the whole release angle."]
    seq = 1
    for d in rows:
        numbers = "%s/%s/%s/%g" % (fmt(d["speed"]), fmt(d["glide"]), fmt(d["turn"]),
                                   float(d["massKg"]) * 1000.0)
        for suffix, mph, rpm, hyzer in THROWS:
            out.append("%d,%s-%s,game,%g,%g,%g,%g,%g,%g,%s,%s,%s,%s" % (
                seq, d["code"], suffix, mph, rpm, hyzer, NOSE_DEG, LAUNCH_DEG, AIM_DEG,
                numbers, wind, d["disc"], engine))
            seq += 1
    return out


def wind_rows(rows):
    out = ["# The wind round: the same discs in moving air, the tuned engine against the game's",
           "# own, so what the fitted numbers do to a disc in a breeze is measured rather than",
           "# reasoned out. 8 m/s is the range's Moderate Breeze; the column is written per row and",
           "# is steady for the throw (no gust), so a repeat of a row repeats.",
           "# seq,id,mode,speedMph,spinRpm,hyzerDeg,noseDeg,launchDeg,aimOffsetDeg,flightNumbers,wind,mold,engine",
           "# These rows are not scored against TechDisc paths: the API answers still air."]
    seq = 1
    by_name = {d["disc"]: d for d in rows}
    for name in WIND_DISCS:
        d = by_name[name]
        numbers = "%s/%s/%s/%g" % (fmt(d["speed"]), fmt(d["glide"]), fmt(d["turn"]),
                                   float(d["massKg"]) * 1000.0)
        for wname, wind in WINDS:
            for ecode, engine in WIND_ENGINES:
                out.append("%d,W-%s-%s-%s,game,55,1117.6,0,%g,%g,%g,%s,%s,%s,%s" % (
                    seq, d["code"], wname, ecode, NOSE_DEG, LAUNCH_DEG, AIM_DEG,
                    numbers, wind, d["disc"], engine))
                seq += 1
    return out


def fmt(v):
    s = str(v)
    return s


def main():
    rows = discs()
    write(os.path.join(ROSTER, "releases.csv"), releases(rows))
    write(os.path.join(ROSTER, "rows-base.csv"), game_rows(
        rows, "base", CALM,
        "# The roster's baseline round: 27 throws of the game's aerodynamics as installed, one disc "
        "# per row, on the Driving Range's flat field in named still air."))
    write(os.path.join(ROSTER, "rows-acc.csv"), game_rows(
        rows, "tuned", CALM,
        "# The roster's acceptance round: the same 27 throws on the fitted tuning, which is the "
        "# round the 10 m gate is read from."))
    write(os.path.join(ROSTER, "rows-wind.csv"), wind_rows(rows))
    print("discs: %d, releases: %d, base rows: %d, acc rows: %d, wind rows: %d" % (
        len(rows), len(rows) * 3, len(rows) * 3, len(rows) * 3, len(WIND_DISCS) * len(WINDS) * len(WIND_ENGINES)))


if __name__ == "__main__":
    main()
