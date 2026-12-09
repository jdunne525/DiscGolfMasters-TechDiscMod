#!/usr/bin/env python3
"""tools/acceptance/curve-compare.py - stage 0's first question: does a class share one curve asset?

plans/tuned-flight-every-disc.md's stage 0 asks whether three discs of one class carry the same
cl/cd/cm tables, because the answer decides whether the roster needs per-disc corrections or only
class tables. The capture the shipped probe writes (Debug.AeroProbeFile) holds one block per mold,
tagged with moldType and moldName, so this compares the blocks of one class against each other and
says the mean |difference| the way the plan's earlier numbers were written.

  python tools/acceptance/curve-compare.py analysis/tuned-physics/curve-capture-all-discs.csv
  python tools/acceptance/curve-compare.py analysis/tuned-physics/curve-capture.csv \
         analysis/tuned-physics/curve-capture-all-discs.csv

With one file it groups the blocks by class and compares every pair inside it. With two it compares
the same disc between the two captures, which is how a second capture of the same disc is checked
against the first - and how the round's capture is checked against the committed one.

Identical blocks mean the asset is a class property and a disc's own differences are its flight
numbers. Blocks that differ by a few percent mean the curve-side numbers are per disc and the law
cannot reach them (AeroTuning writes curve scales, not the asset), which is what the report says.
"""

import csv
import os
import sys
from collections import OrderedDict


def blocks(path):
    """(moldType, moldName) -> {(curve, angle): value}. Later rows of the same key win: the probe
    appends, and a repeated capture of one disc is the same asset read twice."""
    out = OrderedDict()
    with open(path, encoding="utf-8", newline="") as f:
        for line in f:
            s = line.strip()
            if not s or s.startswith("#"):
                continue
            parts = s.split(",")
            if len(parts) < 4:
                continue
            curve, angle, value = parts[0], parts[1], parts[2]
            mold_type = parts[3] or "?"
            mold_name = parts[4] if len(parts) > 4 and parts[4] else "?"
            try:
                key = (curve, float(angle))
                v = float(value)
            except ValueError:
                continue
            out.setdefault((mold_type, mold_name), {})[key] = v
    return out


def compare(a, b):
    """Mean and worst |difference| over the angles both blocks hold, per curve, plus that mean as a
    share of the value it sits on."""
    keys = sorted(set(a) & set(b))
    per = {}
    for curve in ("cl", "cd", "cm"):
        ks = [k for k in keys if k[0] == curve]
        if not ks:
            continue
        diffs = [abs(a[k] - b[k]) for k in ks]
        vals = [abs(a[k]) for k in ks]
        mean = sum(diffs) / len(diffs)
        base = sum(vals) / len(vals)
        per[curve] = (mean, max(diffs), mean / base if base > 1e-9 else float("nan"), len(diffs))
    return per, len(keys)


def show(label, name_a, blk_a, name_b, blk_b):
    per, n = compare(blk_a, blk_b)
    if n == 0:
        print("  %-28s shares no angle with %s" % (name_a, name_b))
        return
    parts = []
    for curve in ("cl", "cd", "cm"):
        if curve not in per:
            continue
        mean, worst, frac, cnt = per[curve]
        parts.append("%s mean %.4f (%.1f%%), worst %.4f" % (curve, mean, 100.0 * frac, worst))
    same = all(per[c][0] < 1e-6 for c in per)
    print("  %-28s %s  (%d angles in common)" %
          (name_a + " vs " + name_b, "; ".join(parts), n))
    if same:
        print("      identical - one asset, two discs")


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return 2
    files = [os.path.abspath(p) for p in sys.argv[1:]]
    tables = [blocks(p) for p in files]
    for p, t in zip(files, tables):
        print("%s: %d blocks" % (p, len(t)))
        for (mt, mn), rows in t.items():
            print("  %-16s %-16s %d rows" % (mt, mn, len(rows)))

    if len(tables) == 1:
        by_class = {}
        for (mt, mn), rows in tables[0].items():
            by_class.setdefault(mt, []).append((mn, rows))
        for mt, group in sorted(by_class.items()):
            print("\nclass %s: %d block(s)" % (mt, len(group)))
            if len(group) < 2:
                print("  one disc of this class was captured, so the class question is unanswered")
                continue
            for i in range(len(group)):
                for j in range(i + 1, len(group)):
                    show(mt, group[i][0], group[i][1], group[j][0], group[j][1])
        return 0

    print("\nthe same disc between two captures")
    first, second = tables[0], tables[1]
    for key in first:
        if key in second:
            show(key[0], key[1], first[key], key[1], second[key])
        else:
            print("  %-28s not in the second capture" % (key[1] + " (" + key[0] + ")"))
    for key in second:
        if key not in first:
            print("  %-28s only in the second capture" % (key[1] + " (" + key[0] + ")"))
    return 0


if __name__ == "__main__":
    sys.exit(main())
