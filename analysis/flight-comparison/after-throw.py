#!/usr/bin/env python3
"""What to do after a throw: keep it, or throw it again with the aim moved a few degrees.

A throw that hit something is not a flight the launch state explains. The tree took speed and
direction out of it, and its distance says nothing about the physics being compared - so that
data item is discarded, and the throw is made again with the release direction turned a few
degrees away from the side it went to. This script is that decision, made from the row the
in-game harness wrote, and the row it appends to the harness's own file.

It reads:
  data/<tag>.csv     the telemetry row the plugin wrote for the throw that just ended,
                     or the file named by --tele
  rows-<mode>.csv    the row that throw was armed from, to copy its numbers into the retry

and writes:
  a new row on rows-<mode>.csv when the throw was dirty, and prints the decision either way.

The plugin re-reads its row file on every throw, so an appended row is the next throw's, and no
restart of anything is needed to ask for it. The aim offset is in the game's sense - positive
turns the release to the thrower's right - and it is added to whatever the row already carried,
so a second obstacle on the same side moves the throw further rather than back onto the first.

Usage: after-throw.py --tag game-physics --mode game --dir <folder> [--rows-file FILE]
       [--max-retries 3]
       after-throw.py ... --dry-run        (print what it would append, write nothing)
"""

import argparse
import csv
import os
import sys

STEP_DEG = 4.0        # how far a throw is moved off an obstacle it hit
MAX_OFFSET = 16.0     # and how far it is moved in total


def read_rows(path):
    """The harness's row file, skipping the comment lines it carries."""
    out = []
    with open(path, encoding="utf-8") as f:
        lines = [l for l in f.read().split("\n") if l.strip() and not l.strip().startswith("#")]
    if not lines:
        return []
    hdr = lines[0].split(",")
    for l in lines[1:]:
        parts = l.split(",")
        if len(parts) < len(hdr):
            continue
        out.append(dict(zip(hdr, parts)))
    return out


def last_row(path, tag):
    """The newest row this session wrote, or None when it has written none yet."""
    if not os.path.exists(path):
        return None
    with open(path, encoding="utf-8", newline="") as f:
        rows = list(csv.DictReader(f))
    mine = [r for r in rows if r.get("tag") == tag]
    return mine[-1] if mine else None


def num(v, d=0.0):
    try:
        return float(v)
    except (TypeError, ValueError):
        return d


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tag", required=True)
    ap.add_argument("--mode", required=True, choices=["game", "sim"])
    ap.add_argument("--tele", default=None,
                    help="the telemetry file to read the last row from; default data/<tag>.csv in --dir")
    ap.add_argument("--rows-file", default=None,
                    help="the harness row file to append a retry to; default rows-<mode>.csv in --dir")
    ap.add_argument("--dir", default=os.path.dirname(os.path.abspath(__file__)))
    ap.add_argument("--max-retries", type=int, default=3)
    ap.add_argument("--dry-run", action="store_true")
    a = ap.parse_args()

    tele = a.tele or os.path.join(a.dir, "data", a.tag + ".csv")
    rows_path = a.rows_file or os.path.join(a.dir, f"rows-{a.mode}.csv")
    row = last_row(tele, a.tag)
    if row is None:
        print(f"NOPULL no telemetry row for tag {a.tag} in {tele}")
        return 3

    row_id = row.get("row_id", "")
    cond = row_id.split("-r")[0] if "-r" in row_id else row_id
    clean = row.get("clean", "0") in ("1", "true", "True")
    reason = row.get("discard_reason", "")

    if clean:
        print(f"KEEP {row_id} carry={num(row.get('final_carry')):.1f} m right={num(row.get('final_right')):+.1f} m "
              f"apex={num(row.get('apex_above_release')):.1f} m touch={num(row.get('touch_time')):.2f} s "
              f"roll={num(row.get('roll')):.1f} m game_dist={num(row.get('game_distance')):.1f} m")
        return 0

    retries = sum(1 for r in read_rows(rows_path) if r.get("id", "").startswith(cond + "-") and "-retry" in r.get("id", ""))
    if retries >= a.max_retries:
        print(f"DROPPED {row_id} after {retries} retries: {reason} - no retry row appended, "
              f"this condition keeps its clean throws only")
        return 4

    src = [r for r in read_rows(rows_path) if r.get("id") == row_id]
    if not src:
        print(f"NOPULL the row {row_id} is not in {rows_path} - cannot retry it")
        return 5
    src = src[0]

    # Positive aimOffsetDeg turns the release to the thrower's RIGHT, so a throw that drifted
    # left of the aim line and met something out there is turned right, and the other way round.
    # A throw that went straight at something is turned right, which is as good a direction as
    # any, and the line printed says which way it went.
    right = num(row.get("final_right"), num(row.get("touch_right")))
    side = 1.0 if right <= 0 else -1.0
    why = "left of the aim" if right < 0 else ("right of the aim" if right > 0 else "straight down the aim")
    # The first two retries are the same throw again, aim unchanged. The game's own spread is
    # metres wide, and the trees on this hole are a thin band, so a repeat is a real second
    # attempt; only after that is the release line itself moved off the obstacle.
    attempt = retries + 1
    same_aim = attempt <= 2
    offset = num(src.get("aimOffsetDeg")) + (0.0 if same_aim else side * STEP_DEG * (attempt - 2))
    if abs(offset) > MAX_OFFSET:
        offset = max(-MAX_OFFSET, min(MAX_OFFSET, offset))
    seq = max([int(num(r.get("seq"))) for r in read_rows(rows_path)] or [0]) + 1
    new_id = f"{cond}-retry{retries + 1}"

    line = (f"{seq},{new_id},{src['mode']},{src['speedMph']},{src['spinRpm']},{src['hyzerDeg']},"
            f"{src['noseDeg']},{src['launchDeg']},{offset:.3f},{src['flightNumbers']}")
    if a.dry_run:
        print(f"RETRY(dry) {row_id} -> {new_id} aim {offset:+.1f} deg{" " + ("same line" if same_aim else "moved line")}: {line}")
        return 2
    with open(rows_path, "a", encoding="utf-8", newline="\n") as f:
        f.write(line + "\n")
    base = num(src.get("aimOffsetDeg"), 0.0)
    print(f"RETRY {row_id} ({reason}) ended {why}, aim {base:+.1f} -> {offset:+.1f} deg"
          + (", the same line thrown again" if same_aim else ", the line moved")
          + f", appended as row {seq} ({new_id})")
    return 2


if __name__ == "__main__":
    sys.exit(main())
