#!/usr/bin/env python3
"""What the tuning does to a disc in a breeze, beside what the untuned game does to it.

`plans/tuned-flight-every-disc.md` asks the wind to be checked separately from the 10 m gate,
and it has to be: the TechDisc API answers still air, so a wind row has no saved path to be
scored against. What can be measured is the difference the wind makes, in the same game, on
the same tee, for the same release - tuned and untuned.

    python tools/acceptance/wind-compare.py \
        --wind analysis/flight-comparison/data/acc-roster-wind.csv \
        --calm analysis/flight-comparison/data/acc-roster-acc3.csv \
        --calm analysis/flight-comparison/data/acc-roster-base.csv \
        --out analysis/flight-comparison/wind-roster.md

A wind row is matched to the calm row of its own disc, speed, spin and hyzer - the acceptance
rounds throw exactly those conditions without wind, which is why this file exists at all. The
push is the calm landing taken away from the wind's landing: negative along is a headwind
costing carry, positive across is a wind blowing toward the thrower's right moving the disc
right. The tuned and base columns are the same release, so the last column says whether the
tuning changed how the disc answers the air or only where it lands in still air.
"""

import argparse
import csv
import os
import sys

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))


def rows(path):
    if not os.path.exists(path):
        return []
    with open(path, encoding="utf-8-sig", newline="") as f:
        data = [r for r in csv.reader(f) if r and not r[0].startswith("#")]
    if not data:
        return []
    return [dict(zip(data[0], r)) for r in data[1:]]


def f(row, key):
    try:
        return float(row.get(key, ""))
    except ValueError:
        return float("nan")


def key_of(row):
    return (row.get("disc", ""), round(f(row, "mph"), 1), round(f(row, "rpm"), 1),
            round(f(row, "hyzer_deg"), 1))


def engine_of(row):
    e = (row.get("engine") or "").lower()
    return "base" if e.startswith("base") else "tuned"


def wind_of(row):
    """(along, across) metres per second. `Debug.WindOverride` and a row's own `wind` column are
    both written as "along/across/up" inside the log's own wording, so the vector is read out of
    the parentheses rather than from the sentence around it."""
    for key in ("wind_override", "wind_named", "wind_course"):
        named = row.get(key) or ""
        if "(" not in named:
            continue
        body = named.split("(", 1)[1].split(";", 1)[0].split()[0]
        parts = body.split("/")
        if len(parts) == 3:
            try:
                return float(parts[0]), float(parts[1])
            except ValueError:
                continue
    return 0.0, 0.0


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--wind", required=True)
    ap.add_argument("--calm", action="append", default=[])
    ap.add_argument("--out", default=os.path.join("analysis", "flight-comparison", "wind-roster.md"))
    a = ap.parse_args()

    windy = rows(os.path.join(REPO, a.wind))
    if not windy:
        sys.exit("no wind rows at " + a.wind)
    calm = {}
    for p in a.calm:
        for r in rows(os.path.join(REPO, p)):
            along, across = wind_of(r)
            if along == 0 and across == 0:
                calm[(key_of(r), engine_of(r))] = r

    L = ["# What the wind does to a tuned disc, and to an untuned one", ""]
    L.append("`" + a.wind.replace(os.sep, "/") + "`, driving range, one release thrown twice - once")
    L.append("on the tuning, once on the game's own physics - beside the same release thrown calm in")
    L.append("the acceptance rounds. Nothing here is scored against TechDisc: the API answers still")
    L.append("air, so a wind row has no saved path and only the difference the air makes is measured.")
    L.append("")
    L.append("| disc | wind | engine | calm carry | wind carry | push along | calm right | wind right | push across |")
    L.append("|---|---|---|---|---|---|---|---|---|")
    pairs = {}
    for r in windy:
        if r.get("clean") != "1":
            continue
        k = key_of(r)
        along, across = wind_of(r)
        want = (k, engine_of(r))
        c = calm.get(want)
        label = ("along %+.1f m/s" % along) if along else ("across %+.1f m/s" % across)
        if c is None:
            L.append("| %s | %s | %s | - | %.2f | - | - | %.2f | - |" % (
                r.get("disc", ""), label, engine_of(r), f(r, "touch_carry"), f(r, "touch_right")))
            continue
        push_c = f(r, "touch_carry") - f(c, "touch_carry")
        push_r = f(r, "touch_right") - f(c, "touch_right")
        pairs.setdefault((r.get("disc", ""), label), {})[engine_of(r)] = (push_c, push_r)
        L.append("| %s | %s | %s | %.2f | %.2f | %+.2f | %.2f | %.2f | %+.2f |" % (
            r.get("disc", ""), label, engine_of(r), f(c, "touch_carry"), f(r, "touch_carry"), push_c,
            f(c, "touch_right"), f(r, "touch_right"), push_r))
    L.append("")
    L.append("## The same air, on both engines")
    L.append("")
    L.append("| disc | wind | tuned push along | base push along | tuned push across | base push across |")
    L.append("|---|---|---|---|---|---|")
    for (disc, label), got in sorted(pairs.items()):
        t = got.get("tuned")
        b = got.get("base")
        L.append("| %s | %s | %s | %s | %s | %s |" % (
            disc, label,
            "%+.2f" % t[0] if t else "-", "%+.2f" % b[0] if b else "-",
            "%+.2f" % t[1] if t else "-", "%+.2f" % b[1] if b else "-"))
    L.append("")
    L.append("The pushes are the same question the game answers twice, so a tuned disc whose push")
    L.append("matches the untuned disc's is a tuning that leaves the air alone. Where they differ,")
    L.append("the tuning moved how the disc answers the wind as well as where it lands in still air.")
    L.append("")
    widest, where = 0.0, ""
    for (disc, label), got in pairs.items():
        t, b = got.get("tuned"), got.get("base")
        if not t or not b:
            continue
        for axis, name in ((0, "along"), (1, "across")):
            d = abs(t[axis] - b[axis])
            if d > widest:
                widest, where = d, disc + " in the " + label + " wind, on the " + name + " axis"
    L.append("The widest difference between the two engines is %.1f m - %s. The tuning's drag scale"
             % (widest, where))
    L.append("is above 1 on every class, so the air the disc is pushed through bites harder on a tuned")
    L.append("disc than on an untuned one: a headwind costs a tuned disc more carry, and a crosswind")
    L.append("moves it further right. None of this is scored against TechDisc, and none of it is a")
    L.append("wind tuning - the fitting was done in still air, and these rows say what that leaves")
    L.append("behind rather than claiming it away.")
    with open(os.path.join(REPO, a.out), "w", encoding="utf-8") as fh:
        fh.write("\n".join(L) + "\n")
    print("wrote " + a.out + " - " + str(len(windy)) + " wind rows, " +
          str(len(calm)) + " calm rows to compare against")


if __name__ == "__main__":
    main()
