#!/usr/bin/env python3
"""tools/simple-tune/fit.py - fit the simple tune's speed gain against a disc's own flights.

OBSOLETE. The engine this fits - `SimpleTunedBaseGame` - is gone from the build: there is no radio
option for it, `FlightRule` holds no gain, and `src/TechDiscInput.Il2Cpp/SimpleTune.cs` is deleted.
What is left of this tool is the measurement behind `analysis/simple-tune/fit-report.md`; running it
writes a report about a law nothing flies. It is kept so that report can be re-measured.

The simple tune moves one number: the mph a disc leaves with. `FlightRule` moved it by one
constant, which cannot hold a disc whose slow throws and fast throws are wrong by different
amounts.

The disc the gain is fitted on is a mold the game actually flies - the `Pure` putter - and
TechDisc is asked for a disc with that mold's own flight numbers. One disc on both sides: a
3-speed putter's game throw scored against a 3-speed putter's flight, so what a row leaves over is
the game's speed scale and not the difference between two different discs. The other molds here
are asked the same way, each for its own numbers, and they are the spot check.

It reads the game's own carry-at-speed curve - thrown in the shipped game on the Driving Range's
flat field on the `base` engine - against those flights, and answers the gain that minimises the
overall carry error over the whole speed axis:

  python tools/simple-tune/fit.py ^
      --game analysis/flight-comparison/data/acc-pur-fit.csv ^
      --targets analysis/simple-tune/targets.csv ^
      --out analysis/simple-tune

and, once a gain is in the plugin and thrown, the round that measured it:

  python tools/simple-tune/fit.py --game ...acc-pur-fit.csv --targets ...targets.csv ^
      --measured analysis/flight-comparison/data/acc-pur-check.csv ^
      --targets-measured analysis/simple-tune/targets-check.csv ^
      --out analysis/simple-tune

It writes `fit-report.md` (the tables the numbers are read from, and the gain the fit chose) and
`errors.csv` (one row per disc-speed pair, before and after). Nothing reaches the network: the
TechDisc side is the paths `tools\techdisc-flights.py` saved, read at the height each game throw
actually touched the ground at.

The curve is measured, not modelled: the game's carry at a speed is the first touch of a disc the
game flew at that speed, and the gain is only ever read back at speeds inside that axis, so no law
is extrapolated past what was thrown.

The gain is any function of the release speed - the fit is written over laws, not over one shape:
a constant, a polynomial, or a table of nodes joined by straight lines. What it must not do is move
anything but the speed, and what it is scored on is the metres of carry left over on the axis.
"""

import argparse
import math
import os
import re
import sys

# The game's mold to the flights it is scored against. Every mold is scored against the flight of
# its own numbers - `PUR:PUR` - because a gain fitted by comparing two different discs answers for
# neither of them. The mapping is here so a round that asked one disc's flight for another mold's
# throw can still be read, not because this fit needs one.
DEFAULT_PAIRS = "PUR:PUR,JUD:JUD,CAP:CAP,EXP:EXP,FUS:FUS"


def read_csv(path):
    lines = [l for l in open(path, encoding="utf-8", newline="") if l.strip()
             and not l.lstrip().startswith("#")]
    if not lines:
        return []
    header = split_line(lines[0].strip())
    return [dict(zip(header, split_line(l.strip()))) for l in lines[1:]]


def split_line(line):
    """A CSV line, honouring quoted cells: the harness's discard_reason column carries commas."""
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


def num(row, key, default=None):
    v = (row.get(key) or "").strip()
    if not v:
        return default
    try:
        return float(v)
    except ValueError:
        return default


def clean(row):
    return (row.get("clean") or "1").strip() in ("1", "true", "yes")


def mold_numbers(row):
    """A row's disc as four flight numbers and a mass, read from the row's own `mold_*` columns -
    the game saying what mold it flew, and the flight file saying what numbers it was asked with.
    The fit is 1:1 only if these two strings match, so the report prints both."""
    got = [num(row, k) for k in ("mold_speed", "mold_glide", "mold_turn")]
    g = num(row, "mold_mass_kg")
    if any(v is None for v in got) or g is None:
        return "-"
    return "%g/%g/%g/%g" % (got[0], got[1], got[2], round(g * 1000))


def bare_id(row):
    rid = (row.get("row_id") or "").strip()
    if rid.startswith("script-"):
        rid = rid[len("script-"):]
    if "-retry" in rid:
        rid = rid.split("-retry")[0]
    return rid


def id_parts(rid):
    """`PUR-45` as its code and the speed the row asked for. The speed is in the id because a row
    thrown on a gain leaves at a different speed than it asked for, and the release being scored is
    the one that was asked for. A throw tried again after a discard is the same release, so its
    retry suffix comes off before the speed is read."""
    if "-retry" in rid:
        rid = rid.split("-retry")[0]
    m = re.match(r"^([A-Z]+)-([0-9.]+)$", rid)
    if not m:
        return rid.split("-")[0], None
    return m.group(1), float(m.group(2))


class Curve:
    """A game mold's carry at a speed, from the throws that measured it.

    Piecewise-linear between measured speeds, and it refuses a speed outside the measured axis
    rather than extrapolating: a gain whose product leaves the axis is a gain no throw tested.
    """

    def __init__(self, pairs):
        by_mph = {}
        for mph, carry in pairs:
            by_mph.setdefault(mph, []).append(carry)
        self.mph = sorted(by_mph)
        self.carry = [sum(by_mph[m]) / len(by_mph[m]) for m in self.mph]
        self.lo, self.hi = self.mph[0], self.mph[-1]

    def at(self, mph):
        if mph is None or mph < self.lo or mph > self.hi:
            return None
        if mph == self.lo:
            return self.carry[0]
        if mph == self.hi:
            return self.carry[-1]
        for i in range(1, len(self.mph)):
            if mph <= self.mph[i]:
                a, b = self.mph[i - 1], self.mph[i]
                ca, cb = self.carry[i - 1], self.carry[i]
                if b == a:
                    return cb
                return ca + (cb - ca) * (mph - a) / (b - a)
        return self.carry[-1]

    def speed_for(self, carry):
        """The slowest speed on the axis whose carry reaches `carry`, or None when the curve never
        reaches it (or reaches it only below the axis's floor). A faster release is what a gain is,
        so the slowest solution is the one asked for."""
        if carry < self.carry[0]:
            return None
        if carry == self.carry[0]:
            return self.lo
        for i in range(1, len(self.mph)):
            a, b = self.mph[i - 1], self.mph[i]
            ca, cb = self.carry[i - 1], self.carry[i]
            if cb >= carry and cb > ca:
                return a + (b - a) * (carry - ca) / (cb - ca)
        return None


def poly(coef, v):
    s = 0.0
    for i, c in enumerate(coef):
        s += c * (v ** i)
    return s


def interp(nodes, v):
    """Piecewise-linear through (speed, gain) nodes, held flat outside them."""
    if not nodes:
        return 1.0
    if v <= nodes[0][0]:
        return nodes[0][1]
    if v >= nodes[-1][0]:
        return nodes[-1][1]
    for i in range(1, len(nodes)):
        a, b = nodes[i - 1][0], nodes[i][0]
        if v <= b:
            sa, sb = nodes[i - 1][1], nodes[i][1]
            if b == a:
                return sb
            return sa + (sb - sa) * (v - a) / (b - a)
    return nodes[-1][1]


def carry_on(curve, v, gain, clamp):
    """The game's carry at the speed this gain puts this release at.

    A gain outside the clamp is scored as the clamp, because that is what the plugin does, and a
    speed above the end of this mold's measured curve is read at that end: the mold was never thrown
    up there, so the most the measurement can say is what its fastest throw did. Such a row is
    flagged, because the error it leaves over is that mold not having been thrown faster rather
    than the law missing it."""
    g = min(clamp[1], max(clamp[0], gain(v)))
    u = min(curve.hi, max(curve.lo, v * g))
    return curve.at(u)
    g = min(clamp[1], max(clamp[0], gain(v)))
    u = min(curve.hi, max(curve.lo, v * g))
    return curve.at(u)


def cost(gain, axis, curve, target, clamp):
    """Squared metres of carry error over the axis for a gain law: every thrown speed counted, so a
    flight the axis cannot reach is a shortfall the law is asked to answer rather than a row let
    off."""
    total = 0.0
    for v, t in zip(axis, target):
        got = carry_on(curve, v, gain, clamp)
        if got is None:
            continue
        total += (got - t) ** 2
    return total


def nelder_mead(f, start, steps, iters=600, tol=1e-10):
    """Plain Nelder-Mead: deterministic, no dependency, and the cost is cheap enough that a few
    hundred evaluations are a fraction of a second."""
    n = len(start)
    pts = [tuple(start)]
    for i in range(n):
        p = list(start)
        p[i] += steps[i]
        pts.append(tuple(p))
    vals = [f(list(p)) for p in pts]
    for _ in range(iters):
        order = sorted(range(n + 1), key=lambda i: vals[i])
        pts = [pts[i] for i in order]
        vals = [vals[i] for i in order]
        if max(vals) - min(vals) < tol:
            break
        centroid = [sum(pts[i][j] for i in range(n)) / n for j in range(n)]
        worst = pts[n]
        reflect = [centroid[j] + (centroid[j] - worst[j]) for j in range(n)]
        fr = f(reflect)
        if fr < vals[0]:
            expand = [centroid[j] + 2.0 * (centroid[j] - worst[j]) for j in range(n)]
            fe = f(expand)
            pts[n], vals[n] = (expand, fe) if fe < fr else (reflect, fr)
        elif fr < vals[n - 1]:
            pts[n], vals[n] = reflect, fr
        else:
            shrink = [centroid[j] + 0.5 * (worst[j] - centroid[j]) for j in range(n)]
            fs = f(shrink)
            if fs < vals[n]:
                pts[n], vals[n] = shrink, fs
            else:
                for i in range(1, n + 1):
                    pts[i] = tuple(pts[0][j] + 0.5 * (pts[i][j] - pts[0][j]) for j in range(n))
                    vals[i] = f(list(pts[i]))
    order = sorted(range(n + 1), key=lambda i: vals[i])
    return list(pts[order[0]]), vals[order[0]]


def fit_degree(deg, axis, curve, target, clamp):
    """The polynomial of this degree with the lowest squared-metre cost, from several starts so a
    bound or a lucky start does not decide the answer."""
    cost_of = lambda c: cost(lambda v: poly(c, v), axis, curve, target, clamp)
    starts = [[1.0] + [0.0] * deg,
              [1.1] + [0.0] * deg,
              [0.9] + ([0.004] + [0.0] * (deg - 1)) if deg >= 1 else [0.9],
              [1.4] + ([-0.005] + [0.0] * (deg - 1)) if deg >= 1 else [1.4]]
    best = None
    for s in starts[:2 + (1 if deg >= 1 else 0)]:
        s = s[:deg + 1]
        steps = [0.4] + [0.02 / (i + 1) for i in range(deg)]
        c, v = nelder_mead(cost_of, s, steps)
        c, v = nelder_mead(cost_of, c, [x * 0.4 for x in steps])
        if best is None or v < best[1]:
            best = (c, v)
    return best


def even_nodes(nodes, k):
    """`k` of the nodes, spread along the axis, endpoints included."""
    if k >= len(nodes):
        return list(nodes)
    idx = sorted(set([round(i * (len(nodes) - 1) / (k - 1)) for i in range(k)]))
    return [nodes[i] for i in idx]


def fmt(v, d=2):
    return ("%." + str(d) + "f") % v if v is not None else "-"


def poly_text(coef):
    """The polynomial as an expression in mph, the way it is written in FlightRule.cs."""
    terms = []
    for i, c in enumerate(coef):
        if abs(c) < 1e-12:
            continue
        if i == 0:
            terms.append(fmt(c, 5))
        elif i == 1:
            terms.append("%s %s*mph" % ("+" if c >= 0 else "-", fmt(abs(c), 6)))
        else:
            terms.append("%s %s*mph^%d" % ("+" if c >= 0 else "-", fmt(abs(c), 7), i))
    return " ".join(terms) if terms else "1"


def score(rows, curve, gain, clamp=(0.05, 40.0)):
    """Metres of carry error over these rows for this gain: mean, worst and RMS of the same
    scoring the fit minimises, so a headline number and a fitted number are the same measurement.
    The clamp is the law's own when one is being read, and wide when a reference gain (no gain, the
    old constant) is being read, because neither is a law the plugin would clamp."""
    err = []
    for r in rows:
        got = carry_on(curve, r["ask"], gain, clamp)
        if got is not None and r["target"] is not None:
            err.append(got - r["target"])
    if not err:
        return dict(n=0, mean=None, worst=None, rms=None)
    return dict(n=len(err), mean=sum(abs(e) for e in err) / len(err),
                worst=max(abs(e) for e in err),
                rms=math.sqrt(sum(e * e for e in err) / len(err)))


def main():
    ap = argparse.ArgumentParser(description=__doc__,
                                 formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--game", required=True,
                    help="the base round's telemetry rows (base engine); a comma list when the axis "
                         "was thrown in more than one round")
    ap.add_argument("--targets", required=True,
                    help="the saved flights read at each row's own touch depth; a comma list when "
                         "the same flights were read at more than one depth")
    ap.add_argument("--pairs", default=DEFAULT_PAIRS,
                    help="game mold code to flight code; identity by default, because a mold is "
                         "scored against the flight of its own numbers")
    ap.add_argument("--fit", default="PUR",
                    help="the mold code the gain is fitted on - the disc both sides of the "
                         "comparison are the same disc")
    ap.add_argument("--out", required=True)
    ap.add_argument("--degree", type=int, default=3, help="the highest polynomial degree tried")
    ap.add_argument("--old", type=float, default=1.1, help="the constant this replaces")
    ap.add_argument("--min-gain", type=float, default=1.0,
                    help="the smallest gain a law may be fitted to: below 1 the tune would slow a "
                         "throw under the speed the meter reported")
    ap.add_argument("--tol", type=float, default=0.15,
                    help="metres of RMS a simpler law may give up to be preferred over the best law")
    ap.add_argument("--measured", default="",
                    help="a round thrown on the gain, scored as measured rather than predicted")
    ap.add_argument("--targets-measured", default="",
                    help="the flights read at the measured round's own touch depths")
    args = ap.parse_args()

    pairs = {}
    for part in args.pairs.split(","):
        if ":" in part:
            a, b = part.split(":", 1)
            pairs[a.strip()] = b.strip()

    # A flight can have been read at more than one depth - the Berg's flights are scored against
    # two molds, and each throw met the ground at its own height - so a row takes the reading taken
    # at its own touch, not whichever file came first.
    targets = {}
    for path in args.targets.split(","):
        for r in read_csv(path.strip()):
            code, v = id_parts(bare_id(r))
            mph = num(r, "mph", v)
            if mph is None or num(r, "sim_carry") is None:
                continue
            targets.setdefault((code, mph), []).append(r)

    def flight_for(code, asked, depth):
        """The saved flight of this release, at the depth this throw touched at."""
        cands = targets.get((pairs.get(code, code), asked)) or []
        if not cands:
            return None
        if depth is None or len(cands) == 1:
            return cands[0]
        return min(cands, key=lambda r: abs((num(r, "sim_end_below") or 0.0) - depth))

    rows = []
    for path in args.game.split(","):
        for r in read_csv(path.strip()):
            if not clean(r):
                continue
            rid = bare_id(r)
            code, asked = id_parts(rid)
            if asked is None:
                asked = num(r, "mph")
            t = flight_for(code, asked, num(r, "touch_above_release"))
            rows.append(dict(id=rid, code=code, ask=asked, mph=num(r, "mph"),
                             disc=(r.get("disc") or "").strip(),
                             numbers=mold_numbers(r),
                             touch=num(r, "touch_carry"), right=num(r, "touch_right"),
                             rest=num(r, "final_carry"),
                             target=num(t, "sim_carry") if t else None,
                             target_right=num(t, "sim_right") if t else None,
                             target_name=(t.get("disc") if t else ""),
                             target_numbers=mold_numbers(t) if t else "",
                             depth=num(t, "sim_end_below") if t else None))

    scored = [r for r in rows if r["target"] is not None and r["touch"] is not None and r["ask"]]
    skipped = sorted({r["id"] for r in rows} - {r["id"] for r in scored})
    if skipped:
        print("rows with no flight beside them, kept for the curve only: %s" % ", ".join(skipped))
    if not scored:
        print("nothing to fit: no game row matched a flight in %s" % args.targets)
        return 2

    # The carry curve is every clean throw of the mold, not only the ones a flight was asked for:
    # the gain's product at the top of the fitted axis is a speed above the speeds the disc is
    # fitted at, and the game has to have been thrown there for the curve to say anything about it.
    thrown = {}
    for r in rows:
        thrown.setdefault(r["code"], []).append(r)
    by_code = {}
    for r in scored:
        by_code.setdefault(r["code"], []).append(r)
    for v in thrown.values():
        v.sort(key=lambda r: r["ask"])
    for v in by_code.values():
        v.sort(key=lambda r: r["ask"])
    curves = {c: Curve([(r["mph"], r["touch"]) for r in v if r["touch"] is not None])
              for c, v in thrown.items()}

    # The mold the law is fitted on: the disc whose own flights the gain is asked to answer for.
    # Every other mold here is scored against its own flights too, and is read as a spot check.
    fit_code = args.fit.strip().upper()
    if fit_code not in by_code:
        print("no %s rows in these rounds to fit on - check --fit" % fit_code)
        return 2
    fit_rows = by_code[fit_code]
    curve = curves[fit_code]
    axis = [r["ask"] for r in fit_rows]
    target = [r["target"] for r in fit_rows]

    needed = []
    for r in fit_rows:
        u = curve.speed_for(r["target"])
        needed.append((u, (u / r["ask"]) if u else None))
    unreachable = [r["id"] for r, (_, s) in zip(fit_rows, needed) if not s]

    # What a gain on speed alone can reach here: every thrown speed given the gain its own flight
    # needs, joined by straight lines. Where the axis reaches a flight at no speed, that node takes
    # the fastest speed there is. Nothing written as a gain on speed beats this, so the distance
    # between it and a fitted law is the price of writing the gain as a few numbers rather than as a
    # lookup of the answer.
    ceiling_nodes = [(r["ask"], s if s else curve.hi / r["ask"]) for r, (_, s) in zip(fit_rows, needed)]
    ceiling = cost(lambda v: interp(ceiling_nodes, v), axis, curve, target, (0.05, 40.0))
    ceiling_rms = math.sqrt(ceiling / len(axis))

    # The clamp every law is fitted and scored under: wide, because what bounds a fitted gain is the
    # measured axis, not a number invented before the fit. The clamp the plugin ships is taken from
    # the law that won, below.
    fit_clamp = (args.min_gain, 40.0)

    # The laws tried. Each is a gain on the release speed and nothing else; what separates them is
    # how many numbers they carry and how closely they follow the gains the axis asks for.
    fine = [float(v) for v in range(int(math.floor(min(axis))), int(math.ceil(max(axis))) + 1)]
    laws = []
    for deg in range(0, min(args.degree, 3) + 1):
        c, v = fit_degree(deg, axis, curve, target, fit_clamp)
        name = {0: "constant", 1: "linear in mph", 2: "quadratic in mph",
                3: "cubic in mph"}[deg]
        laws.append(dict(name=name, deg=deg, coef=c, gain=lambda x, c=c: poly(c, x),
                         numbers=len(c), text=poly_text(c)))
    for k in (4, 5, 6):
        nodes = even_nodes(ceiling_nodes, k)
        laws.append(dict(name="table of %d nodes, straight between" % k, deg=None, coef=None,
                         gain=lambda x, n=nodes: interp(n, x), numbers=len(nodes),
                         text=" | ".join("%g mph x%s" % (v, fmt(s, 3)) for v, s in nodes)))

    for law in laws:
        c = cost(law["gain"], axis, curve, target, fit_clamp)
        law["cost"] = c
        law["rms"] = math.sqrt(c / len(axis))

    best_rms = min(l["rms"] for l in laws)
    near = [l for l in laws if l["rms"] <= best_rms + args.tol]
    chosen = min(near, key=lambda l: (l["numbers"], l["rms"]))

    # The clamp the plugin keeps the gain inside: what the chosen law actually takes across the
    # axis, read at every mph rather than only at the thrown speeds, rounded outward, so a throw
    # outside the axis is held at a tested number rather than an extrapolated one.
    gain_at0 = lambda v: min(fit_clamp[1], max(fit_clamp[0], chosen["gain"](v)))
    taken = [gain_at0(v) for v in fine]
    clamp = (math.floor(min(taken) * 100) / 100.0, math.ceil(max(taken) * 100) / 100.0)

    def gain_at(v):
        return min(clamp[1], max(clamp[0], chosen["gain"](v)))

    # The measured round, if there is one: rows thrown on the gain, scored against the flights read
    # at those throws' own touch depths.
    measured = []
    if args.measured and args.targets_measured:
        tmeas = {}
        for path in args.targets_measured.split(","):
            for r in read_csv(path.strip()):
                code, v = id_parts(bare_id(r))
                mph = num(r, "mph", v)
                if mph is not None and num(r, "sim_carry") is not None:
                    tmeas.setdefault((code, mph), []).append(r)
        for path in args.measured.split(","):
            for r in read_csv(path.strip()):
                if not clean(r):
                    continue
                rid = bare_id(r)
                code, asked = id_parts(rid)
                cands = tmeas.get((pairs.get(code, code), asked)) or []
                if not cands or num(r, "touch_carry") is None:
                    continue
                t = min(cands, key=lambda r: abs((num(r, "sim_end_below") or 0.0)
                                                 - (num(r, "touch_above_release") or 0.0)))
                measured.append(dict(id=rid, code=code, ask=asked, mph=num(r, "mph"),
                                     touch=num(r, "touch_carry"), right=num(r, "touch_right"),
                                     target=num(t, "sim_carry"), target_right=num(t, "sim_right"),
                                     scale=(num(r, "mph") / asked) if asked else None))

    os.makedirs(args.out, exist_ok=True)
    old = score(fit_rows, curve, lambda v: args.old)
    none = score(fit_rows, curve, lambda v: 1.0)
    now = score(fit_rows, curve, gain_at, clamp)

    L = []
    L.append("# The simple tune's speed gain, retuned 1:1 on the game's own mold")
    L.append("")
    L.append("> Kept as the record of a measurement. The engine this law was fitted for, "
             "`SimpleTunedBaseGame`, is gone from the build: no radio option, no gain in "
             "`FlightRule`, `SimpleTune.cs` deleted. A config still writing "
             "`TechDisc.FlightEngine = SimpleTunedBaseGame` names no engine, so it is read as "
             "no choice and the app's default, `TechDiscWithWind`, answers.")
    L.append("")
    L.append("")
    L.append("The game's carry at each speed is measured in the shipped game (`%s`: the base rounds' "
             "first touch on the Driving Range's flat field, launch 8, nose 0, spin welded to the "
             "speed, named still air, `base` engine). The target is the TechDisc flight of the same "
             "release **asked with that mold's own flight numbers**, read at that throw's own touch "
             "depth - one disc on both sides, so what a row leaves over is the game's speed scale "
             "rather than the gap between two different discs. `%s` rows of `%s` are fitted, %g to %g "
             "mph; the mold's carry curve is measured out to %g mph, because a gain at the top of the "
             "axis puts the disc at a speed above the speeds it is fitted at."
             % (", ".join(os.path.basename(p.strip()) for p in args.game.split(",")),
                len(fit_rows), by_code[fit_code][0]["disc"],
                min(axis), max(axis), curve.hi))
    L.append("")
    L.append("## The gain the fit chose")
    L.append("")
    L.append("**`scale(mph) = %s`, which the plugin holds inside %s..%s**" % (chosen["text"], fmt(clamp[0], 3), fmt(clamp[1], 3)))
    L.append("")
    L.append("* shape: %s, %d number%s" % (chosen["name"], chosen["numbers"],
                                           "" if chosen["numbers"] == 1 else "s"))
    if chosen["coef"]:
        L.append("* coefficients: " + ", ".join("`%s`" % fmt(c, 9) for c in chosen["coef"]))
    L.append("* over the axis the gain runs %s to %s; the constant it replaces is %s"
             % (fmt(min(taken), 3), fmt(max(taken), 3), fmt(args.old, 2)))
    L.append("* carry error on `%s`: RMS %s m, mean %s m, worst %s m - against RMS %s m at x%s and "
             "RMS %s m with no gain at all"
             % (by_code[fit_code][0]["disc"], fmt(now["rms"], 2), fmt(now["mean"], 2),
                fmt(now["worst"], 2), fmt(old["rms"], 2), fmt(args.old, 2), fmt(none["rms"], 2)))
    L.append("")

    L.append("## Every law tried, on the same axis")
    L.append("")
    L.append("Scored as metres of carry error over the %d thrown speeds. `%s` is the ceiling of what "
             "any gain on speed alone can do here: each thrown speed handed the gain its own flight "
             "needs, so it is what a lookup of the answer would leave, not a law anyone would ship."
             % (len(axis), "every speed's own gain"))
    L.append("")
    L.append("| law | numbers | RMS | mean | worst |")
    L.append("|---|---|---|---|---|")
    L.append("| every speed's own gain (the ceiling) | %d | %s | %s | %s |" % (
        len(ceiling_nodes), fmt(ceiling_rms, 2),
        fmt(math.sqrt(ceiling / len(axis)), 2),
        fmt(max(abs(curve.at(min(curve.hi, v * (s if s else curve.hi / v))) - t)
                for (r, (u, s)) in zip(fit_rows, needed) for v, t in [(r["ask"], r["target"])]), 2)))
    for l in sorted(laws, key=lambda l: l["rms"]):
        s = score(fit_rows, curve, lambda v, l=l: l["gain"](v), fit_clamp)
        mark = " **chosen**" if l is chosen else ""
        L.append("| %s | %d | %s%s | %s | %s |" % (l["name"], l["numbers"], fmt(s["rms"], 2), mark,
                                                   fmt(s["mean"], 2), fmt(s["worst"], 2)))
    L.append("")
    L.append("The choice is the fewest numbers within `%g` m of the best RMS: a law that buys back a "
             "third of a metre for three more coefficients is not a number anyone reads off a throw."
             % args.tol)
    L.append("")

    L.append("## One disc on both sides of every row")
    L.append("")
    L.append("Each game row is scored against the flight asked with the numbers that row's own mold "
             "carries. The mold's numbers are read back from the throw's `mold_*` columns - the game "
             "saying what it flew - and beside them the numbers the flight request was asked with. "
             "Where the two columns agree, the row and its target are the same disc.")
    L.append("")
    L.append("| mold | rows fitted | the mold's numbers, off the throw | the numbers its flight was "
             "asked with | RMS carry error, no gain | worst row |")
    L.append("|---|---|---|---|---|---|")
    for c in sorted(by_code):
        s = score(by_code[c], curves[c], lambda v: 1.0)
        asked = by_code[c][0]["target_numbers"] or "-"
        L.append("| %s (%s) | %d | `%s` | `%s` | %s m | %s m |" % (
            c, by_code[c][0]["disc"], s["n"], by_code[c][0]["numbers"], asked,
            fmt(s["rms"], 2), fmt(s["worst"], 2)))
    L.append("")
    L.append("`%s` (%s, `%s`) is the disc the gain is fitted on; the others are read against their "
            "own flights as the spot check below. One mold is fitted because one law is what the "
            "option is - five laws, one per mold, would be five numbers a throw cannot be read with."
            % (fit_code, by_code[fit_code][0]["disc"], by_code[fit_code][0]["numbers"]))
    L.append("")
    L.append("The flight endpoint takes speed, glide, turn and weight. `fade` is carried in the "
             "release file so a reader sees the mold, but it is not sent: what the servers do with a "
             "fade, a plastic and a mold name is their model of these flight numbers, not a second "
             "disc. Where that model of the same numbers flies differently is part of what is left "
             "over here, and no gain on the game's speed can answer a shape it disagrees about.")
    L.append("")

    L.append("## The axis, speed by speed")
    L.append("")
    L.append("`needed` is the speed this mold would have to leave at to land on its own flight, "
             "and `needed/v` the gain that buys it on that row alone. The chosen law is one gain per "
             "speed that follows those as closely as it can; `error` is metres of carry left over.")
    L.append("")
    L.append("| mph | game carry | flight carry | needed speed | gain needed | gain on the law | "
             "carry at x%s | error at x%s | carry on the law | error on it |"
             % (fmt(args.old, 2), fmt(args.old, 2)))
    L.append("|---|---|---|---|---|---|---|---|---|---|")
    for r, (u, s) in zip(fit_rows, needed):
        v = r["ask"]
        old_c = curve.at(v * args.old)
        new_c = curve.at(min(curve.hi, v * gain_at(v)))
        L.append("| %g | %s | %s | %s | %s | %s | %s | %s | %s | %s |" % (
            v, fmt(r["touch"], 2), fmt(r["target"], 2), fmt(u, 1), fmt(s, 3), fmt(gain_at(v), 3),
            fmt(old_c, 2), fmt(None if old_c is None else old_c - r["target"], 2),
            fmt(new_c, 2), fmt(None if new_c is None else new_c - r["target"], 2)))
    L.append("")
    if unreachable:
        L.append("`-` in a needed column is a flight this axis cannot reach at any speed thrown "
                 "here (%s): the gain there is the clamp and the row keeps the shortfall the fastest "
                 "row offers. That is the ceiling's own error, not the law's." % ", ".join(unreachable))
        L.append("")

    L.append("## The same gain on every disc measured here")
    L.append("")
    L.append("Predicted, from each mold's own measured carry curve against its own flights - the "
             "spot check of a gain fitted on one disc against discs of other speeds. `curve read "
             "to` is the fastest throw that mold has in the rounds: where the gain puts a release "
             "above it, the curve can only answer with its own top and errors.csv flags that row - "
             "the error there is the mold not having been thrown up there, not the law missing it.")
    L.append("")
    L.append("| mold | rows | curve read to | mean, no gain | mean x%s | mean on the law | "
             "worst no gain | worst x%s | worst on the law |" % (fmt(args.old, 2), fmt(args.old, 2)))
    L.append("|---|---|---|---|---|---|---|---|---|")
    for c in sorted(by_code):
        a = score(by_code[c], curves[c], lambda v: 1.0)
        b = score(by_code[c], curves[c], lambda v: args.old)
        d = score(by_code[c], curves[c], gain_at, clamp)
        L.append("| %s (%s) | %d | %g mph | %s m | %s m | %s m | %s m | %s m | %s m |" % (
            c, by_code[c][0]["disc"], a["n"], curves[c].hi, fmt(a["mean"], 2), fmt(b["mean"], 2),
            fmt(d["mean"], 2), fmt(a["worst"], 2), fmt(b["worst"], 2), fmt(d["worst"], 2)))
    L.append("")
    L.append("RMS carry, the same rows:")
    L.append("")
    for c in sorted(by_code):
        a = score(by_code[c], curves[c], lambda v: 1.0)
        b = score(by_code[c], curves[c], lambda v: args.old)
        d = score(by_code[c], curves[c], gain_at, clamp)
        L.append("* `%s` (%s): no gain %s m, x%s %s m, on the law %s m"
                 % (c, by_code[c][0]["disc"], fmt(a["rms"], 2), fmt(args.old, 2),
                    fmt(b["rms"], 2), fmt(d["rms"], 2)))
    L.append("")

    if measured:
        L.append("## Thrown on the gain")
        L.append("")
        L.append("`tools/simple-tune/rows-check.csv` flown in the shipped game with this law on the "
                 "release. `gain` is the ratio the launch line shows - the mph the disc left with over "
                 "the mph the row asked for - and the error is that throw's first touch against the "
                 "flight of the release it asked for, read at that throw's own touch.")
        L.append("")
        L.append("| row | asked mph | left at | gain | game carry | flight | error | predicted from the base curve |")
        L.append("|---|---|---|---|---|---|---|---|")
        for m in measured:
            pred = curves.get(m["code"]) and curves[m["code"]].at(m["ask"] * gain_at(m["ask"]))
            L.append("| %s | %g | %s | %s | %s | %s | %s | %s |" % (
                m["id"], m["ask"], fmt(m["mph"], 1), fmt(m["scale"], 3), fmt(m["touch"], 2),
                fmt(m["target"], 2), fmt(m["touch"] - m["target"], 2), fmt(pred, 2)))
        L.append("")
        err = [m["touch"] - m["target"] for m in measured]
        L.append("Over the %d thrown rows: mean %s m, worst %s m, RMS %s m of carry."
                 % (len(err), fmt(sum(abs(e) for e in err) / len(err), 2),
                    fmt(max(abs(e) for e in err), 2),
                    fmt(math.sqrt(sum(e * e for e in err) / len(err)), 2)))
        L.append("")
        L.append("The same rows by mold, the fitted disc first - every one of them scored against "
                 "the flight of its own mold:")
        L.append("")
        L.append("| mold | rows | mean | worst | RMS |")
        L.append("|---|---|---|---|---|")
        order = [args.fit] + [c for c in sorted({m["code"] for m in measured}) if c != args.fit]
        for c in order:
            e = [m["touch"] - m["target"] for m in measured if m["code"] == c]
            if e:
                L.append("| %s (%s)%s | %d | %s m | %s m | %s m |" % (
                    c, by_code[c][0]["disc"] if c in by_code else "",
                    " - **fitted on**" if c == args.fit else "",
                    len(e), fmt(sum(abs(x) for x in e) / len(e), 2),
                    fmt(max(abs(x) for x in e), 2),
                    fmt(math.sqrt(sum(x * x for x in e) / len(e)), 2)))
        L.append("")

    L.append("## Sideways")
    L.append("")
    L.append("A gain moves the release speed, so it moves the side a disc lands on only through the "
             "flight time it buys. These are the base round's first touches across the aim line "
             "against each flight's own sideways reading. Where a game mold drifts the other way from "
             "the flight it is scored against, no speed fixes that, and it is said here rather than "
             "folded into the carry the fit minimises.")
    L.append("")
    L.append("| mold | rows | mean side error, no gain | worst side error |")
    L.append("|---|---|---|---|")
    for c in sorted(by_code):
        e = [r["right"] - r["target_right"] for r in by_code[c]
             if r["right"] is not None and r["target_right"] is not None]
        if e:
            L.append("| %s (%s) | %d | %s m | %s m |" % (
                c, by_code[c][0]["disc"], len(e), fmt(sum(abs(x) for x in e) / len(e), 2),
                fmt(max(abs(x) for x in e), 2)))
    if measured:
        e = [m["right"] - m["target_right"] for m in measured
             if m["right"] is not None and m["target_right"] is not None]
        if e:
            L.append("")
            L.append("Thrown on the gain: mean %s m, worst %s m across the aim line over %d rows."
                     % (fmt(sum(abs(x) for x in e) / len(e), 2), fmt(max(abs(x) for x in e), 2), len(e)))
    L.append("")
    L.append("## What is outside this fit")
    L.append("")
    L.append("* %g to %g mph is the axis the gain is fitted on and %g mph is where the fitted "
             "mold's carry curve was measured to; a release outside the axis is given the gain of "
             "the nearest speed inside it, never the polynomial read past the throws that fitted it."
             % (min(axis), max(axis), curve.hi))
    L.append("* The gain is fitted on one mold - `%s` (%s, `%s`) - and every disc is then read on "
             "that one law. The spot check above says where it overshoots a faster mold, and the "
             "tuned game engine is the option that answers a disc's own numbers."
             % (fit_code, by_code[fit_code][0]["disc"], by_code[fit_code][0]["numbers"]))
    L.append("* The flight is asked with the mold's speed, glide, turn and weight; the servers' own "
             "fade, plastic and mold model come with them and are not a second disc here.")
    L.append("* First touch on a flat field with the wind off: roll, a hole's terrain and a breeze are "
             "not in the numbers this reads.")
    L.append("* The gain moves the release speed only. Spin comes along because the game welds it to "
             "the speed; the lean, the nose and the flight's shape are left as the game's own.")
    L.append("")

    report = os.path.join(args.out, "fit-report.md")
    with open(report, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(L))
    print("wrote %s" % report)

    errors = os.path.join(args.out, "errors.csv")
    with open(errors, "w", encoding="utf-8", newline="\n") as f:
        f.write("# One row per disc-speed pair: the game's own first touch, the flight that release "
                "made on the TechDisc servers, and what the chosen gain leaves over.\n")
        f.write("code,disc,row_id,asked_mph,mold_numbers,game_carry,target_carry,target_disc,"
                "flight_numbers,touch_depth,"
                "needed_gain,gain_on_law,release_on_law,held_at_curve_top,"
                "carry_at_old,old_error,carry_on_law,law_error,"
                "game_right,target_right\n")
        for c in sorted(by_code):
            cur = curves[c]
            for r in by_code[c]:
                v = r["ask"]
                u = cur.speed_for(r["target"])
                on_law = v * gain_at(v)
                held = 1 if on_law > cur.hi else 0
                old_c = cur.at(min(cur.hi, v * args.old))
                new_c = cur.at(min(cur.hi, on_law))
                f.write(",".join([
                    c, r["disc"], r["id"], fmt(v, 1), r["numbers"], fmt(r["touch"], 3),
                    fmt(r["target"], 3),
                    r["target_name"], r.get("target_numbers") or "", fmt(r["depth"], 3),
                    fmt(u / v, 4) if u else "", fmt(gain_at(v), 4), fmt(on_law, 1), str(held),
                    fmt(old_c, 3), fmt(None if old_c is None else old_c - r["target"], 3),
                    fmt(new_c, 3), fmt(None if new_c is None else new_c - r["target"], 3),
                    fmt(r["right"], 3), fmt(r["target_right"], 3)]) + "\n")
    print("wrote %s (%d rows)" % (errors, sum(len(v) for v in by_code.values())))
    print("chosen: %s (%d numbers): scale(mph) = %s, clamped %s..%s"
          % (chosen["name"], chosen["numbers"], chosen["text"], fmt(clamp[0], 3), fmt(clamp[1], 3)))
    if chosen["coef"]:
        print("coefficients: %s" % ", ".join(fmt(c, 9) for c in chosen["coef"]))
    print("%s over %d speeds: RMS %s m, mean %s m, worst %s m (x%s: %s m RMS, no gain: %s m RMS; "
          "ceiling %s m)" % (by_code[fit_code][0]["disc"], len(axis), fmt(now["rms"], 2),
                             fmt(now["mean"], 2), fmt(now["worst"], 2), fmt(args.old, 2),
                             fmt(old["rms"], 2), fmt(none["rms"], 2), fmt(ceiling_rms, 2)))
    for l in sorted(laws, key=lambda l: l["rms"]):
        print("  %-40s %d numbers  RMS %s m" % (l["name"], l["numbers"], fmt(l["rms"], 2)))
    if measured:
        e = [m["touch"] - m["target"] for m in measured]
        print("thrown on the gain: %d rows, mean %s m, worst %s m" % (
            len(e), fmt(sum(abs(x) for x in e) / len(e), 2), fmt(max(abs(x) for x in e), 2)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
