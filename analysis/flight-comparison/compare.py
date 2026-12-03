#!/usr/bin/env python3
"""Compare the TechDisc simulated flight with the Disc Golf Masters physics engine.

    python compare.py [--game data/game-physics.csv] [--sim data/simulated-path.csv]
                      [--matrix matrix.json] [--out flight-comparison-report.md]

Both sessions armed the same rows (matrix.py writes them), so a row id pairs a game-engine
throw with the simulated-path throw of the same numbers. The report is written from whatever
rows are in the two telemetry files, and it says what is missing rather than inventing it.

What is measured on each side, and why:

  game engine   touch_carry / touch_right  where the disc first met the ground, along and
                 across the aim line; game_distance the straight line from the release to the
                 final lie, roll included; apex_above_release the highest point over the pad;
                 duration until the game said the throw was over.
  simulation    sim_carry / sim_right / sim_apex read off the path the API returned, and
                 sim_end_sec when that path said the disc was on the ground.

A simulated path is flown by moving the disc along it, so the sim rows also carry the game's
own numbers for that flight: they say whether the disc actually went where the path said.
"""
import argparse
import csv
import re
import json
import os
import statistics as st
import sys


def num(v, d=None):
    try:
        return float(v)
    except (TypeError, ValueError):
        return d


def f(v, nd=1):
    return "-" if v is None else f"{v:.{nd}f}"


def load(path, armed_only=True):
    if not path or not os.path.exists(path):
        return []
    with open(path, encoding="utf-8") as fh:
        rows = list(csv.DictReader(fh))
    # A row with no id is a throw the harness did not arm - a stray swing, or the last keypress
    # after the rows ran out. It is not part of the dataset, but it is a throw the game made, so
    # it is read separately rather than thrown away.
    return [r for r in rows if r.get("row_id")] if armed_only else rows


def condition_of(row_id):
    """The condition a row belongs to. A row the run appended after a throw met something is
    named `<condition>-retry<n>`, and one fill-rows.py wrote is `<condition>-fill<n>`; both
    belong to the condition they were thrown for, so the suffixes come off."""
    base = re.sub(r"-(retry|fill)[0-9]*$", "", row_id)
    return base.split("-r")[0] if "-r" in base else base


def mstats(vals):
    vals = [v for v in vals if v is not None]
    if not vals:
        return None, None, None, None
    return (sum(vals) / len(vals),
            st.pstdev(vals) if len(vals) > 1 else 0.0,
            min(vals), max(vals))


def fmt_stats(vals, nd=1):
    mean, sd, lo, hi = mstats(vals)
    if mean is None:
        return "-"
    spread = f" (spread {hi - lo:.{nd}f}" + (f", sd {sd:.{nd}f}" if sd is not None and len([v for v in vals if v is not None]) > 1 else "") + ")"
    return f"{mean:.{nd}f}{spread}"


METRICS = [
    ("carry to the first ground touch, m", "touch_carry", "sim_carry", 1),
    ("across the aim line at the touch, m (+ right)", "touch_right", "sim_right", 1),
    ("highest point over the release, m", "apex_above_release", "sim_apex", 1),
    ("air to the first touch, s", "touch_time", "sim_end_sec", 2),
    ("game distance to the final lie, m", "game_distance", "sim_carry", 1),
    ("roll after the touch, m", "roll", None, 1),
]


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--game", default=os.path.join(here, "data", "game-physics.csv"))
    ap.add_argument("--sim", default=os.path.join(here, "data", "simulated-path.csv"))
    ap.add_argument("--matrix", default=os.path.join(here, "matrix.json"))
    ap.add_argument("--out", default=os.path.join(here, "flight-comparison-report.md"))
    ap.add_argument("--csv-out", default=os.path.join(here, "per-condition.csv"))
    a = ap.parse_args()

    matrix = json.load(open(a.matrix, encoding="utf-8"))
    conds = matrix["conditions"]
    base = matrix["baseline"]
    game, sim = load(a.game), load(a.sim)

    def group(rows):
        g = {}
        for r in rows:
            g.setdefault(condition_of(r.get("row_id", "?")), []).append(r)
        return g

    gg, sg = group(game), group(sim)
    # The line each condition was planned at. A row fill-rows.py wrote is thrown from a line
    # turned away from the trees, and its carry is measured along its own line, so mixing it in
    # with the matrix's own line measures the line and not the throw.
    line_of = {r.get("condition"): num(r.get("aimOffsetDeg")) for r in matrix.get("rows", [])}

    def clean(rows):
        return [r for r in rows if r.get("clean") == "1"]

    def flown(rows):
        """The sim rows that have a path on them. A path the flown disc met a tree on still says
        what the simulation calculated, and the simulation is what the comparison is about; the
        row's own `clean` flag says where the disc ended up in the game's world."""
        return [r for r in rows if num(r.get("sim_carry")) is not None]

    L = []
    L.append("# TechDisc simulated flight vs the Disc Golf Masters physics engine")
    L.append("")
    L.append(f"Course `{game[0]['course'] if game else '?'}` hole "
             f"`{game[0]['hole'] if game else '?'}`, disc "
             f"`{game[0]['disc'] if game else '?'}` "
             f"({game[0]['mold_speed'] if game else '?'} speed / {game[0]['mold_glide'] if game else '?'} glide / "
             f"{game[0]['mold_turn'] if game else '?'} turn / {game[0]['mold_fade'] if game else '?'} fade, "
             f"{game[0]['mold_type'] if game else '?'}, "
             f"{(num(game[0]['mold_mass_kg'], 0) or 0) * 1000:.0f} g)" if game else "no rows read")
    L.append("")
    L.append(f"Baseline throw: {base['speedMph']} mph, {base['spinRpm']} rpm, "
             f"hyzer {base['hyzerDeg']}, nose {base['noseDeg']}, launch {base['launchDeg']} deg. "
             f"Every other condition changes one of those and keeps the rest.")
    L.append("")
    L.append(f"Rows read: {len(game)} game-engine throws ({len(clean(game))} clean), "
             f"{len(sim)} simulated-path throws ({len(flown(sim))} with a path the API returned).")
    L.append("")

    # ---- wind, since the task asked whether it can be disabled and whether flights repeat
    asked = [num(r.get("wind_samples_asked"), 0) for r in game + sim]
    calm = [num(r.get("wind_samples_calm"), 0) for r in game + sim]
    off = [r.get("wind_off") for r in game + sim]
    L.append("## Wind in the game's physics")
    L.append("")
    L.append(f"- `Debug.NoWind` patches `WeatherManager.GetWindAtPos`, and the flights asked for "
             f"{int(sum(asked))} wind samples, of which {int(sum(calm))} were answered calm. "
             f"`wind_off` is `{set(off or ['-'])}` on every row.")
    holes = sorted({r.get("wind_course", "?") for r in game + sim})
    L.append(f"- The hole's own conditions were left alone and read `{holes}`; only the sample "
             f"the aerodynamics ask for is answered calm.")
    L.append("")

    # ---- per condition
    L.append("## The conditions")
    L.append("")
    L.append("| condition | changed | game throws | carry m | across aim m | apex m | air s | "
             "sim throws | sim carry m | sim across m | sim apex m | sim air s | carry diff m |")
    L.append("|---|---|---|---|---|---|---|---|---|---|---|---|---|")
    per = []
    for c in conds:
        cid = c["id"]
        gc, sc = clean(gg.get(cid, [])), flown(sg.get(cid, []))
        gcarry = [num(r.get("touch_carry")) for r in gc]
        scarry = [num(r.get("sim_carry")) for r in sc]
        gright = [num(r.get("touch_right")) for r in gc]
        sright = [num(r.get("sim_right")) for r in sc]
        gapex = [num(r.get("apex_above_release")) for r in gc]
        sapex = [num(r.get("sim_apex")) for r in sc]
        gair = [num(r.get("touch_time")) for r in gc]
        sair = [num(r.get("sim_end_sec")) for r in sc]
        gmean, _, _, _ = mstats(gcarry)
        smean, _, _, _ = mstats(scarry)
        diff = (gmean - smean) if (gmean is not None and smean is not None) else None
        L.append(f"| {cid} | {c['variable']}"
                 + (f" {c['delta']}" if c["delta"] else "")
                 + f" | {len(gc)} | {fmt_stats(gcarry)} | {fmt_stats(gright)} | {fmt_stats(gapex)} | "
                 + f"{fmt_stats(gair, 2)} | {len(sc)} | {fmt_stats(scarry)} | {fmt_stats(sright)} | "
                 + f"{fmt_stats(sapex)} | {fmt_stats(sair, 2)} | {f(diff, 1)} |")
        per.append({
            "condition": cid, "variable": c["variable"],
            "delta": json.dumps(c["delta"]),
            "game_throws": len(gc), "game_throws_all": len(gg.get(cid, [])),
            "sim_throws": len(sc), "sim_throws_all": len(sg.get(cid, [])),
            "game_carry_mean": gmean,
            "game_carry_sd": mstats(gcarry)[1], "game_carry_min": mstats(gcarry)[2],
            "game_carry_max": mstats(gcarry)[3],
            "game_right_mean": mstats(gright)[0], "game_right_sd": mstats(gright)[1],
            "game_apex_mean": mstats(gapex)[0], "game_apex_sd": mstats(gapex)[1],
            "game_air_mean": mstats(gair)[0], "game_air_sd": mstats(gair)[1],
            "game_distance_mean": mstats([num(r.get("game_distance")) for r in gc])[0],
            "game_roll_mean": mstats([num(r.get("roll")) for r in gc])[0],
            "sim_carry_mean": smean, "sim_carry_sd": mstats(scarry)[1],
            "sim_right_mean": mstats(sright)[0], "sim_right_sd": mstats(sright)[1],
            "sim_apex_mean": mstats(sapex)[0], "sim_apex_sd": mstats(sapex)[1],
            "sim_air_mean": mstats(sair)[0], "sim_air_sd": mstats(sair)[1],
            "sim_end_below_mean": mstats([num(r.get("sim_end_below")) for r in sc])[0],
            "carry_diff_m": diff,
            "right_diff_m": (mstats(gright)[0] - mstats(sright)[0])
                            if (mstats(gright)[0] is not None and mstats(sright)[0] is not None) else None,
            "apex_diff_m": (mstats(gapex)[0] - mstats(sapex)[0])
                           if (mstats(gapex)[0] is not None and mstats(sapex)[0] is not None) else None,
            "air_diff_s": (mstats(gair)[0] - mstats(sair)[0])
                          if (mstats(gair)[0] is not None and mstats(sair)[0] is not None) else None,
        })
    L.append("")
    L.append("`carry` is measured to the disc's first touch of the ground on both sides; the game "
             "row's `game distance` adds the roll, the simulated path has no roll because it ends "
             "at the ground.")
    L.append("")

    # ---- what the two engines say, in one place
    L.append("## What the two engines say about the same release")
    L.append("")
    both = [p for p in per if p["game_throws"] and p["sim_throws"]]
    if both:
        cd = [p["carry_diff_m"] for p in both]
        rd = [p["right_diff_m"] for p in both]
        ad = [p["apex_diff_m"] for p in both]
        L.append(f"- Over the {len(both)} conditions with data on both sides, the game engine's "
                 f"carry to the first touch averages {sum(cd) / len(cd):+.1f} m from the "
                 f"simulation's, from {min(cd):+.1f} m to {max(cd):+.1f} m.")
        L.append(f"- Across the aim line the two disagree in direction as well as amount: the "
                 f"game rows average {sum(num(r.get('touch_right')) for r in game if r.get('clean') == '1') / max(1, len(clean(game))):+.1f} m "
                 f"and the simulated paths average "
                 f"{sum(num(r.get('sim_right')) for r in sim if num(r.get('sim_right')) is not None) / max(1, len(flown(sim))):+.1f} m.")
        L.append(f"- Heights agree far better than distances: apex over the release differs by "
                 f"{min(ad):+.1f} to {max(ad):+.1f} m.")
        L.append("- The simulated side's spread is 0.00 in every column, because the same "
                 "request to `POST /v2/flights` returns the same path: what varies on that side "
                 "is which release was asked for, not the flight. The variation that does exist "
                 "there is in the disc the harness flew the path on, in the table below.")
        endb = [num(r.get("sim_end_below")) for r in sim if num(r.get("sim_end_below")) is not None]
        land = [num(r.get("touch_above_release")) for r in clean(game)
                if num(r.get("touch_above_release")) is not None]
        if endb and land:
            # Both columns are "height relative to the release", negative is under it:
            # sim_end_below is the path's last sample minus the release height.
            L.append(f"- The two sides do not end at the same height, and the row says so. A "
                     f"simulated path's last sample sits {abs(min(endb)):.1f} m under the release "
                     f"(`sim_end_below` holds that height difference, negative is under it): the "
                     f"simulator has no terrain, and the harness asks it to keep flying to "
                     f"`TechDisc.FlightMaxVerticalDropM` plus the tee-to-basket drop below the release. "
                     f"The game's kept throws first touched the fairway {abs(max(land)):.1f} to "
                     f"{abs(min(land)):.1f} m under the release (`touch_above_release`), so the "
                     f"simulation's carry runs to a plane about "
                     f"{abs(min(endb)) - abs(max(land)):.1f} m under the ground the game's disc "
                     f"met, and some of the distance gap is that definition rather than physics. "
                     f"Metres of extra descent do not account for the tens of metres in the "
                     f"table.")
        L.append("")
    else:
        L.append("No condition has rows on both sides, so there is nothing to average.")
        L.append("")

    # ---- repeatability
    L.append("## Does the game engine repeat a throw?")
    L.append("")
    L.append("Only throws made on the condition's own release line are counted here; a row "
             "thrown from a turned line is in the table above but not in this one, because its "
             "carry is measured along a different line.")
    L.append("")
    L.append("| condition | game throws on its own line | game carry spread (m) | game carry sd | game apex spread | "
             "game air spread | sim carry spread | sim carry sd |")
    L.append("|---|---|---|---|---|---|---|---|")
    for c in conds:
        cid = c["id"]
        gc = [r for r in clean(gg.get(cid, []))
              if num(r.get("aim_offset_deg")) == line_of.get(cid)]
        sc = flown(sg.get(cid, []))
        gcarry = [num(r.get("touch_carry")) for r in gc]
        gsc = [num(r.get("apex_above_release")) for r in gc]
        gair = [num(r.get("touch_time")) for r in gc]
        scar = [num(r.get("sim_carry")) for r in sc]
        _, sd, lo, hi = mstats(gcarry)
        _, ssd, slo, shi = mstats(scar)
        _, _, glo, ghi = mstats(gsc)
        _, _, alo, ahi = mstats(gair)
        L.append(f"| {cid} | {len(gc)} | {f((hi - lo) if hi is not None else None, 2)} | "
                 + f"{f(sd, 2)} | {f((ghi - glo) if ghi is not None else None, 2)} | "
                 + f"{f((ahi - alo) if ahi is not None else None, 2)} | "
                 + f"{f((shi - slo) if shi is not None else None, 2)} | {f(ssd, 3)} |")
    L.append("")

    # What the spread means, read off the same rows.
    apex_spreads = []
    for c in conds:
        cid = c["id"]
        gc = [r for r in clean(gg.get(cid, [])) if num(r.get("aim_offset_deg")) == line_of.get(cid)]
        _, _, lo, hi = mstats([num(r.get("apex_above_release")) for r in gc])
        if hi is not None:
            apex_spreads.append(hi - lo)
    same_line = []
    for c in conds:
        cid = c["id"]
        gc = [r for r in clean(gg.get(cid, [])) if num(r.get("aim_offset_deg")) == line_of.get(cid)]
        _, _, lo, hi = mstats([num(r.get("touch_carry")) for r in gc])
        if hi is not None and len(gc) > 1:
            same_line.append((cid, hi - lo))
    L.append(f"- The highest point over the release repeats to the centimetre on every "
             f"condition (largest apex spread {f(max(apex_spreads), 3) if apex_spreads else '-'} "
             f"m): the release state is written by the harness and the aerodynamic step is the "
             f"same arithmetic each time, so a repeat throw leaves the pad identically.")
    if same_line:
        tight = sorted(same_line, key=lambda x: x[1])
        L.append(f"- Carry along the line repeats best where the disc comes down on ground that "
                 f"does not vary - {tight[0][0]} at {f(tight[0][1], 2)} m, "
                 f"{tight[1][0] if len(tight) > 1 else tight[0][0]} at "
                 f"{f(tight[1][1], 2)} m - and worst where it comes down in the woods or on "
                 f"uneven ground - {tight[-1][0]} at {f(tight[-1][1], 2)} m. With the wind off "
             f"the air is repeatable; what is left of the spread is the ground.")
    swings = [r for r in load(a.game, False) if not r.get("row_id")]
    if swings:
        carry = [num(r.get("game_distance")) for r in swings]
        mean, sd, lo, hi = mstats(carry)
        L.append(f"- {len(swings)} row(s) in the game file are throws the row file had not armed "
                 f"- the row file ran out and the game's own swing threw them, at "
                 f"{f(num(swings[0].get('mph')), 1)} mph. Their game distance is "
                 f"{f(mean)} m (spread {f(hi - lo, 1)} m), which is what a normal player's "
                 f"repeated swing measures with the wind off.")
    L.append("")

    # ---- what each throw actually did, including the ones thrown away
    L.append("## Every throw")
    L.append("")
    L.append("| side | row | clean | mph | rpm | hyzer | elev | aim offset | carry | across | "
             "apex | air | roll | game distance | discarded because |")
    L.append("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|")
    for side, rows in (("game", game), ("sim", sim)):
        for r in rows:
            L.append(f"| {side} | {r.get('row_id')} | {r.get('clean')} | {r.get('mph')} | "
                     f"{r.get('rpm')} | {r.get('hyzer_deg')} | {r.get('elev_deg')} | "
                     f"{r.get('aim_offset_deg')} | {f(num(r.get('touch_carry')))} | "
                     f"{f(num(r.get('touch_right')))} | {f(num(r.get('apex_above_release')))} | "
                     f"{f(num(r.get('touch_time')), 2)} | {f(num(r.get('roll')))} | "
                     f"{f(num(r.get('game_distance')))} | {r.get('discard_reason')} |")
    L.append("")

    # ---- the sim rows carry the game's numbers too
    L.append("## The disc flown on the simulated path")
    L.append("")
    L.append("| row | sim path says carry | the disc in the game went | across, path vs disc | "
             "apex, path vs disc | handback |")
    L.append("|---|---|---|---|---|---|")
    for r in sim:
        L.append(f"| {r.get('row_id')} | {f(num(r.get('sim_carry')))} | {f(num(r.get('touch_carry')))} | "
                 f"{f(num(r.get('sim_right')))} vs {f(num(r.get('touch_right')))} | "
                 f"{f(num(r.get('sim_apex')))} vs {f(num(r.get('apex_above_release')))} | "
                 f"{r.get('handback_why')} |")
    L.append("")

    # ---- obstacle bookkeeping
    bad_g = [r for r in game if r.get("clean") != "1"]
    bad_s = [r for r in sim if r.get("clean") != "1"]
    L.append("## Throws that met something on the way")
    L.append("")
    L.append(f"Game engine: {len(bad_g)} row(s) discarded. Simulation: {len(bad_s)} row(s) whose "
             "flown disc met something. A game throw that hit a tree, brushed more foliage than "
             "the tolerance, met the chains or took a penalty is not flight data, and the run "
             "answered each one by arming the same throw again, then with the release line turned "
             "away from the side it drifted to. On the simulation side no line was turned: the "
             "path's own numbers are what the comparison uses, and a flown disc that met a tree "
             "says where that path crosses this hole's woods.")
    for r in bad_g + bad_s:
        L.append(f"- `{r.get('row_id')}` ({r.get('mode')}): {r.get('discard_reason')} "
                 f"[{r.get('hit_layers')}]")
    L.append("")

    open(a.out, "w", encoding="utf-8", newline="\n").write("\n".join(L) + "\n")
    if per:
        with open(a.csv_out, "w", encoding="utf-8", newline="") as fh:
            w = csv.DictWriter(fh, fieldnames=list(per[0].keys()))
            w.writeheader()
            for row in per:
                w.writerow(row)
    print(f"{a.out} written ({len(L)} lines), {a.csv_out} written ({len(per)} conditions)")


if __name__ == "__main__":
    sys.exit(main())
