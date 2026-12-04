#!/usr/bin/env python3
"""tools/techdisc-flights.py - ask POST /v2/flights for a list of releases and save each answer.

The tuned flight engine is fitted against TechDisc's own flights, and the honest comparison
needs the whole path rather than only its end: the path's end depends on the flat plane the
request asked for, while the game's disc meets this hole's terrain, so a carry said at a plane
5 m below the release is not the same number as the game's first touch. This script asks for
each release with a plane deep enough to cover any fairway drop, keeps every sample, and
`--targets` later reads those saved paths to say what the flight did at whatever height the
game's disc actually met the ground at.

One request per release, in the order the release file lists them, with a pause between them
and a wait when the answer says 429. Nothing is retried on a 422 - the API says not to.

  python tools/techdisc-flights.py --releases analysis/flight-comparison/data/flight-requests.csv \
         --out analysis/flight-comparison/data/techdisc-flights --limit 50
  python tools/techdisc-flights.py --targets analysis/flight-comparison/data/techdisc-flights \
         --csv analysis/flight-comparison/data/techdisc-flights-targets.csv --drop 1.2

The token is read the way the plugin and src/TechDiscReader read it: --token, then
TECHDISC_PLAY_TOKEN, then the game's data folder. Nothing prints it.
"""

import argparse
import csv
import json
import os
import sys
import time
import urllib.error
import urllib.request
from pathlib import Path

BASE = "https://api.techdisc.com"
TOKEN_ENV = "TECHDISC_PLAY_TOKEN"
TOKEN_FILE_DEFAULT = os.path.join(
    os.environ.get("LOCALAPPDATA", ""), "Low", "Spinoff Games", "Disc Golf Masters",
    "TechDiscInput", "play-token.txt")

# The spin a disc of this mass carries at this speed, from the release states the harness
# measured: 55 mph came off at 1118 rpm, 40 mph at 1079, 53 mph at 1079 (rows-game.csv). The
# ratio is what a swing does, not a rule, so a release file may state rpm itself.
RPM_PER_MPH = 20.33

# What the game flies a 175 g distance driver as, and what the simulator flies a slower
# one as: DiscMold.MouldType is Putter/Midrange/FairwayDriver/ControlDriver/DistanceDriver
# and src\TechDiscPhysics reads its aero presets by that name.
DEFAULT_MOLD_TYPE = "DistanceDriver"
DEFAULT_DIA_M = 0.210

RELEASE_COLUMNS = ("id", "disc", "mold_type", "speed", "glide", "turn", "fade", "weight_g",
                   "dia_m", "mph", "rpm", "launchAngle", "hyzerAngle", "noseAngle", "wobble",
                   "forehand", "lefty")


def token_path(o):
    return Path(o) if o else Path(TOKEN_FILE_DEFAULT)


def read_token(args):
    if args.token:
        return args.token, "--token"
    env = os.environ.get(TOKEN_ENV, "")
    if env:
        return env, TOKEN_ENV
    p = token_path(args.token_file)
    if p.exists():
        t = p.read_text(encoding="utf-8", errors="replace").strip()
        if t:
            return t, str(p)
    return "", "none"


def num(row, key, default=None):
    v = (row.get(key) or "").strip()
    if not v:
        return default
    try:
        return float(v)
    except ValueError:
        return default


def flag(row, key):
    return (row.get(key) or "").strip().lower() in ("1", "true", "yes", "y")


def load_releases(path, limit):
    out = []
    with open(path, encoding="utf-8", newline="") as f:
        for row in csv.DictReader(f):
            mph = num(row, "mph")
            if mph is None or mph < 10:
                continue
            numbers = {}
            for k, col in (("speed", "speed"), ("glide", "glide"), ("turn", "turn"), ("weight", "weight_g")):
                v = num(row, col)
                if v is None:
                    print(f"  {row.get('id')}: no {col}, skipped - the endpoint needs all four")
                    numbers = None
                    break
                numbers[k] = v
            if numbers is None:
                continue
            rpm = num(row, "rpm")
            if rpm is None:
                rpm = round(mph * RPM_PER_MPH)
            out.append({
                "id": (row.get("id") or "").strip() or f"r{len(out) + 1}",
                "disc": (row.get("disc") or "").strip() or "disc",
                "mph": mph,
                "rpm": rpm,
                "launchAngle": num(row, "launchAngle", 8.0),
                "hyzerAngle": num(row, "hyzerAngle", 0.0),
                "noseAngle": num(row, "noseAngle", 0.0),
                "wobble": num(row, "wobble", 0.0),
                "forehand": flag(row, "forehand"),
                "lefty": flag(row, "lefty"),
                "flightNumbers": numbers,
                "fade": num(row, "fade", 0.0),
                "moldType": (row.get("mold_type") or "").strip() or DEFAULT_MOLD_TYPE,
                "diaM": num(row, "dia_m", DEFAULT_DIA_M),
            })
            if limit and len(out) >= limit:
                break
    return out


def body_for(r, drop):
    """The documented body. spinRpm keeps its sign: the guide says to preserve it, and the
    game's spin rule makes a right-hand backhand disc spin clockwise from above, which the
    simulation's frame carries as negative."""
    spin = -abs(r["rpm"]) if not r["lefty"] else abs(r["rpm"])
    return {
        "speedMph": r["mph"],
        "spinRpm": spin,
        "launchAngle": r["launchAngle"],
        "hyzerAngle": r["hyzerAngle"],
        "noseAngle": r["noseAngle"],
        "wobble": r["wobble"],
        "flightNumbers": r["flightNumbers"],
        "maxVerticalDrop": drop,
    }


def post(base, token, body, timeout):
    req = urllib.request.Request(
        base + "/v2/flights",
        data=json.dumps(body).encode("utf-8"),
        headers={"Authorization": "Bearer " + token, "Content-Type": "application/json",
                 "Accept": "application/json"},
        method="POST")
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        return resp.status, resp.read().decode("utf-8", "replace"), dict(resp.headers)


def fetch(args, releases, token, source):
    outdir = Path(args.out)
    outdir.mkdir(parents=True, exist_ok=True)
    index_path = outdir / "index.csv"
    done = set()
    if index_path.exists():
        with open(index_path, encoding="utf-8", newline="") as f:
            for row in csv.DictReader(f):
                if (row.get("status") or "").startswith("200"):
                    done.add(row.get("id"))
    mode = "a" if done else "w"
    header_needed = not done
    f = open(index_path, mode, encoding="utf-8", newline="")
    w = csv.writer(f)
    if header_needed:
        w.writerow(["id", "disc", "mph", "rpm", "launchAngle", "hyzerAngle", "noseAngle",
                    "forehand", "lefty", "speed", "glide", "turn", "fade", "weight_g",
                    "dia_m", "mold_type",
                    "maxVerticalDrop", "status", "samples", "end_sec", "carry", "right",
                    "apex", "lowest_z", "file", "note"])

    asked = 0
    for r in releases:
        if r["id"] in done:
            continue
        if asked >= args.limit:
            print(f"  limit of {args.limit} reached, {len(releases) - asked} releases left unasked")
            break
        body = body_for(r, args.drop)
        note = ""
        status = 0
        raw = ""
        for attempt in range(3):
            try:
                status, raw, hdr = post(args.base, token, body, args.timeout)
                break
            except urllib.error.HTTPError as e:
                status = e.code
                raw = e.read().decode("utf-8", "replace")[:400]
                note = f"http {e.code}"
                if e.code == 429:
                    wait = int(e.headers.get("Retry-After") or args.retry_after)
                    print(f"  429, waiting {wait} s")
                    time.sleep(wait)
                    continue
                break                        # 4xx: the docs say do not retry the same request
            except Exception as e:           # noqa: BLE001 - a network failure is worth one more try
                status = 0
                raw = ""
                note = type(e).__name__
                time.sleep(args.retry_after)
        asked += 1

        path = outdir / (r["id"] + ".json")
        if status == 200:
            path.write_text(raw, encoding="utf-8")
            try:
                j = json.loads(raw)
            except ValueError:
                note = "not JSON"
                j = {}
            t = j.get("t") or []
            p = j.get("p") or []
            # NWU: x along the throw's line, y west (the thrower's LEFT), z up. The tuner's
            # "right" is positive to the thrower's right, so it is -y.
            carry = p[-3] if len(p) >= 3 else ""
            right = -p[-2] if len(p) >= 3 else ""
            apex = max((p[i * 3 + 2] for i in range(len(p) // 3)), default="") if p else ""
            lowest = min((p[i * 3 + 2] for i in range(len(p) // 3)), default="") if p else ""
            end = t[-1] if t else ""
            n = len(t)
        else:
            n = end = carry = right = apex = lowest = ""
            path.write_text(raw, encoding="utf-8")   # keep the refusal too, so it is not asked twice

        fn = r["flightNumbers"]
        w.writerow([r["id"], r["disc"], f"{r['mph']:.3f}", f"{r['rpm']:.0f}",
                    f"{r['launchAngle']:.3f}", f"{r['hyzerAngle']:.3f}", f"{r['noseAngle']:.3f}",
                    int(r["forehand"]), int(r["lefty"]),
                    fn["speed"], fn["glide"], fn["turn"], r["fade"], fn["weight"], r["diaM"],
                    r["moldType"],
                    args.drop, status, n, end, carry, right, apex, lowest,
                    path.name, note])
        f.flush()
        print(f"  {r['id']}: {status} {'ok' if status == 200 else note} ({asked} asked)")
        time.sleep(args.pause)
    f.close()
    print(f"wrote {index_path}")
    return asked


def sample_at_height(t, p, z):
    """Where the path first reaches height z (metres relative to the release), by linear
    interpolation between the two samples around it. None when the path never gets there."""
    prev_z = p[2]
    for i in range(1, len(t)):
        x, y, zz = p[i * 3], p[i * 3 + 1], p[i * 3 + 2]
        if zz <= z <= prev_z or prev_z >= z >= zz:
            span = prev_z - zz
            k = 0.0 if abs(span) < 1e-9 else (prev_z - z) / span
            x0, y0 = p[(i - 1) * 3], p[(i - 1) * 3 + 1]
            return (x0 + (x - x0) * k, y0 + (y - y0) * k, t[i - 1] + (t[i] - t[i - 1]) * k)
        prev_z = zz
    return None


def targets(args):
    """Read the saved paths and write the flight each one made, at --drop below the release.

    The row is shaped like the harness's telemetry so src\\TechDiscPhysics reads it as it reads
    a simulated-path row: sim_carry/sim_right/sim_apex/sim_end_sec at the plane, sim_end_below
    naming that plane, and the release's own numbers beside it.
    """
    indir = Path(args.in_dir)
    index = indir / "index.csv"
    if not index.exists():
        print(f"no {index} - run the fetch first")
        return 1
    rows = list(csv.DictReader(open(index, encoding="utf-8", newline="")))
    out = Path(args.csv)
    cols = ["tag", "seq", "row_id", "mode", "source", "flight", "course", "hole", "pin",
            "putt", "forehand", "lefty", "disc", "mold_type", "mold_speed", "mold_glide",
            "mold_turn", "mold_fade", "mold_mass_kg", "mold_dia_m", "mph", "rpm", "hyzer_deg",
            "nose_deg", "oat_torque", "elev_deg", "aim_offset_deg", "wind_off", "clean",
            "sim_samples", "sim_end_sec", "sim_carry", "sim_right", "sim_apex", "sim_end_below",
            "sim_full_carry", "sim_full_sec"]
    written = 0
    with open(out, "w", encoding="utf-8", newline="") as f:
        w = csv.writer(f, quoting=csv.QUOTE_MINIMAL)
        w.writerow(cols)
        for i, row in enumerate(rows, 1):
            if not (row.get("status") or "").startswith("200"):
                continue
            try:
                j = json.loads((indir / row["file"]).read_text(encoding="utf-8"))
            except (OSError, ValueError):
                continue
            t, p = j.get("t") or [], j.get("p") or []
            if len(t) < 2 or len(p) < 6:
                continue
            at = sample_at_height(t, p, -args.target_drop)
            if at is None:
                continue
            x, y, sec = at
            mass = float(row["weight_g"]) / 1000.0
            dia = float(row.get("dia_m") or DEFAULT_DIA_M)
            apex = max(p[i2 * 3 + 2] for i2 in range(len(p) // 3))
            w.writerow([
                "techdisc-flight", i, row["id"], "sim", "POST /v2/flights saved by tools\\techdisc-flights.py",
                f"simulated path ({row['id']}, {len(t)} samples, read at {args.target_drop} m below the release)",
                "Tuning", "1", "Default", 0, int(row["forehand"]), int(row["lefty"]),
                row["disc"], "DistanceDriver" if float(row["speed"]) >= 11 else "Mid",
                row["speed"], row["glide"], row["turn"], row["fade"] if "fade" in row else "0",
                f"{mass:.3f}", f"{dia:.3f}", row["mph"], row["rpm"], row["hyzerAngle"],
                row["noseAngle"], "0.000", row["launchAngle"], "0.000", 1, 1,
                len(t), f"{sec:.3f}", f"{x:.3f}", f"{-y:.3f}", f"{apex:.3f}", f"{-args.drop:.3f}",
                row["carry"], row["end_sec"]])
            written += 1
    print(f"wrote {out} with {written} flights, each read {args.target_drop} m below the release")
    return 0


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--releases", help="the release file to ask for")
    ap.add_argument("--out", help="folder the answers are saved in")
    ap.add_argument("--limit", type=int, default=50, help="at most this many requests (default 50)")
    ap.add_argument("--drop", type=float, default=6.0,
                    help="maxVerticalDrop to ask for, generous enough that no fairway cuts the path short")
    ap.add_argument("--base", default=BASE)
    ap.add_argument("--token", default="")
    ap.add_argument("--token-file", default="")
    ap.add_argument("--timeout", type=int, default=120)
    ap.add_argument("--pause", type=float, default=30.0,
                    help="seconds between requests - the API flags a faster pace as hammering")
    ap.add_argument("--retry-after", type=int, default=15)
    ap.add_argument("--targets", help="folder of saved answers to turn into a targets CSV")
    ap.add_argument("--in-dir", dest="in_dir", help="same as --targets, for callers that prefer it")
    ap.add_argument("--csv", help="where the targets CSV goes")
    ap.add_argument("--target-drop", type=float, default=1.2,
                    help="the height below the release the targets are read at - the fairway drop")
    args = ap.parse_args()

    if args.targets or args.in_dir:
        if not args.csv:
            print("--targets needs --csv")
            return 2
        if not (args.targets or args.in_dir):
            args.in_dir = args.targets
        return targets(args)

    if not args.releases or not args.out:
        print("give --releases and --out, or --targets with --csv")
        return 2
    token, source = read_token(args)
    if not token:
        print(f"no play token ({source}) - put it in {token_path(args.token_file)} or {TOKEN_ENV}")
        return 2
    releases = load_releases(args.releases, args.limit)
    print(f"{len(releases)} releases to ask for, token from {source}, {args.limit} requests at most")
    asked = fetch(args, releases, token, source)
    print(f"asked {asked} requests")
    return 0


if __name__ == "__main__":
    sys.exit(main())
