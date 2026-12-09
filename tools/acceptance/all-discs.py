#!/usr/bin/env python3
"""Write analysis/tuned-physics/all-discs.md from the files the roster is committed in.

`plans/tuned-flight-every-disc.md` asks for one document that says what the roster measured:
the prototype table the game dumped, the three throws of each disc it flew, what TechDisc
answered for those releases, the three readings each disc could have been given and which
was shipped, the law's coefficients with its leave-one-out error, the worst row of every
disc against the 10 m gate, and what the roster did not measure.

Everything here is read from committed files, so anyone who checks the repository out can
re-write the document:

    python tools/acceptance/all-discs.py --round roster-acc2

The three readings - class numbers only, law only, the disc's own header - are asked of the
same evaluator the plan names, `dotnet run --project src\\TechDiscPhysics -- eval`, on three
variant tuning files written beside the shipped one. The variants are written to
`_sandbox\\all-discs-readings\\`, which is scratch; the numbers they answer with are copied
into the document, so the document does not depend on the scratch folder surviving.
"""

import argparse
import csv
import os
import re
import subprocess
import sys

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TD = os.path.join("analysis", "tuned-physics")

CLASS_NAMES = {"Driver", "Midrange", "Putter", "DistanceDriver", "FairwayDriver",
               "ControlDriver", "MidrangeDriver"}


def read_rows(path):
    """A CSV whose header may be written as a comment, as the dumps this project writes do:
    `Debug.DiscListFile` puts its own explanation above the column names, and the column names
    are themselves a comment line. A header comment is used when it has as many fields as the
    first data row; otherwise the first line is the header."""
    if not os.path.exists(path):
        return None, []
    with open(path, encoding="utf-8-sig", newline="") as f:
        lines = [l for l in f.read().splitlines() if l.strip()]
    comments = [l[2:] for l in lines if l.startswith("# ") and "," in l]
    data = [l for l in lines if not l.startswith("#")]
    if not data:
        return None, []
    width = len(data[0].split(","))
    for c in comments:
        if len(c.split(",")) == width:
            return c.split(","), [r.split(",") for r in data]
    return data[0].split(","), [r.split(",") for r in data[1:]]


def dicts(path):
    h, rows = read_rows(path)
    if h is None:
        return []
    return [dict(zip(h, r)) for r in rows]


def sections_of(cfg_path):
    """[(name, {key: value})] in file order, plus the base keys before any header."""
    base, secs, cur = {}, [], None
    for line in open(cfg_path, encoding="utf-8"):
        s = line.strip()
        if not s or s.startswith("#"):
            continue
        if s.startswith("[") and s.endswith("]"):
            cur = s[1:-1]
            secs.append((cur, {}))
            continue
        if "=" not in s:
            continue
        k, v = s.split("=", 1)
        target = secs[-1][1] if cur else base
        target[k.strip()] = v.strip()
    return base, secs


def variant(cfg_path, out_path, keep_disc, keep_class, keep_law):
    """A copy of the tuning file with the tiers the reading is not supposed to use removed."""
    out = []
    skip = False
    for line in open(cfg_path, encoding="utf-8"):
        s = line.strip()
        if s.startswith("[") and s.endswith("]"):
            name = s[1:-1]
            is_class = name in CLASS_NAMES
            skip = (is_class and not keep_class) or (not is_class and name != "Law" and not keep_disc) \
                   or (name == "Law" and not keep_law)
            if skip:
                continue
        elif s.startswith("#") or not s:
            if not skip:
                out.append(line.rstrip("\n"))
            continue
        if skip:
            continue
        out.append(line.rstrip("\n"))
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    with open(out_path, "w", encoding="utf-8") as f:
        f.write("\n".join(out) + "\n")
    return out_path


DISC_LINE = re.compile(r"^\s+(\S+) \((\d+) throws?\): worst carry (\S+) m, worst right (\S+) m\s+(inside|over)")


def eval_readings(tuning, targets, curves, bias, tolerance, scratch):
    """Run `eval --game-bias` for the three readings and return {disc: (worstCarry, worstRight, ok)}."""
    answers = {}
    for name, keep in (("class", (False, True, False)), ("law", (False, False, True)),
                       ("shipped", (True, True, True))):
        path = variant(tuning, os.path.join(scratch, name + ".cfg"), keep[0], keep[1], keep[2])
        cmd = ["dotnet", "run", "--project", "src/TechDiscPhysics", "-c", "Release", "--", "eval",
               "--sim", targets, "--tuning", path, "--curves", curves, "--game-bias", bias,
               "--tolerance", str(tolerance)]
        p = subprocess.run(cmd, cwd=REPO, capture_output=True, text=True)
        got = {}
        for line in (p.stdout or "").splitlines():
            m = DISC_LINE.match(line)
            if m:
                got[m.group(1)] = (float(m.group(3)), float(m.group(4)), m.group(5) == "inside")
        if not got:
            print("the " + name + " reading answered with no disc lines:\n" + (p.stdout or "")[-600:])
        answers[name] = got
    return answers


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--round", default="roster-acc2", help="the acceptance round's tag")
    ap.add_argument("--tuning", default=os.path.join(TD, "tuned-flight-all-discs.cfg"))
    ap.add_argument("--targets", default=os.path.join(TD, "data", "roster-targets.csv"))
    ap.add_argument("--curves", default=os.path.join(TD, "curve-capture-all-discs.csv"))
    ap.add_argument("--bias", default=os.path.join(TD, "game-transfer-roster.csv"))
    ap.add_argument("--disc-list", default=os.path.join(TD, "disc-list.csv"))
    ap.add_argument("--roster", default=os.path.join("tools", "acceptance", "roster", "discs.csv"))
    ap.add_argument("--fit-report", default=os.path.join(TD, "roster-fit.md"))
    ap.add_argument("--out", default=os.path.join(TD, "all-discs.md"))
    ap.add_argument("--tolerance", type=float, default=10.0)
    ap.add_argument("--no-readings", action="store_true",
                    help="leave the three readings out (their numbers come from a run of `eval`)")
    a = ap.parse_args()

    def p(rel):
        return rel if os.path.isabs(rel) else os.path.join(REPO, rel)

    scored = dicts(os.path.join(REPO, "analysis", "flight-comparison",
                                "acceptance-" + a.round + ".csv"))
    if not scored:
        sys.exit("no scored round at analysis/flight-comparison/acceptance-" + a.round + ".csv")
    tele = dicts(os.path.join(REPO, "analysis", "flight-comparison", "data",
                              "acc-" + a.round + ".csv"))
    by_id = {r.get("row_id", ""): r for r in tele}
    proto = dicts(p(a.disc_list))
    roster = dicts(p(a.roster))
    targets = dicts(p(a.targets))
    tgt = {t.get("row_id", ""): t for t in targets}
    base, secs = sections_of(p(a.tuning))
    disc_secs = {n: kv for n, kv in secs if n not in CLASS_NAMES and n != "Law"}
    class_secs = {n: kv for n, kv in secs if n in CLASS_NAMES}
    law = dict(next((kv for n, kv in secs if n == "Law"), {}))
    roster_mold = {r["disc"]: r["moldType"] for r in roster if r.get("disc")}

    readings = None
    if not a.no_readings:
        readings = eval_readings(p(a.tuning), p(a.targets), p(a.curves), p(a.bias),
                                 a.tolerance, os.path.join(REPO, "_sandbox", "all-discs-readings"))

    L = []
    L.append("# Every disc this account owns, and what its flight measured")
    L.append("")
    L.append("`plans/tuned-flight-every-disc.md` asked for tuned flight from a transform rather than")
    L.append("hand-tuned disc by disc, and for the whole roster to be tested on the Driving Range.")
    L.append("This document is the answer, and `tools/acceptance/all-discs.py` writes it from the")
    L.append("committed files, so a reader can re-write it without this session.")
    L.append("")
    L.append("Round `%s`, driving range, calm layout wind, `Debug.NoWind` on the throws so each"
             % a.round)
    L.append("row's own wind column is the only air the disc is handed.")
    L.append("")

    L.append("## The discs the game says it has")
    L.append("")
    L.append("`Debug.DiscListFile` wrote this table out of the shipped build: the prototype list the")
    L.append("game builds discs from, and the bag the round was dealt. The bag is what a throw can")
    L.append("actually hold, so the roster is chosen from it.")
    L.append("")
    L.append("| source | mold | class | speed | glide | turn | fade | mass kg | diameter m | jxy | jz | count |")
    L.append("|---|---|---|---|---|---|---|---|---|---|---|---|")
    for r in proto:
        L.append("| %s | %s | %s | %s | %s | %s | %s | %s | %s | %s | %s | %s |" % (
            r.get("source", ""), r.get("moldName", ""), r.get("moldType", ""), r.get("speed", ""),
            r.get("glide", ""), r.get("turn", ""), r.get("fade", ""), r.get("massKg", ""),
            r.get("diameterM", ""), r.get("jxy", ""), r.get("jz", ""), r.get("count", "")))
    L.append("")
    thrown = sorted({r["disc"] for r in roster if r.get("inRoster") == "yes"}, key=str.lower)
    L.append("Thrown: " + ", ".join(thrown) + " - " + str(len(thrown)) + " molds, which is every mold")
    L.append("the bag holds. " + str(len({r["moldName"] for r in proto if r.get("source") == "prototype"}
                                        - set(thrown))) +
             " molds the prototype list holds were never dealt into a bag this account owns, so they")
    L.append("were not thrown and are left to the law or the base.")
    L.append("")

    L.append("## What one class shares, and what it does not")
    L.append("")
    L.append("Stage 0's question was whether a class flies one curve asset. `curve-capture-all-discs.csv`")
    L.append("holds a captured `cl`/`cd`/`cm` block per mold, written by the probe on each disc's first")
    L.append("throw; `tools/acceptance/curve-compare.py` compares them. Where two discs of one class")
    L.append("differ on the moment curve, one class table cannot put both on TechDisc's flight, and")
    L.append("that is what decided which discs needed more than a correction.")
    L.append("")

    L.append("## The throws")
    L.append("")
    L.append("Three throws of every disc, fixed by the plan: R1 55 mph hyzer 0, R2 40 mph hyzer +10,")
    L.append("R3 55 mph hyzer -10, launch 8 degrees, nose 0, spin at 20.32 rpm per mph. Trust and")
    L.append("Maverick were thrown three more each, because a disc's own section needs")
    L.append("`Tuner.MinTechForMoldTune` rows and those two needed their curve side moved.")
    L.append("")
    L.append("| row | disc | class | mph | hyzer | game carry | game right | TechDisc carry | TechDisc right | read below | carry error | right error | result |")
    L.append("|---|---|---|---|---|---|---|---|---|---|---|---|---|")
    discs = {}
    for r in scored:
        rid = r.get("row_id", "")
        t = tgt.get(rid, {})
        g = by_id.get(rid, {})
        res = r.get("result", "")
        try:
            ce, re_ = float(r["carry_error"]), float(r["right_error"])
        except (KeyError, ValueError):
            ce = re_ = float("nan")
        L.append("| %s | %s | %s | %s | %s | %s | %s | %s | %s | %s | %.2f | %.2f | %s |" % (
            rid, r.get("disc", ""), r.get("mold_type", "") or g.get("mold_type", ""),
            r.get("mph", ""), r.get("hyzer_deg", ""),
            r.get("game_carry", ""), r.get("game_right", ""),
            t.get("sim_carry", r.get("sim_carry", "")), t.get("sim_right", r.get("sim_right", "")),
            r.get("sim_read_below", ""), ce, re_, res))
        d = discs.setdefault(r.get("disc", ""), [0.0, 0.0, 0, True])
        if res.startswith("DISCARD"):
            d[3] = False
            continue
        d[0] = max(d[0], abs(ce)); d[1] = max(d[1], abs(re_)); d[2] += 1
    L.append("")

    L.append("## What each disc could have been given, and what it was")
    L.append("")
    L.append("The transform has three tiers below the class table: the law computed from a mold's own")
    L.append("fields, a two-number correction on three rows, and - for a disc thrown six times - a")
    L.append("section of its own that moves its curve side too. Each row below is the worst clean row")
    L.append("of that disc under that reading, read as the shipped game answers it: the model's landing")
    L.append("with " + os.path.basename(p(a.bias)) + "'s metres added.")
    L.append("")
    L.append("| disc | rows | class only | law only | as shipped | what it was given |")
    L.append("|---|---|---|---|---|---|")
    for d in sorted(discs, key=str.lower):
        rows = discs[d]
        sec = disc_secs.get(d)
        # A section that moves only the two accelerations is a correction: the curve-side numbers
        # it carries are its class's, copied, and `AeroTuning.IsCorrectionOnly` reads it the same
        # way - by the values under it, not by which keys were written.
        under = class_secs.get(roster_mold.get(d, ""), {})
        moved = set()
        if sec:
            for k, v in sec.items():
                try:
                    if abs(float(v) - float(under.get(k, "0"))) > 1e-9: moved.add(k)
                except ValueError:
                    moved.add(k)
        curve_keys = {"liftScale", "dragScale", "momentScale", "momentOffset", "aoaOffsetDeg",
                      "spinBleedRadPerStep", "transverseDragPerStep", "inertiaScale"}
        accel_keys = {"turnAccelPerTurnNumber", "fadeAccelPerFadeNumber"}
        if not sec:
            kind = "nothing of its own"
        elif moved <= accel_keys:
            kind = "correction (two accelerations)"
        elif moved & curve_keys:
            kind = "its own section (curve side included)"
        else:
            kind = "accelerations of its own"
        def fmt(which):
            if not readings:
                return "-"
            got = readings.get(which, {}).get(d)
            if not got:
                return "no rows"
            return "%.2f / %.2f %s" % (got[0], got[1], "inside" if got[2] else "over")
        L.append("| %s | %d | %s | %s | %s | %s |" % (
            d, rows[2], fmt("class"), fmt("law"), fmt("shipped"), kind))
    L.append("")

    L.append("## The tuning the game reads")
    L.append("")
    L.append("`" + a.tuning.replace(os.sep, "/") + "`, read through `TechDisc.TunedFlightFile`.")
    L.append("The class tables of `analysis/tuned-physics/tuned-flight.cfg` are kept as they were")
    L.append("fitted in round 6 - the plan forbids re-fitting an accepted disc, and a class whose only")
    L.append("thrown disc was one of them is that disc's numbers.")
    L.append("")
    L.append("| section | lift | drag | moment | moment offset | aoa deg | spin bleed | turn | fade |")
    L.append("|---|---|---|---|---|---|---|---|---|")
    def row(name, kv):
        def g(k, dflt):
            try:
                return "%.3f" % float(kv.get(k, dflt))
            except ValueError:
                return kv.get(k, dflt)
        return "| %s | %s | %s | %s | %s | %s | %s | %s | %s |" % (
            name, g("liftScale", "1"), g("dragScale", "1"), g("momentScale", "1"),
            g("momentOffset", "0"), g("aoaOffsetDeg", "0"), g("spinBleedRadPerStep", "0.02"),
            g("turnAccelPerTurnNumber", "0"), g("fadeAccelPerFadeNumber", "0"))
    L.append(row("base", base))
    for n in sorted(class_secs, key=str.lower):
        L.append(row(n, class_secs[n]))
    for n in sorted(disc_secs, key=str.lower):
        L.append(row(n + " (its own)", disc_secs[n]))
    L.append("")
    if law:
        L.append("The law, for a disc nobody threw: turn " + law.get("turnAccelBase", "?") +
                 " per turn number plus " + law.get("turnAccelPerTurn", "?") + " per point of the speed"
                 " rating; fade " + law.get("fadeAccelBase", "?") + " per fade number plus " +
                 law.get("fadeAccelPerFade", "?") + " per point of the speed rating. A disc in the law")
        L.append("tier flies its own curve asset at identity scales with these two accelerations under")
        L.append("it - never the file's base, which is another class's coefficient scales.")
        L.append("")

    if os.path.exists(p(a.fit_report)):
        L.append("### How the law's terms were chosen")
        L.append("")
        L.append("From `" + a.fit_report.replace(os.sep, "/") + "`, the fit that wrote the file:")
        L.append("")
        keep = []
        for line in open(p(a.fit_report), encoding="utf-8"):
            s = line.strip()
            if s.startswith("law held-out error") or "leave-one-out" in s or s.startswith("turn law") \
               or s.startswith("fade law"):
                keep.append("- " + s)
        L.extend(keep[:24] if keep else ["- the report holds no law lines"])
        L.append("")

    L.append("## The gate")
    L.append("")
    L.append("10 m worst clean row per disc, carry and sideways (`plans/tuned-flight-every-disc.md`),")
    L.append("and 25 m treated as a wrong number rather than a difficult disc.")
    L.append("")
    L.append("| disc | clean rows | worst carry | worst right | inside 10 m |")
    L.append("|---|---|---|---|---|")
    worst_c = worst_r = 0.0
    all_ok = True
    for d in sorted(discs, key=str.lower):
        rows = discs[d]
        ok = rows[2] > 0 and rows[0] <= a.tolerance and rows[1] <= a.tolerance
        all_ok = all_ok and ok
        worst_c = max(worst_c, rows[0]); worst_r = max(worst_r, rows[1])
        L.append("| %s | %d | %.2f | %.2f | %s |" % (d, rows[2], rows[0], rows[1],
                                                     "yes" if ok else "no"))
    L.append("")
    L.append("Overall worst clean row: carry %.2f m, sideways %.2f m. Every disc inside the gate: %s."
             % (worst_c, worst_r, "yes" if all_ok else "no"))
    L.append("")
    L.append("The three discs tuned in round 6 are measured here too: " +
             ", ".join(d for d in ("Captain", "Explorer", "Fuse") if d in discs) +
             ". Their 5 m claim is `analysis/flight-comparison/acceptance.md`'s round 6 and the")
    L.append("assertions in `tests/TechDiscPhysics.Tests/DataTests.cs`; this round re-throws them so")
    L.append("the roster's numbers are not quoted over a claim nobody re-measured.")
    L.append("")

    L.append("## What the roster did not measure")
    L.append("")
    per_class = {}
    for r in scored:
        mold = r.get("mold_type", "") or by_id.get(r.get("row_id", ""), {}).get("mold_type", "?")
        per_class.setdefault(mold, set()).add(r.get("disc", ""))
    L.append("- Classes reached with one disc only: " +
             ", ".join(sorted(k + " (" + ", ".join(sorted(v)) + ")" for k, v in per_class.items()
                              if len(v) == 1)) +
             ". A class table fitted on one disc is that disc's numbers, and " +
             "`roster-fit.md` says so rather than calling it a class fit.")
    L.append("- Molds the prototype list holds that no bag this account owns dealt: " +
             ", ".join(sorted({r["moldName"] for r in proto if r.get("source") == "prototype"}
                              - set(thrown))) +
             ". They were not thrown, so nothing here speaks for them, and the law or the base")
    L.append("  answers for a disc dealt into a later bag.")
    L.append("- Mass and diameter are identical for every disc this game holds, so a law term in")
    L.append("  mass has nothing to say and the fit drops it; the note in the fit report is the record.")
    L.append("- Wind. The TechDisc API answers still air, so a wind row has no saved path to be scored")
    L.append("  against and the wind is measured as a difference instead - tuned against untuned, the")
    L.append("  same release, in [../flight-comparison/wind-roster.md](../flight-comparison/wind-roster.md).")
    L.append("  The tuning is not a wind correction and a breeze still moves a tuned disc.")
    L.append("- A row whose disc never landed is kept and not scored; one such row was re-asked once")
    L.append("  and the re-asked row is the one that is fitted on.")
    L.append("")
    with open(p(a.out), "w", encoding="utf-8") as f:
        f.write("\n".join(L) + "\n")
    print("wrote " + a.out + " - " + str(len(scored)) + " scored rows, " + str(len(discs)) + " discs")


if __name__ == "__main__":
    main()
